using UHPA.Baked;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Vault layer phase (docs/uhpa/specs/vault.md). Armed: the host passes a thin obstacle ahead and
    /// the gait runs on, waiting for a feasible planted takeoff. Takeoff: the trail foot's last
    /// stance. Flight: over the obstacle, one palm on the top. Landing: the lead foot lands first, the trail foot
    /// steps on as the next running stride. Missed: no feasible takeoff remains before the obstacle.</summary>
    public enum UHPAVaultPhase : byte { None, Armed, Takeoff, Flight, Landing, Missed }

    /// <summary>A thin obstacle found by <see cref="UHPAVaultQuery"/> (world metres). Into points horizontally
    /// into the obstacle (the run direction), Right along it; depths are distances from the front face plane
    /// along Into. The obstacle is treated as a long wall: the body crosses its top between depth 0 and Depth.</summary>
    public struct UHPAVaultObstacle
    {
        public byte Valid;
        /// <summary>Front edge on the approach centre line, at the top height.</summary>
        public float3 EdgePoint;
        public float3 Into, Right, TopNormal;
        /// <summary>Thickness along Into and top height above the support (metres).</summary>
        public float Depth, Height;
        /// <summary>World heights of the support floor before the obstacle and of the landing floor behind it.</summary>
        public float FloorHeight, BackFloorHeight;
    }

    /// <summary>Per-frame vault command in <see cref="UHPAGaitInput"/>. Armed 1 while the body runs at the
    /// obstacle; the gait picks the start of the selected takeoff stance itself and reports progress in <see cref="UHPAVaultOutput"/>.
    /// Once a vault has started it finishes even if the command drops (the root keeps running straight).</summary>
    public struct UHPAVaultCommand
    {
        public byte Armed;
        public UHPAVaultObstacle Obstacle;
    }

    /// <summary>Vault part of <see cref="UHPAGaitOutput"/>. Times are seconds from the start of the selected takeoff stance.</summary>
    public struct UHPAVaultOutput
    {
        public UHPAVaultPhase Phase;
        public float Seconds, Duration;
        /// <summary>1 while the vault poses the body, fading through the exit inertialization.</summary>
        public float Blend;
        public byte TrailLeft, HandLeft, HandUsed;
        public float ToeOff, HandPlant, HandRelease, Touchdown;
        /// <summary>Vaults finished and armed obstacles missed since the gait started.</summary>
        public int Completed, Missed;
    }

    /// <summary>Gait-owned vault state (inside <see cref="UHPAGaitState"/>). Plan values are fixed at the
    /// takeoff touchdown (see <see cref="VaultCycle"/>).</summary>
    public struct UHPAVaultState
    {
        public UHPAVaultPhase Phase;
        public UHPAVaultObstacle Obstacle;
        public float Seconds;
        public int Completed, Missed;
        /// <summary>Armed bookkeeping: planted flags and output foot targets of the previous frame (touchdown
        /// detection and the swing foot's velocity at the takeoff).</summary>
        public byte LeftWasPlanted, RightWasPlanted, Tracked;
        public float3 PreviousLeftAnkle, PreviousRightAnkle, PreviousHip;

        // Plan (VaultCycle.TryTakeoff).
        public byte TrailLeft, HandUsed;
        /// <summary>+1 when the legs swing over to the root's right (left palm), -1 to its left.</summary>
        public float Side;
        public float Speed, Lateral, StartDepth, StartHeight, LandHeight;
        public float ToeOff, Push, VerticalSpeed, Gravity, Apex, Touchdown, ImpactSpeed, Omega, End;
        public float CrossStart, CrossEnd, LandStart, HandPlant, HandRelease;
        public float3 TrailContact, LeadLanding, TrailLanding, Palm;
        public quaternion TrailRotation, LandingRotationLeft, LandingRotationRight;
        // Entry preserves the captured gait pose through decaying position and velocity offsets.
        public float3 StartHipOffset, StartHipVelocity, StartLeadOffset, StartLeadVelocity;
        public quaternion StartLeadRotation, StartPelvisRotation, StartHead;
        public float StartLean, StartCounterYaw;

        // Project spring-based pose-offset transition, shared with mantle; not Bollo's finite quintic.
        public float BlendOut, InertiaSeconds;
        public byte InertiaPending;
        public float3 InertiaLeftFoot, InertiaRightFoot, InertiaPelvis, InertiaPelvisRotation, InertiaHead,
            InertiaLeftFootRotation, InertiaRightFootRotation;
        public float InertiaLean, InertiaCounterYaw;
        public float3 ExitLeftFoot, ExitRightFoot, ExitPelvis, ExitLeftFootRate, ExitRightFootRate, ExitPelvisRate;
        public quaternion ExitPelvisRotation, ExitHead, ExitLeftFootRotation, ExitRightFootRotation;
        public float ExitLean, ExitLeanRate, ExitCounterYaw;
    }

    /// <summary>
    /// Procedural running speed-vault candidate (docs/uhpa/specs/vault.md). The host keeps the root running
    /// straight and arms the gait with an obstacle. A feasible remaining stance supplies the one-leg takeoff;
    /// the same-side palm plants while both legs tuck to its opposite side. The hips follow a ballistic arc,
    /// the lead foot lands first with jump-style absorption, and the takeoff foot follows into the next stride.
    /// A damped pose-offset transition returns control to the gait. Geometry uses measured limb lengths,
    /// leg reach L and body height H; exposed artistic settings remain tuning hypotheses.
    /// </summary>
    public static class VaultCycle
    {
        /// <summary>Initial contact-window guesses as fractions of L. The subsequent arm-reach search
        /// determines the accepted plant and release times.</summary>
        public const float PlantLeadFraction = .4f, ReleaseLagFraction = .35f;

        public static float S(float u) => GaitMath.SmootherStep(u);

        /// <summary>Profile-defined forward probe reach ahead of the capsule (metres). The linear speed rule
        /// is a prototype hypothesis; its numeric defaults are not established GASP constants.</summary>
        public static float Lookahead(in UHPABodyData body, in UHPAGaitSettings s, float speed)
            => s.VaultLookaheadHeightFraction * body.Height + s.VaultLookaheadSeconds * math.max(0f, speed);

        /// <summary>Running speed (m/s) from which the vault is offered: the gait's run threshold (Froude).</summary>
        public static float MinimumSpeed(in UHPABodyData body, in UHPAGaitSettings s)
            => math.sqrt(s.RunExitFroude * s.Gravity * math.max(body.MinimumLegReach, 1e-4f));

        /// <summary>Required hips height above the top (metres), derived from the posed pelvis, leg capsules
        /// and sole points, plus the profile clearance margin.</summary>
        public static float HipClearance(in UHPABodyData body, in UHPAGaitSettings s)
        {
            float l = body.MinimumLegReach;
            quaternion pelvis = math.mul(quaternion.RotateY(math.radians(s.VaultPelvisYawDegrees)),
                math.mul(quaternion.RotateZ(math.radians(s.VaultPelvisRollDegrees)), quaternion.RotateX(-.5f * math.radians(s.VaultLeanBackDegrees))));
            float clearance = s.VaultPelvisRadiusFraction * body.Height;
            for (int side = 0; side < 2; side++)
            {
                var leg = side == 0 ? body.LeftLeg : body.RightLeg;
                float3 hip = math.mul(pelvis, leg.UpperReference - body.HipsReference);
                float3 ankle = hip + math.mul(pelvis, new float3(s.VaultTuckSideFraction, -s.VaultTuckDownFraction, s.VaultTuckForwardFraction) * l);
                float3 knee = MantleCycle.KneePoint(leg, hip, ankle, MantleCycle.KneeBend(leg, ankle - hip, pelvis));
                clearance = math.max(clearance, s.VaultThighRadiusFraction * body.Height - math.min(hip.y, knee.y));
                clearance = math.max(clearance, s.VaultShinRadiusFraction * body.Height - math.min(knee.y, ankle.y));
                quaternion sole = math.mul(pelvis, quaternion.RotateX(math.radians(s.VaultFlightFootDegrees)));
                for (int point = 0; point < 4; point++)
                    clearance = math.max(clearance, -(ankle + math.mul(sole, FootClearance.SoleOffset(leg, s.FootLengthHeightFraction * body.Height, point))).y);
            }
            return clearance + (s.VaultClearanceFraction + s.VaultHipClearanceExtraFraction) * l;
        }

        /// <summary>Neutral landing height, capped by the reach of both legs at the forward landing step.
        /// Recomputed from the rig, rather than the previous vault's compressed landing pose.</summary>
        public static float LandingHeight(in UHPABodyData body, in UHPAGaitSettings s, float floor, float landingReach = 0f)
        {
            float height = floor + body.HipsReference.y - .5f * (body.LeftLeg.ContactReference.y + body.RightLeg.ContactReference.y)
                - s.PelvisRestLowerFraction * body.MinimumLegReach;
            float lead = math.max(s.VaultLandingReachFraction * body.MinimumLegReach, landingReach);
            for (int side = 0; side < 2; side++)
            {
                var leg = side == 0 ? body.LeftLeg : body.RightLeg;
                float3 delta = leg.EndReference - leg.UpperReference;
                float span = s.LegExtensionLimit * leg.Reach;
                float vertical = math.sqrt(math.max(0f, span * span - delta.x * delta.x - (delta.z + lead) * (delta.z + lead)));
                float ankleHeight = floor + leg.EndReference.y - leg.ContactReference.y;
                height = math.min(height, ankleHeight - (leg.UpperReference.y - body.HipsReference.y) + vertical);
            }
            return height;
        }

        /// <summary>Largest vertical takeoff speed (m/s): the rise of a jump of VaultJumpFraction L.</summary>
        public static float MaximumVerticalSpeed(in UHPABodyData body, in UHPAGaitSettings s)
            => math.sqrt(2f * s.Gravity * s.VaultJumpFraction * body.MinimumLegReach);

        /// <summary>Smallest vertical takeoff speed for which a ballistic arc (gravity g, horizontal speed v) from
        /// depth p at height y passes at least required high over both top edges (depths 0 and depth). Infinite
        /// when the takeoff is not before the face.</summary>
        public static float ClearingSpeed(float p, float y, float required, float depth, float v, float g)
        {
            float best = 0f;
            for (int k = 0; k < 2; k++)
            {
                float x = (k == 0 ? 0f : depth) - p;
                if (x <= 1e-3f) return float.PositiveInfinity;
                best = math.max(best, (required - y + g * x * x / (2f * v * v)) * v / x);
            }
            return best;
        }

        /// <summary>One takeoff candidate: from the touchdown at hips depth p0 (height y0), the best stance time
        /// within the stance range and the arc it needs. Vertical speed: as low as clears the top, at least the
        /// minimum-rise hypothesis, at most the body's. The free-flight arc always uses real gravity; a hand contact is not
        /// permission to reduce gravity before plant or after release. False when no stance time works.</summary>
        public static bool TryTakeoff(in UHPAVaultObstacle o, in UHPABodyData body, in UHPAGaitSettings s, float p0,
            float y0, float speed, float stance, out float toeOff, out float verticalSpeed, out float gravity, float landingReach = 0f)
        {
            toeOff = verticalSpeed = 0f;
            gravity = s.Gravity;
            float g = s.Gravity, l = body.MinimumLegReach;
            float required = o.EdgePoint.y + HipClearance(body, s);
            float minimum = math.sqrt(2f * g * math.max(s.VaultMinimumRiseHeightFraction * body.Height, required - y0));
            float cap = MaximumVerticalSpeed(body, s);
            float landY = LandingHeight(body, s, o.BackFloorHeight, landingReach);
            minimum = math.max(minimum, math.sqrt(2f * g * math.max(0f, landY - y0)));
            float footLength = s.FootLengthHeightFraction * body.Height;
            // A full swing leg and its toes need room to fold before reaching the front face.
            if (p0 > -(l + .5f * footLength)) return false;
            float best = float.PositiveInfinity;
            for (int i = 0; i <= 4; i++)
            {
                float ts = stance * math.lerp(s.VaultStanceMinimumFactor, s.VaultStanceMaximumFactor, i / 4f);
                float p = p0 + speed * ts;
                // A folded leg needs a finite swing interval before its leading envelope reaches the wall.
                float foldSeconds = math.sqrt(l / g) * s.VaultFoldTimeFactor;
                if (ts + foldSeconds > (-s.VaultFoldFrontFraction * l - p0) / speed) continue;
                float vy = math.max(ClearingSpeed(p + s.VaultBallisticPaddingFraction * l, y0, required, o.Depth + 2f * s.VaultBallisticPaddingFraction * l, speed, g), minimum);
                float ge = g;
                if (vy > cap) continue;
                // max |S''| = 10 / sqrt(3); the load displacement is vy*ts/4 over ts/2.
                // The default 23 g budget is the lower end of the supplied jump comparison, not human physiology.
                if (ts < 10f / math.sqrt(3f) * vy / (s.VaultLoadAccelerationG * g)) continue;
                // The lead foot lands beyond the back face (heel clear by the margin).
                float flight = (vy + math.sqrt(math.max(0f, vy * vy + 2f * ge * (y0 - landY)))) / ge;
                float landing = p + speed * flight + s.VaultLandingReachFraction * l;
                if (landing - .5f * footLength < o.Depth + s.VaultClearanceFraction * l) continue;
                // Least vertical speed among geometrically feasible running takeoffs.
                float score = vy;
                if (score >= best) continue;
                best = score;
                toeOff = ts; verticalSpeed = vy; gravity = ge;
            }
            return best < float.PositiveInfinity;
        }

        /// <summary>Penetration depth (metres, 0 when clear) against the wall's depth/height rectangle, extruded
        /// along Right. Minimizes signed distance over the entire segment, so a thin wall cannot fall between
        /// sample points. This model intentionally has no finite lateral wall bounds.</summary>
        public static float Penetration(in UHPAVaultObstacle o, float3 a, float3 b, float r)
        {
            float2 start = new float2(math.dot(a - o.EdgePoint, o.Into), a.y - o.FloorHeight);
            float2 finish = new float2(math.dot(b - o.EdgePoint, o.Into), b.y - o.FloorHeight);
            float2 delta = finish - start;
            float2 size = new float2(o.Depth, o.EdgePoint.y - o.FloorHeight);
            float minimum = math.min(BoxDistance(start, size), BoxDistance(finish, size));
            // In the interior the signed distance is the maximum of four affine face distances. Its minimum
            // is at an endpoint or an intersection of two of those lines. Outside, the nearest feature is an
            // edge (covered by the same candidates) or a vertex (segment projection below).
            float4 offset = new float4(-start.x, start.x - size.x, -start.y, start.y - size.y);
            float4 rate = new float4(-delta.x, delta.x, -delta.y, delta.y);
            for (int i = 0; i < 4; i++)
            {
                if (math.abs(rate[i]) > 1e-12f)
                {
                    float t = math.saturate(-offset[i] / rate[i]);
                    minimum = math.min(minimum, BoxDistance(start + delta * t, size));
                }
                for (int j = i + 1; j < 4; j++)
                {
                    float denominator = rate[i] - rate[j];
                    if (math.abs(denominator) <= 1e-12f) continue;
                    float t = math.saturate((offset[j] - offset[i]) / denominator);
                    minimum = math.min(minimum, BoxDistance(start + delta * t, size));
                }
                float2 corner = new float2((i & 1) == 0 ? 0f : size.x, (i & 2) == 0 ? 0f : size.y);
                float along = math.saturate(math.dot(corner - start, delta) / math.max(math.lengthsq(delta), 1e-12f));
                minimum = math.min(minimum, BoxDistance(start + delta * along, size));
            }
            return math.max(0f, r - minimum);
        }

        private static float BoxDistance(float2 point, float2 size)
        {
            float2 d = math.abs(point - size * .5f) - size * .5f;
            return math.length(math.max(d, 0f)) + math.min(math.cmax(d), 0f);
        }

        /// <summary>Reject malformed armed commands before they can contaminate the gait's stored plan.
        /// The planner uses a horizontal orthonormal depth/width frame and positive dimensions.</summary>
        public static bool ValidCommand(in UHPAVaultCommand command)
        {
            if (command.Armed == 0 || command.Obstacle.Valid == 0) return true;
            var o = command.Obstacle;
            const float tolerance = 1e-3f;
            return GaitMath.Finite(o.EdgePoint) && GaitMath.Finite(o.Into) && GaitMath.Finite(o.Right)
                && GaitMath.Finite(o.TopNormal) && math.isfinite(o.Depth) && o.Depth > 0f
                && math.isfinite(o.Height) && o.Height > 0f && math.isfinite(o.FloorHeight)
                && math.isfinite(o.BackFloorHeight) && o.EdgePoint.y > o.FloorHeight
                && math.abs(math.lengthsq(o.Into) - 1f) < tolerance
                && math.abs(math.lengthsq(o.Right) - 1f) < tolerance
                && math.abs(math.lengthsq(o.TopNormal) - 1f) < tolerance
                && math.abs(math.dot(o.Into, o.Right)) < tolerance
                && math.abs(o.Into.y) < tolerance && math.abs(o.Right.y) < tolerance
                && o.TopNormal.y > 0f;
        }
    }

    public static partial class GaitCycle
    {
        /// <summary>Advance an engaged vault; finish it into the gait. True while the vault poses the body (the
        /// gait cycle is frozen, as during the mantle).</summary>
        internal static bool VaultAdvance(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input)
        {
            ref var v = ref state.Vault;
            if (VaultActive(v.Phase))
            {
                v.Seconds += input.DeltaTime;
                v.Phase = v.Seconds < v.ToeOff ? UHPAVaultPhase.Takeoff : v.Seconds < v.Touchdown ? UHPAVaultPhase.Flight : UHPAVaultPhase.Landing;
                if (v.Seconds < v.End)
                {
                    state.PreviousRootPosition = input.RootPosition;
                    state.PreviousRootRotation = input.RootRotation;
                    return true;
                }
                VaultReseed(ref state, body, s, input);
                v.Phase = UHPAVaultPhase.None;
                v.Completed++;
                v.BlendOut = 1f;
                v.InertiaPending = 1;
                v.InertiaSeconds = 0f;
                return false;
            }
            if (v.BlendOut > 0f)
            {
                v.InertiaSeconds += input.DeltaTime;
                v.BlendOut = math.max(0f, 1f - v.InertiaSeconds / s.VaultBlendOutSeconds);
            }
            return false;
        }

        private static bool VaultActive(UHPAVaultPhase phase)
            => phase == UHPAVaultPhase.Takeoff || phase == UHPAVaultPhase.Flight || phase == UHPAVaultPhase.Landing;

        /// <summary>After the gait output: arm and engage during a planted stance, pose an engaged vault, or hand the pose
        /// back to the gait through the exit inertialization.</summary>
        internal static void VaultApply(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, ref UHPAGaitOutput output)
        {
            ref var v = ref state.Vault;
            if (!VaultActive(v.Phase))
            {
                if (v.BlendOut > 0f) VaultInertia(ref v, body, s, input, ref output);
                VaultArm(ref state, body, s, input, output);
            }
            if (VaultActive(v.Phase)) VaultPose(ref state, body, s, input, ref output);
            output.Vault = new UHPAVaultOutput
            {
                Phase = v.Phase, Seconds = v.Seconds, Duration = v.End,
                Blend = VaultActive(v.Phase) ? 1f : VaultCycle.S(v.BlendOut),
                TrailLeft = v.TrailLeft, HandLeft = v.TrailLeft, HandUsed = v.HandUsed,
                ToeOff = v.ToeOff, HandPlant = v.HandPlant, HandRelease = v.HandRelease, Touchdown = v.Touchdown,
                Completed = v.Completed, Missed = v.Missed
            };
        }

        // Armed: choose a feasible contact plan within the current planted foot's remaining stance.
        private static void VaultArm(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, in UHPAGaitOutput output)
        {
            ref var v = ref state.Vault;
            var command = input.Vault;
            bool leftPlanted = state.LeftFoot.Planted != 0, rightPlanted = state.RightFoot.Planted != 0;
            float3 hip = input.RootPosition + math.mul(input.RootRotation, body.HipsReference + output.PelvisOffsetInRoot);
            bool tracked = v.Tracked != 0;
            bool leftDown = tracked && leftPlanted && v.LeftWasPlanted == 0;
            float3 leftVelocity = tracked ? (output.LeftFoot.Position - v.PreviousLeftAnkle) / math.max(input.DeltaTime, 1e-4f) : float3.zero;
            float3 rightVelocity = tracked ? (output.RightFoot.Position - v.PreviousRightAnkle) / math.max(input.DeltaTime, 1e-4f) : float3.zero;
            float3 hipVelocity = tracked ? (hip - v.PreviousHip) / math.max(input.DeltaTime, 1e-4f) : float3.zero;
            v.LeftWasPlanted = (byte)(leftPlanted ? 1 : 0);
            v.RightWasPlanted = (byte)(rightPlanted ? 1 : 0);
            v.PreviousLeftAnkle = output.LeftFoot.Position;
            v.PreviousRightAnkle = output.RightFoot.Position;
            v.PreviousHip = hip;
            v.Tracked = 1;
            if (command.Armed == 0 || command.Obstacle.Valid == 0)
            {
                if (v.Phase == UHPAVaultPhase.Armed || v.Phase == UHPAVaultPhase.Missed) v.Phase = UHPAVaultPhase.None;
                return;
            }
            var o = command.Obstacle;
            float depth = math.dot(hip - o.EdgePoint, o.Into);
            // Past the face (a finished vault the host has not disarmed yet, or a body already beside it).
            if (depth >= 0f) { if (v.Phase == UHPAVaultPhase.Armed) v.Phase = UHPAVaultPhase.None; return; }
            if (v.Phase == UHPAVaultPhase.Missed) return;
            v.Phase = UHPAVaultPhase.Armed;
            v.Obstacle = o;
            if (!leftPlanted && !rightPlanted) return;
            if ((state.Jump.Phase == UHPAJumpPhase.Air || state.Jump.Phase == UHPAJumpPhase.Crouch) || state.Crawl.Blend > 0f || MantleEngaged(state)) return;
            float l = math.max(body.MinimumLegReach, 1e-4f);
            float speed = math.dot(input.ActualVelocity, o.Into);
            if (speed < VaultCycle.MinimumSpeed(body, s)) return;
            bool trailLeft = leftPlanted && (!rightPlanted || leftDown);
            // The selected speed vault uses the takeoff foot's same-side hand. A held hand cannot plant.
            bool hand = (trailLeft ? input.LeftHandHeld : input.RightHandHeld) == 0;
            float rate = speed / math.max(state.Stride, 1e-3f);
            float selectedPhase = trailLeft ? state.LeftFoot.Phase : state.RightFoot.Phase;
            if (selectedPhase >= state.DutyFactor) return;
            float stance = (state.DutyFactor - selectedPhase) / rate;
            float landingLead = math.max(s.VaultLandingReachFraction * l, .5f * state.DutyFactor * state.Stride);
            var beforePlan = state;
            var bestPlan = state;
            bool found = false;
            float bestSpeed = float.PositiveInfinity;
            // Compare complete plans for candidate remaining-stance durations: a lower ballistic speed
            // can still leave no reachable palm or too little time to fold the takeoff leg.
            float hipHeight = body.HipsReference.y - .5f * (body.LeftLeg.ContactReference.y + body.RightLeg.ContactReference.y);
            bool extend = o.Height > hipHeight && s.VaultStanceMaximumFactor > 1f;
            for (int candidate = 0; candidate <= (extend ? 6 : 4); candidate++)
            {
                var candidateSettings = s;
                float factor = candidate <= 4
                    ? math.lerp(s.VaultStanceMinimumFactor, math.min(s.VaultStanceMaximumFactor, 1f), candidate / 4f)
                    : math.lerp(1f, s.VaultStanceMaximumFactor, (candidate - 4) / 2f);
                candidateSettings.VaultStanceMinimumFactor = candidateSettings.VaultStanceMaximumFactor = factor;
                if (!VaultCycle.TryTakeoff(o, body, candidateSettings, depth, hip.y, speed, stance, out _, out float vy, out _, landingLead)
                    || vy >= bestSpeed) continue;
                state = beforePlan;
                VaultCapture(ref state, body, candidateSettings, input, output, o, trailLeft, hand, depth, speed, stance,
                    trailLeft ? rightVelocity : leftVelocity, hipVelocity);
                bool reachable = VaultTakeoffReachable(v, body, s, input);
                if (v.HandUsed == 0 || !reachable) continue;
                found = true; bestSpeed = vy; bestPlan = state;
            }
            state = found ? bestPlan : beforePlan;
            if (found) return;
            if (depth > -(l + .5f * s.FootLengthHeightFraction * body.Height))
            {
                v.Phase = UHPAVaultPhase.Missed;
                v.Missed++;
            }
        }

        // Capture the plan from the current planted stance.
        private static void VaultCapture(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, in UHPAGaitOutput output, in UHPAVaultObstacle o, bool trailLeft, bool hand,
            float depth, float speed, float stance, float3 leadVelocity, float3 hipVelocity)
        {
            ref var v = ref state.Vault;
            float l = math.max(body.MinimumLegReach, 1e-4f), g = s.Gravity;
            float landingLead = math.max(s.VaultLandingReachFraction * l, .5f * state.DutyFactor * state.Stride);
            float3 hip = input.RootPosition + math.mul(input.RootRotation, body.HipsReference + output.PelvisOffsetInRoot);
            VaultCycle.TryTakeoff(o, body, s, depth, hip.y, speed, stance, out float toeOff, out float vy, out float ge, landingLead);
            v.Obstacle = o;
            v.Seconds = 0f;
            v.TrailLeft = (byte)(trailLeft ? 1 : 0);
            // The legs swing opposite the takeoff foot and planted palm (root frame).
            float3 rootRight = math.mul(input.RootRotation, new float3(1, 0, 0));
            v.Side = trailLeft ? 1f : -1f;
            v.Speed = speed;
            v.Lateral = math.dot(hip - o.EdgePoint, o.Right);
            v.StartDepth = depth;
            v.StartHeight = hip.y;
            v.LandHeight = VaultCycle.LandingHeight(body, s, o.BackFloorHeight, landingLead);
            v.StartPelvisRotation = output.PelvisRotation;
            v.StartLean = output.TorsoLeanRadians;
            v.StartCounterYaw = output.TorsoCounterYawRadians;
            v.ToeOff = toeOff;
            // Push from the low point of the stance over its second half at constant acceleration: the hips
            // gain vy over Push, so they rise vy·Push/2 from the low point (no tuned dip).
            v.Push = .5f * toeOff;
            v.VerticalSpeed = vy;
            v.Gravity = ge;
            v.Apex = toeOff + vy / ge;
            float fall = math.sqrt(math.max(0f, vy * vy + 2f * ge * (hip.y - v.LandHeight)));
            v.Touchdown = toeOff + (vy + fall) / ge;
            // Landing absorption as the jump's (spec jump.md): depth from the impact speed, critically damped.
            v.ImpactSpeed = fall;
            float absorb = l * math.lerp(s.JumpAbsorbMinFraction, s.JumpAbsorbMaxFraction, math.saturate(fall / math.sqrt(2f * g * l)));
            v.Omega = fall > 1e-3f ? fall / (math.E * absorb) : 4f / math.max(stance, 1e-3f);
            // The lead foot carries the body for a running stance, at least until the absorption peaks; then the
            // trail foot lands as the next stride.
            v.End = v.Touchdown + math.max(state.DutyFactor * state.Stride / speed, 1f / v.Omega);
            float Time(float d) => (d - depth) / speed;
            // The legs reach the face this far ahead of the hips, and have passed the back face once the hip joints
            // (thigh radius) have.
            float thigh = s.VaultThighRadiusFraction * body.Height;
            v.CrossStart = Time(-s.VaultFoldFrontFraction * l);
            v.CrossEnd = math.clamp(Time(o.Depth + thigh + 2f * s.VaultClearanceFraction * l), v.Apex, v.Touchdown - s.VaultStartHalfLife);
            v.LandStart = v.Apex;
            // Palm: on the top under the planting shoulder, in the middle of a thin top.
            var arm = trailLeft ? body.LeftArm : body.RightArm;
            float halfPalm = UHPAMantleQuery.HalfPalm(body);
            float palmDepth = o.Depth < 2f * halfPalm ? .5f * o.Depth : math.clamp(.5f * o.Depth, halfPalm, o.Depth - halfPalm);
            float shoulderLateral = math.abs(arm.UpperReference.x - body.HipsReference.x) + .5f * (arm.UpperReference.y - body.HipsReference.y);
            v.Palm = o.EdgePoint + o.Into * palmDepth + o.Right * (v.Lateral + math.dot(rootRight * (-v.Side * shoulderLateral), o.Right));
            v.Palm.y = o.EdgePoint.y;
            v.HandPlant = math.clamp(Time(palmDepth - VaultCycle.PlantLeadFraction * l), toeOff + .02f, v.Apex);
            v.HandRelease = math.clamp(Time(palmDepth + VaultCycle.ReleaseLagFraction * l), v.HandPlant + .08f, v.Touchdown - .04f);
            v.HandUsed = 0;
            if (hand)
            {
                float first = -1f, last = -1f;
                for (int sample = 0; sample <= 100; sample++)
                {
                    float at = math.lerp(toeOff + .01f, v.Touchdown, sample / 100f);
                    float3 wrist = v.Palm + o.TopNormal * CrawlContact.PalmDepth(arm, body, s);
                    VaultReachRoll(v, body, s, input, arm, VaultHip(v, at), at, wrist, out _, out bool reachable);
                    if (reachable)
                    { if (first < 0f) first = at; last = at; }
                }
                last = math.min(last, v.Touchdown - s.VaultHandReleaseSeconds);
                if (last - first >= 2f * halfPalm / speed && first >= 0f)
                { v.HandPlant = first; v.HandRelease = math.min(last, v.Touchdown - s.VaultHandReleaseSeconds); v.HandUsed = 1; }
            }
            // Contacts: the trail foot where it just landed; the lead lands first beyond the obstacle, the trail
            // foot steps on ahead of the hips at the end, both in their own lanes on the landing floor.
            var trailLeg = trailLeft ? body.LeftLeg : body.RightLeg;
            var leadLeg = trailLeft ? body.RightLeg : body.LeftLeg;
            var trailOut = trailLeft ? output.LeftFoot : output.RightFoot;
            var leadOut = trailLeft ? output.RightFoot : output.LeftFoot;
            v.TrailContact = trailOut.Position;
            v.TrailRotation = trailOut.Rotation;
            float3 up = new float3(0, 1, 0);
            float3 normal = up;
            quaternion yawRoot = input.RootRotation;
            float leadAlong = math.dot(math.mul(yawRoot, leadLeg.ContactReference - body.HipsReference), o.Into);
            float trailAlong = math.dot(math.mul(yawRoot, trailLeg.ContactReference - body.HipsReference), o.Into);
            float laneLead = math.dot(math.mul(yawRoot, leadLeg.ContactReference - body.HipsReference), o.Right);
            float laneTrail = math.dot(math.mul(yawRoot, trailLeg.ContactReference - body.HipsReference), o.Right);
            float3 leadContact = o.EdgePoint + o.Into * (depth + speed * v.Touchdown + landingLead + leadAlong)
                + o.Right * (v.Lateral + laneLead);
            leadContact.y = o.BackFloorHeight;
            float3 trailContact = o.EdgePoint + o.Into * (depth + speed * v.End + landingLead + trailAlong)
                + o.Right * (v.Lateral + laneTrail);
            trailContact.y = o.BackFloorHeight;
            quaternion leadRotation = GaitMath.FootRotation(yawRoot, leadLeg, normal, s);
            quaternion trailRotation = GaitMath.FootRotation(yawRoot, trailLeg, normal, s);
            v.LeadLanding = leadContact + math.mul(math.mul(leadRotation, math.inverse(leadLeg.EndRotationInRoot)), leadLeg.EndReference - leadLeg.ContactReference);
            v.TrailLanding = trailContact + math.mul(math.mul(trailRotation, math.inverse(trailLeg.EndRotationInRoot)), trailLeg.EndReference - trailLeg.ContactReference);
            if (trailLeft) { v.LandingRotationLeft = trailRotation; v.LandingRotationRight = leadRotation; }
            else { v.LandingRotationLeft = leadRotation; v.LandingRotationRight = trailRotation; }
            // Blend in from the gait pose: hips and lead foot offsets (and rates) against the core path decay;
            // rotations ease out of the gait's.
            v.StartHipOffset = float3.zero;
            float3 coreVelocity = o.Into * speed;
            v.StartHipVelocity = hipVelocity - coreVelocity;
            state.Jump = default;
            v.StartPelvisRotation = output.PelvisRotation;
            v.StartHead = output.HeadRotation;
            v.StartLean = output.TorsoLeanRadians;
            v.StartCounterYaw = output.TorsoCounterYawRadians;
            v.StartLeadRotation = leadOut.Rotation;
            v.Phase = UHPAVaultPhase.Takeoff;
            v.BlendOut = 0f;
            v.InertiaPending = 0;
            // The lead foot's offset from its core target at t = 0 (and the rate difference) decays over the knee
            // drive; measured against the core pose of the first frame.
            var frame = VaultFrameAt(v, body, s, input, 0f);
            float3 core = VaultLeadCore(v, body, s, frame, 0f, !trailLeft);
            float3 coreNext = VaultLeadCore(v, body, s, VaultFrameAt(v, body, s, input, 1e-3f), 1e-3f, !trailLeft);
            v.StartLeadOffset = leadOut.Position - core;
            v.StartLeadVelocity = leadVelocity - (coreNext - core) / 1e-3f;
        }

        private static bool VaultTakeoffReachable(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            var leg = v.TrailLeft != 0 ? body.LeftLeg : body.RightLeg;
            int samples = math.max(1, (int)math.ceil(v.ToeOff * 240f));
            for (int k = 0; k <= samples; k++)
            {
                float t = v.ToeOff * k / samples;
                var frame = VaultFrameAt(v, body, s, input, t);
                float3 joint = VaultJoint(body, leg, frame), ankle = v.TrailContact;
                quaternion rotation = v.TrailRotation;
                VaultRollOnToes(leg, input.RootRotation, s.FootLengthHeightFraction * body.Height,
                    math.radians(s.VaultToeOffDegrees) * VaultCycle.S((t - (v.ToeOff - s.VaultToeOffSeconds)) / s.VaultToeOffSeconds), ref ankle, ref rotation);
                if (math.distance(joint, ankle) > leg.Reach) return false;
                float3 knee = MantleCycle.KneePoint(leg, joint, ankle, MantleCycle.KneeBend(leg, ankle - joint, frame.World));
                if (MantleCycle.HipFlexion(leg, knee - joint, frame.World) > 120f) return false;
            }
            return true;
        }

        /// <summary>Core hips (world) at t seconds from the start of the selected takeoff stance: horizontal speed kept; height through
        /// the stance (load to the low point, push at constant acceleration), the ballistic arc and the landing
        /// absorption (critically damped, as the jump).</summary>
        private static float3 VaultHip(in UHPAVaultState v, float t)
        {
            var o = v.Obstacle;
            float3 p = o.EdgePoint + o.Into * (v.StartDepth + v.Speed * t) + o.Right * v.Lateral;
            p.y = VaultHipHeight(v, t);
            return p;
        }

        private static float VaultHipHeight(in UHPAVaultState v, float t)
        {
            float y0 = v.StartHeight, vy = v.VerticalSpeed;
            if (t < v.ToeOff)
            {
                float load = v.ToeOff - v.Push;
                float low = y0 - .5f * vy * v.Push;
                if (t < load) return math.lerp(y0, low, VaultCycle.S(t / math.max(load, 1e-4f)));
                float u = (t - load);
                return low + .5f * vy / math.max(v.Push, 1e-4f) * u * u;
            }
            if (t < v.Touchdown)
            {
                float u = t - v.ToeOff;
                return y0 + vy * u - .5f * v.Gravity * u * u;
            }
            return v.LandHeight + VaultAbsorb(v, t);
        }

        // Landing absorption offset (metres, negative) and the jump's critically damped response.
        private static float VaultAbsorb(in UHPAVaultState v, float t)
        {
            float u = math.max(0f, t - v.Touchdown);
            return -v.ImpactSpeed * u * math.exp(-v.Omega * u);
        }

        // Style rises after toe-off, holds through the apex/obstacle-centre crossing, then fades to landing.
        private static float VaultStyle(in UHPAVaultState v, float t)
        {
            if (t < v.ToeOff) return 0f;
            if (t < v.CrossStart) return VaultCycle.S((t - v.ToeOff) / math.max(v.CrossStart - v.ToeOff, 1e-4f));
            float release = math.max(v.Apex, (.5f * v.Obstacle.Depth - v.StartDepth) / v.Speed);
            release = math.min(release, v.Touchdown - .01f);
            if (t < release) return 1f;
            return 1f - VaultCycle.S((t - release) / math.max(v.Touchdown - release, 1e-4f));
        }

        /// <summary>Root-frame pelvis rotation at t with a given extra roll (radians) toward the palm, and the spine
        /// lean and counter-yaw that go with it. The pelvis turns toward the legs' side and tilts that hip up (the
        /// legs swing over sideways), the trunk leans back over the crossing and the chest keeps facing forward
        /// (hypotheses from the reference frames; profile angles).</summary>
        private static quaternion VaultPelvis(in UHPAVaultState v, in UHPAGaitSettings s, float t, float roll,
            out float lean, out float counter)
        {
            float w = VaultStyle(v, t);
            float yaw = v.Side * math.radians(s.VaultPelvisYawDegrees) * w;
            float tilt = v.Side * (math.radians(s.VaultPelvisRollDegrees) * w + roll);
            float back = math.radians(s.VaultLeanBackDegrees) * w;
            // Reaching for the top the trunk leans forward through the takeoff (half the jump crouch lean, at the
            // plant), then back over the crossing.
            float reach = .5f * math.radians(s.JumpCrouchLeanDegrees) * VaultCycle.S(t / math.max(v.HandPlant, 1e-3f))
                * (1f - VaultCycle.S((t - v.HandPlant) / math.max(v.CrossStart - v.HandPlant, .05f)));
            lean = reach - .5f * back;
            counter = -.8f * yaw;
            quaternion style = math.mul(quaternion.RotateY(yaw), math.mul(quaternion.RotateZ(tilt), quaternion.RotateX(-.5f * back)));
            return style;
        }

        private struct VaultFrame
        {
            public float3 Hip;
            public quaternion Pelvis, World;
            public float Lean, Counter, Roll;
            public float PalmWeight;
            public float3 PalmPoint;
            public byte PalmPlanted;
        }

        // Hips, pelvis, trunk and palm at t (world). The pelvis rolls further toward the palm when the shoulder
        // must come down to it (bisection, as the mantle's required pitch).
        private static VaultFrame VaultFrameAt(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, float t)
        {
            float3 hip = VaultHip(v, t) + Decay(v.StartHipOffset, v.StartHipVelocity, t, s.VaultStartHalfLife);
            var frame = new VaultFrame { Hip = hip };
            float roll = 0f;
            if (v.HandUsed != 0)
            {
                var arm = v.TrailLeft != 0 ? body.LeftArm : body.RightArm;
                float3 wrist = v.Palm + v.Obstacle.TopNormal * CrawlContact.PalmDepth(arm, body, s);
                float maximum = CrawlBodySolver.MaximumArmDistance(arm);
                float reach = math.saturate(t / math.max(v.HandPlant, 1e-3f));
                float release = math.saturate((t - v.HandRelease) / s.VaultHandReleaseSeconds);
                float support = VaultCycle.S(reach) * (1f - VaultCycle.S(release));
                float needed = VaultReachRoll(v, body, s, input, arm, hip, t, wrist, out float distance, out _);
                // Keep the final planted leg under an upright pelvis. Extra reach roll begins after
                // toe-off and reaches its required value at hand contact.
                float rollIn = VaultCycle.S((t - v.ToeOff) / math.max(v.HandPlant - v.ToeOff, 1e-3f));
                roll = needed * rollIn * (1f - VaultCycle.S(release));
                // An unreachable contact is marked unplanted; its wrist target is reach-clamped below.
                float feasible = 1f - VaultCycle.S((distance - maximum) / (.07f * maximum));
                frame.PalmWeight = VaultCycle.S(reach / .5f) * (1f - VaultCycle.S(release));
                frame.PalmPlanted = (byte)(reach >= 1f && release <= 0f && feasible >= .999f ? 1 : 0);
                frame.PalmPoint = VaultPalmPath(v, body, reach, release);
            }
            frame.Roll = roll;
            frame.Pelvis = VaultPelvis(v, s, t, roll, out frame.Lean, out frame.Counter);
            // Out of the gait's rotations at the touchdown.
            float w = VaultCycle.S(t / s.VaultRotationBlendSeconds);
            frame.Pelvis = math.mul(frame.Pelvis, math.slerp(v.StartPelvisRotation, quaternion.identity, w));
            frame.Lean += v.StartLean * (1f - w);
            frame.Counter += v.StartCounterYaw * (1f - w);
            frame.World = math.mul(input.RootRotation, frame.Pelvis);
            if (frame.PalmWeight > 0f && frame.PalmPlanted == 0)
            {
                var arm = v.TrailLeft != 0 ? body.LeftArm : body.RightArm;
                float depth = CrawlContact.PalmDepth(arm, body, s);
                float3 wrist = frame.PalmPoint + v.Obstacle.TopNormal * depth;
                float3 shoulder = hip + math.mul(input.RootRotation, MantleCycle.ShoulderInRoot(body, arm,
                    float3.zero, frame.Pelvis, math.mul(quaternion.RotateY(frame.Counter), quaternion.RotateX(frame.Lean))));
                float3 delta = wrist - shoulder;
                float maximum = s.VaultArmReachFraction * CrawlBodySolver.MaximumArmDistance(arm);
                if (math.lengthsq(delta) > maximum * maximum)
                    wrist = shoulder + math.normalizesafe(delta) * maximum;
                frame.PalmPoint = wrist - v.Obstacle.TopNormal * depth;
            }
            return frame;
        }

        private static float VaultReachRoll(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, in UHPALimbData arm, float3 hip, float t, float3 wrist, out float distance, out bool reachable)
        {
            reachable = false;
            float target = s.VaultArmReachFraction * CrawlBodySolver.MaximumArmDistance(arm);
            float maximum = math.radians(s.VaultExtraRollDegrees);
            float best = 0f;
            distance = VaultShoulderDistance(v, body, s, input, arm, hip, t, 0f, wrist);
            if (distance <= target) { reachable = true; return 0f; }
            for (int sample = 1; sample <= 16; sample++)
            {
                float angle = maximum * sample / 16f;
                float d = VaultShoulderDistance(v, body, s, input, arm, hip, t, angle, wrist);
                if (d < distance) { distance = d; best = angle; }
                if (d > target) continue;
                float low = maximum * (sample - 1) / 16f, high = angle;
                for (int k = 0; k < 10; k++)
                {
                    float mid = .5f * (low + high);
                    if (VaultShoulderDistance(v, body, s, input, arm, hip, t, mid, wrist) > target) low = mid; else high = mid;
                }
                distance = target;
                reachable = true;
                return high;
            }
            return best;
        }

        private static float VaultShoulderDistance(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, in UHPALimbData arm, float3 hip, float t, float roll, float3 wrist)
        {
            quaternion pelvis = VaultPelvis(v, s, t, roll, out float lean, out float counter);
            float w = VaultCycle.S(t / s.VaultRotationBlendSeconds);
            pelvis = math.mul(pelvis, math.slerp(v.StartPelvisRotation, quaternion.identity, w));
            lean += v.StartLean * (1f - w);
            counter += v.StartCounterYaw * (1f - w);
            float3 shoulder = hip + math.mul(input.RootRotation, MantleCycle.ShoulderInRoot(body, arm, float3.zero, pelvis,
                math.mul(quaternion.RotateY(counter), quaternion.RotateX(lean))));
            return math.distance(shoulder, wrist);
        }

        // Palm path: an arc forward, up and down onto the spot (reach 0..1), then a push back and up as it lets go.
        private static float3 VaultPalmPath(in UHPAVaultState v, in UHPABodyData body, float reach, float release)
        {
            float l = body.MinimumLegReach;
            float3 up = v.Obstacle.TopNormal, back = -v.Obstacle.Into;
            if (release > 0f) return v.Palm + up * (.08f * l * math.sin(.5f * math.PI * release)) + back * (.04f * l * release);
            if (reach >= 1f) return v.Palm;
            float e = reach * reach * (3f - 2f * reach);
            float3 p0 = v.Palm + back * (.45f * l) + up * (.2f * l), p1 = v.Palm + back * (.35f * l) + up * (.2f * l);
            float3 p2 = v.Palm + back * (.1f * l) + up * (.12f * l);
            float k = 1f - e;
            return k * k * k * p0 + 3f * k * k * e * p1 + 3f * k * e * e * p2 + e * e * e * v.Palm;
        }

        private static float3 VaultJoint(in UHPABodyData body, in UHPALimbData leg, in VaultFrame frame)
            => frame.Hip + math.mul(frame.World, leg.UpperReference - body.HipsReference);

        // Both legs tuck toward the side opposite the palm; their hip joints preserve anatomical spacing
        // (pelvis-frame offsets are profile hypotheses).
        private static float3 VaultTuck(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s, in UHPALimbData leg, in VaultFrame frame)
        {
            float l = body.MinimumLegReach;
            return VaultJoint(body, leg, frame) + math.mul(frame.World, new float3(v.Side * s.VaultTuckSideFraction * l, -s.VaultTuckDownFraction * l, s.VaultTuckForwardFraction * l));
        }

        // Lead foot core target (ankle, world) before the start offset decay: tucked, then down onto its landing.
        private static float3 VaultLeadCore(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s,
            in VaultFrame frame, float t, bool left)
        {
            var leg = left ? body.LeftLeg : body.RightLeg;
            float3 tuck = VaultTuck(v, body, s, leg, frame);
            if (t <= v.LandStart) return tuck;
            float u = math.saturate((t - v.LandStart) / math.max(v.Touchdown - v.LandStart, 1e-4f));
            return VaultArc(VaultJoint(body, leg, frame), tuck, v.LeadLanding, VaultCycle.S(u));
        }

        private static void VaultPose(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, ref UHPAGaitOutput output)
        {
            ref var v = ref state.Vault;
            float t = v.Seconds;
            float l = math.max(body.MinimumLegReach, 1e-4f);
            var frame = VaultFrameAt(v, body, s, input, t);
            bool trailLeft = v.TrailLeft != 0;
            var left = VaultFoot(v, body, s, input, frame, t, true, trailLeft);
            var right = VaultFoot(v, body, s, input, frame, t, false, trailLeft);
            float3 across = math.mul(input.RootRotation, new float3(1, 0, 0));
            float minimumSeparation = .25f * math.distance(body.LeftLeg.UpperReference, body.RightLeg.UpperReference);
            for (int pass = 0; pass < 5; pass++)
            {
                float separation = math.dot(right.Position - left.Position, across);
                if (separation < minimumSeparation)
                {
                    float correction = minimumSeparation - separation;
                    float leftShare = left.Planted != 0 ? 0f : right.Planted != 0 ? 1f : .5f;
                    left.Position -= across * (correction * leftShare);
                    left.ContactPosition -= across * (correction * leftShare);
                    right.Position += across * (correction * (1f - leftShare));
                    right.ContactPosition += across * (correction * (1f - leftShare));
                }
                VaultContactLimits(body.LeftLeg, body, s, v.Obstacle, frame, ref left);
                VaultContactLimits(body.RightLeg, body, s, v.Obstacle, frame, ref right);
            }
            output.LeftFoot = left;
            output.RightFoot = right;
            output.PelvisOffsetInRoot = math.mul(math.inverse(input.RootRotation), frame.Hip - input.RootPosition) - body.HipsReference;
            output.PelvisRotation = frame.Pelvis;
            // Landing: the trunk flexes with the absorption, as the jump's landing.
            float drop = -VaultAbsorb(v, t) / l;
            float lean = frame.Lean + math.radians(s.JumpCrouchLeanDegrees) * math.min(1.5f, drop / math.max(s.JumpCrouchFraction, 1e-3f));
            output.TorsoLeanRadians = lean;
            output.TorsoCounterYawRadians = frame.Counter;
            // The head follows a third of the trunk and looks ahead along the run toward the landing.
            quaternion trunk = math.mul(math.mul(quaternion.RotateY(frame.Counter), quaternion.RotateX(lean)), frame.Pelvis);
            float3 head = frame.Hip + new float3(0, body.HeadReference.y - body.HipsReference.y, 0);
            float3 ahead = v.LeadLanding + v.Obstacle.Into * (1.5f * l);
            float3 gazeDirection = ahead - head;
            float gaze = math.clamp(math.atan2(-gazeDirection.y, math.max(math.length(gazeDirection.xz), 1e-3f)), -.3f, .6f);
            quaternion desired = math.mul(quaternion.RotateX(gaze), math.slerp(quaternion.identity, trunk, .35f));
            output.HeadRotation = math.slerp(v.StartHead, math.mul(math.inverse(trunk), desired), VaultCycle.S(t / s.VaultRotationBlendSeconds));
            // Arms: the free arm up and forward for balance (the jump's flight arm), the palm arm reaching forward
            // to the top and blended onto the palm by its weight (motion source, via the mantle palm channel).
            float midline = (body.LeftArm.UpperReference.x + body.RightArm.UpperReference.x) * .5f;
            float elbow = math.radians(s.RunElbowDegrees);
            float flight = VaultCycle.S(t / math.max(v.ToeOff, 1e-3f)) * (1f - VaultCycle.S((t - v.Touchdown) / math.max(v.End - v.Touchdown, 1e-3f)));
            float free = math.lerp(math.radians(s.RunArmDegrees), math.radians(s.JumpArmForwardDegrees), flight);
            float reachArm = math.lerp(math.radians(s.RunArmDegrees), math.radians(s.VaultReachArmDegrees), flight);
            bool palmLeft = trailLeft;
            output.LeftHand = HandOutput(body.LeftArm, body.LeftLeg, -1f, palmLeft ? reachArm : free, math.lerp(elbow, s.VaultFreeElbowRadians, flight),
                input.LeftHandHeld, default, midline);
            output.RightHand = HandOutput(body.RightArm, body.RightLeg, 1f, palmLeft ? free : reachArm, math.lerp(elbow, s.VaultFreeElbowRadians, flight),
                input.RightHandHeld, default, midline);
            output.LeftHand.HasArmClearance = output.RightHand.HasArmClearance = 0;
            output.Mantle = new UHPAMantleOutput
            {
                Blend = 1f,
                Phase = UHPAMantlePhase.None,
                Time = t / math.max(v.End, 1e-3f),
                PalmNormal = v.Obstacle.TopNormal,
                LeftPalm = palmLeft ? frame.PalmPoint : float3.zero,
                RightPalm = palmLeft ? float3.zero : frame.PalmPoint,
                LeftPalmWeight = palmLeft ? frame.PalmWeight : 0f,
                RightPalmWeight = palmLeft ? 0f : frame.PalmWeight,
                LeftPalmPlanted = palmLeft ? frame.PalmPlanted : (byte)0,
                RightPalmPlanted = palmLeft ? (byte)0 : frame.PalmPlanted,
                KneeHingeWeight = 1f
            };
            // Exit pose and its rates for the inertialization that hands the pose back to the gait.
            float dt = math.max(input.DeltaTime, 1e-4f);
            bool first = v.Seconds <= 0f;
            v.ExitLeftFootRate = first ? float3.zero : (left.Position - v.ExitLeftFoot) / dt;
            v.ExitRightFootRate = first ? float3.zero : (right.Position - v.ExitRightFoot) / dt;
            v.ExitPelvisRate = first ? float3.zero : (output.PelvisOffsetInRoot - v.ExitPelvis) / dt;
            v.ExitLeanRate = first ? 0f : (output.TorsoLeanRadians - v.ExitLean) / dt;
            v.PreviousLeftAnkle = left.Position;
            v.PreviousRightAnkle = right.Position;
            v.PreviousHip = frame.Hip;
            v.LeftWasPlanted = left.Planted;
            v.RightWasPlanted = right.Planted;
            v.ExitLeftFoot = left.Position;
            v.ExitRightFoot = right.Position;
            v.ExitPelvis = output.PelvisOffsetInRoot;
            v.ExitLean = output.TorsoLeanRadians;
            v.ExitCounterYaw = output.TorsoCounterYawRadians;
            v.ExitPelvisRotation = output.PelvisRotation;
            v.ExitHead = output.HeadRotation;
            v.ExitLeftFootRotation = left.Rotation;
            v.ExitRightFootRotation = right.Rotation;
        }

        private static float3 VaultArc(float3 joint, float3 start, float3 end, float blend)
        {
            float3 a = start - joint, b = end - joint;
            float length = math.lerp(math.length(a), math.length(b), blend);
            quaternion turn = UHPA.Animation.BurstTwoSegmentSolver.FromToRotation(math.normalizesafe(a), math.normalizesafe(b));
            return joint + math.mul(math.slerp(quaternion.identity, turn, blend), math.normalizesafe(a)) * length;
        }

        private static float3 VaultAnkleOffset(in UHPALimbData leg, quaternion rotation)
            => math.mul(math.mul(rotation, math.inverse(leg.EndRotationInRoot)), leg.EndReference - leg.ContactReference);

        // Roll a foot onto its toes (heel up by angle about the root's lateral axis through the toe).
        private static void VaultRollOnToes(in UHPALimbData leg, quaternion root, float footLength, float angle,
            ref float3 ankle, ref quaternion rotation)
        {
            if (angle <= 0f) return;
            quaternion sole = math.mul(rotation, math.inverse(leg.EndRotationInRoot));
            float3 toe = ankle + math.mul(sole, FootClearance.SoleOffset(leg, footLength, 1));
            quaternion roll = math.mul(math.mul(root, quaternion.RotateX(angle)), math.inverse(root));
            ankle = toe + math.mul(roll, ankle - toe);
            rotation = math.mul(roll, rotation);
        }

        // Apply limits to the final paired targets, after foot ordering. This also runs during exit:
        // a damped offset must not put a sole below its support or over-flex an ankle.
        private static void VaultContactLimits(in UHPALimbData leg, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAVaultObstacle obstacle, in VaultFrame frame, ref UHPAFootGaitOutput foot)
        {
            float3 joint = VaultJoint(body, leg, frame);
            float footLength = s.FootLengthHeightFraction * body.Height;
            for (int pass = 0; pass < 3; pass++)
            {
                float3 knee = MantleCycle.KneePoint(leg, joint, foot.Position, MantleCycle.KneeBend(leg, foot.Position - joint, frame.World));
                // Four degrees below the task ceiling leaves room for the solved rig's numerical error.
                const float flexionLimit = 116f;
                if (foot.Planted == 0 && MantleCycle.HipFlexion(leg, knee - joint, frame.World) > flexionLimit)
                {
                    float3 rest = joint + math.mul(frame.World, math.normalizesafe(leg.EndReference - leg.UpperReference)) * math.distance(joint, foot.Position);
                    float low = 0f, high = 1f;
                    for (int k = 0; k < 12; k++)
                    {
                        float mid = .5f * (low + high);
                        float3 target = VaultArc(joint, foot.Position, rest, mid);
                        knee = MantleCycle.KneePoint(leg, joint, target, MantleCycle.KneeBend(leg, target - joint, frame.World));
                        if (MantleCycle.HipFlexion(leg, knee - joint, frame.World) > flexionLimit) low = mid; else high = mid;
                    }
                    foot.Position = VaultArc(joint, foot.Position, rest, high);
                }
                knee = MantleCycle.KneePoint(leg, joint, foot.Position, MantleCycle.KneeBend(leg, foot.Position - joint, frame.World));
                quaternion sole = math.mul(foot.Rotation, math.inverse(leg.EndRotationInRoot));
                float3 shin = math.mul(math.inverse(sole), knee - foot.Position);
                float angle = math.atan2(shin.z, shin.y);
                float clamped = math.clamp(angle, -math.radians(s.VaultPlantarflexionDegrees), math.radians(math.max(0f, s.AnkleDorsiflexionDegrees - 1f)));
                quaternion correction = math.mul(math.mul(sole, quaternion.RotateX(angle - clamped)), math.inverse(sole));
                if (foot.Planted != 0)
                {
                    float3 pivot = foot.Position + math.mul(sole, FootClearance.SoleOffset(leg, footLength, angle > clamped ? 1 : 0));
                    foot.Position = pivot + math.mul(correction, foot.Position - pivot);
                }
                foot.Rotation = math.mul(correction, foot.Rotation);
                sole = math.mul(foot.Rotation, math.inverse(leg.EndRotationInRoot));
                float floor = math.dot(foot.Position - obstacle.EdgePoint, obstacle.Into) < 0f ? obstacle.FloorHeight : obstacle.BackFloorHeight;
                float lift = 0f;
                for (int point = 0; point < 4; point++)
                    lift = math.max(lift, floor - (foot.Position + math.mul(sole, FootClearance.SoleOffset(leg, footLength, point))).y);
                foot.Position.y += lift;
            }
            foot.ContactPosition = foot.Position - VaultAnkleOffset(leg, foot.Rotation);
        }

        private static UHPAFootGaitOutput VaultFoot(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, in VaultFrame frame, float t, bool left, bool trailLeft)
        {
            var leg = left ? body.LeftLeg : body.RightLeg;
            bool trail = left == trailLeft;
            float l = math.max(body.MinimumLegReach, 1e-4f);
            float footLength = s.FootLengthHeightFraction * body.Height;
            quaternion landing = left ? v.LandingRotationLeft : v.LandingRotationRight;
            // In the air the foot follows the pelvis with the profile's artistic plantarflexion pose.
            quaternion air = math.mul(frame.World, math.mul(quaternion.RotateX(math.radians(s.VaultFlightFootDegrees)), leg.EndRotationInRoot));
            float3 ankle;
            quaternion rotation;
            byte planted = 0;
            if (trail)
            {
                if (t < v.ToeOff)
                {
                    ankle = v.TrailContact;
                    rotation = v.TrailRotation;
                    VaultRollOnToes(leg, input.RootRotation, footLength,
                        math.radians(s.VaultToeOffDegrees) * VaultCycle.S((t - (v.ToeOff - s.VaultToeOffSeconds)) / s.VaultToeOffSeconds),
                        ref ankle, ref rotation);
                    planted = 1;
                }
                else if (t < v.End)
                {
                    float3 rolled = v.TrailContact;
                    quaternion rolledRotation = v.TrailRotation;
                    VaultRollOnToes(leg, input.RootRotation, footLength, math.radians(s.VaultToeOffDegrees), ref rolled, ref rolledRotation);
                    float3 extended = VaultTuck(v, body, s, leg, frame);
                    float out_ = VaultCycle.S((t - v.ToeOff) / math.max(v.CrossStart - v.ToeOff, 1e-3f));
                    float3 joint = VaultJoint(body, leg, frame);
                    ankle = VaultArc(joint, rolled, extended, out_);
                    rotation = math.slerp(rolledRotation, air, out_);
                    if (t > v.CrossEnd)
                    {
                        float u = VaultCycle.S((t - v.CrossEnd) / math.max(v.End - v.CrossEnd, 1e-3f));
                        ankle = VaultArc(VaultJoint(body, leg, frame), ankle, v.TrailLanding, u);
                        rotation = math.slerp(rotation, landing, u);
                    }
                }
                else { ankle = v.TrailLanding; rotation = landing; planted = 1; }
            }
            else
            {
                if (t < v.Touchdown)
                {
                    // The knee drive: from the swing pose at the touchdown into the tuck (start offset decaying),
                    // then down onto the landing.
                    float drive = math.max(v.CrossStart, 1e-3f) * .25f;
                    ankle = VaultLeadCore(v, body, s, frame, t, left) + Decay(v.StartLeadOffset, v.StartLeadVelocity, t, drive);
                    rotation = math.slerp(v.StartLeadRotation, air, VaultCycle.S(t / math.max(v.CrossStart, 1e-3f)));
                    if (t > v.LandStart)
                        rotation = math.slerp(rotation, landing, VaultCycle.S((t - v.LandStart) / math.max(v.Touchdown - v.LandStart, 1e-3f)));
                }
                else
                {
                    ankle = v.LeadLanding;
                    rotation = landing;
                    planted = 1;
                    // The heel comes up as the body passes over the foot (toe-off of the next swing).
                    float span = v.End - v.Touchdown;
                    VaultRollOnToes(leg, input.RootRotation, footLength,
                        math.radians(s.VaultToeOffDegrees) * VaultCycle.S((t - (v.End - .5f * span)) / math.max(.5f * span, 1e-3f)),
                        ref ankle, ref rotation);
                }
            }
            if (planted == 0)
            {
                float3 joint = VaultJoint(body, leg, frame);
                ankle = MantleCycle.KeepLegSpan(leg, joint, frame.World, ankle, MantleCycle.MinimumLegFraction * l, .95f * math.min(l, leg.Reach));

            }
            return new UHPAFootGaitOutput
            {
                Position = ankle,
                Rotation = rotation,
                ContactPosition = ankle - VaultAnkleOffset(leg, rotation),
                Planted = planted,
                Weight = 1f
            };
        }

        // Gait state under the vault's end pose: both feet planted where the vault put them, the trail foot just
        // landed (stance start), the lead foot due to swing; running at the controller's speed; the rest of the
        // landing absorption handed to the jump layer's pelvis spring (same model). Not a reset.
        private static void VaultReseed(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input)
        {
            ref var v = ref state.Vault;
            bool trailLeft = v.TrailLeft != 0;
            int leftSteps = state.LeftFoot.StepCount + 1, rightSteps = state.RightFoot.StepCount + 1;
            float3 up = new float3(0, 1, 0);
            float3 leadContact = v.LeadLanding - VaultAnkleOffset(trailLeft ? body.RightLeg : body.LeftLeg, trailLeft ? v.LandingRotationRight : v.LandingRotationLeft);
            float3 trailContact = v.TrailLanding - VaultAnkleOffset(trailLeft ? body.LeftLeg : body.RightLeg, trailLeft ? v.LandingRotationLeft : v.LandingRotationRight);
            SeedFoot(ref state.LeftFoot, body.LeftLeg, s, input, true, trailLeft ? trailContact : leadContact, up);
            SeedFoot(ref state.RightFoot, body.RightLeg, s, input, false, trailLeft ? leadContact : trailContact, up);
            state.LeftFoot.StepCount = leftSteps;
            state.RightFoot.StepCount = rightSteps;
            float3 velocity = input.ActualVelocity;
            velocity.y = 0f;
            float length = math.max(body.MinimumLegReach, 1e-4f);
            state.SmoothedVelocity = state.PreviousSmoothedVelocity = velocity;
            state.Froude = math.lengthsq(velocity) / (s.Gravity * length);
            // The trail foot starts its stance (phase 0), the lead foot is half a cycle on: past its stance, it
            // swings at once.
            state.Phase = trailLeft ? 0f : .5f;
            state.Transition = UHPAGaitTransition.Moving;
            state.TransitionSeconds = 0f;
            state.PelvisVelocity = float3.zero;
            state.PelvisRotation = quaternion.identity;
            state.TorsoLeanRadians = state.LastOutput.TorsoLeanRadians;
            state.TorsoCounterYawRadians = state.HeadPitchRadians = 0f;
            var previous = state.PreviousInput;
            float3 hip = previous.RootPosition + math.mul(previous.RootRotation, body.HipsReference + state.LastOutput.PelvisOffsetInRoot);
            // The absorption still to come continues in the jump layer's spring; the gait keeps the rest height.
            float absorb = VaultAbsorb(v, v.Seconds);
            hip.y -= absorb;
            state.PelvisOffsetInRoot = math.mul(math.inverse(input.RootRotation), hip - input.RootPosition) - body.HipsReference;
            ref var jump = ref state.Jump;
            jump = default;
            jump.Phase = UHPAJumpPhase.Land;
            jump.Seconds = 1f;
            jump.Offset = absorb;
            float u = math.max(0f, v.Seconds - v.Touchdown);
            jump.OffsetVelocity = -v.ImpactSpeed * (1f - v.Omega * u) * math.exp(-v.Omega * u);
            jump.Omega = v.Omega;
        }

        // Predict one outgoing frame, then decay the vault-minus-gait pose offsets with a critically damped
        // spring. This project transition is not Bollo's finite-duration quintic or a velocity-continuity proof.
        private static void VaultInertia(ref UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, ref UHPAGaitOutput output)
        {
            float dt = input.DeltaTime;
            if (v.InertiaPending != 0)
            {
                v.InertiaPending = 0;
                v.InertiaLeftFoot = v.ExitLeftFoot + v.ExitLeftFootRate * dt - output.LeftFoot.Position;
                v.InertiaRightFoot = v.ExitRightFoot + v.ExitRightFootRate * dt - output.RightFoot.Position;
                v.InertiaPelvis = v.ExitPelvis + v.ExitPelvisRate * dt - output.PelvisOffsetInRoot;
                v.InertiaPelvisRotation = RotationVector(math.mul(v.ExitPelvisRotation, math.inverse(output.PelvisRotation)));
                v.InertiaHead = RotationVector(math.mul(v.ExitHead, math.inverse(output.HeadRotation)));
                v.InertiaLeftFootRotation = RotationVector(math.mul(v.ExitLeftFootRotation, math.inverse(output.LeftFoot.Rotation)));
                v.InertiaRightFootRotation = RotationVector(math.mul(v.ExitRightFootRotation, math.inverse(output.RightFoot.Rotation)));
                v.InertiaLean = v.ExitLean + v.ExitLeanRate * dt - output.TorsoLeanRadians;
                v.InertiaCounterYaw = v.ExitCounterYaw - output.TorsoCounterYawRadians;
                v.InertiaSeconds = 0f;
            }
            float time = v.InertiaSeconds, life = s.VaultInertiaHalfLife;
            float3 leftFoot = Decay(v.InertiaLeftFoot, float3.zero, time, life);
            float3 rightFoot = Decay(v.InertiaRightFoot, float3.zero, time, life);
            float rotation = Decay(1f, 0f, time, life);
            InertiaFoot(ref output.LeftFoot, leftFoot, FromRotationVector(v.InertiaLeftFootRotation * rotation));
            InertiaFoot(ref output.RightFoot, rightFoot, FromRotationVector(v.InertiaRightFootRotation * rotation));
            output.PelvisOffsetInRoot += Decay(v.InertiaPelvis, float3.zero, time, life);
            output.PelvisRotation = math.mul(FromRotationVector(v.InertiaPelvisRotation * rotation), output.PelvisRotation);
            output.HeadRotation = math.mul(FromRotationVector(v.InertiaHead * rotation), output.HeadRotation);
            output.TorsoLeanRadians += Decay(v.InertiaLean, 0f, time, life);
            output.TorsoCounterYawRadians += v.InertiaCounterYaw * rotation;
            output.LeftHand.HasArmClearance = output.RightHand.HasArmClearance = 0;
            var frame = new VaultFrame
            {
                Hip = input.RootPosition + math.mul(input.RootRotation, body.HipsReference + output.PelvisOffsetInRoot),
                World = math.mul(input.RootRotation, output.PelvisRotation)
            };
            VaultContactLimits(body.LeftLeg, body, s, v.Obstacle, frame, ref output.LeftFoot);
            VaultContactLimits(body.RightLeg, body, s, v.Obstacle, frame, ref output.RightFoot);
            float fade = VaultCycle.S(v.BlendOut);
            output.Mantle = new UHPAMantleOutput { Blend = fade, Phase = UHPAMantlePhase.None, Time = 1f, KneeHingeWeight = 1f };
        }
    }
}
