using UHPA.Baked;
using Unity.Collections;
using Unity.Profiling;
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
        public byte TrailLeft, HandUsed, EdgeSwing, Hurdle;
        public float3 HurdleLeftOffset, HurdleRightOffset;
        public float HurdleAbduction;
        /// <summary>+1 when the legs swing over to the root's right (left palm), -1 to its left.</summary>
        public float Side;
        public float Speed, Lateral, StartDepth, StartHeight, FlightHeight, LandHeight;
        public float ToeOff, VerticalSpeed, Gravity, Apex, Touchdown, ImpactSpeed, Omega, End;
        public float CrossStart, CrossEnd, LandStart, HandPlant, HandRelease, HandReturn;
        // Fixed angular branches for each palm-weight fade; changing branch at full contact is pose-equivalent.
        public float ApproachArmBendAngle, ReturnArmBendAngle;
        public float3 TrailContact, LeadLanding, TrailLanding, Palm, StartPalm, TrailToeContact;
        public UHPAHandGaitOutput StartPlantHand, StartFreeHand;
        public quaternion TrailRotation, TrailToeRotation, LandingRotationLeft, LandingRotationRight;
        // Entry preserves the captured gait pose through decaying position and velocity offsets.
        public float3 StartHipOffset, StartHipVelocity, StartLeadPosition, StartLeadVelocity;
        public float3 LeadFold, LeadFoldVelocity, TrailFold, FoldVelocity;
        public quaternion FoldSole, LeadFoldSole;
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
    /// leg reach L and body height H. Reference fits and remaining hypotheses are identified in the profile and spec.
    /// </summary>
    public static partial class VaultCycle
    {
        public static float S(float u) => GaitMath.SmootherStep(u);

        /// <summary>Profile-defined forward probe reach ahead of the capsule (metres). The linear speed rule
        /// is a prototype hypothesis; its numeric defaults are not established GASP constants.</summary>
        public static float Lookahead(in UHPABodyData body, in UHPAGaitSettings s, float speed)
            => s.VaultLookaheadHeightFraction * body.Height + s.VaultLookaheadSeconds * math.max(0f, speed)
                + .5f * s.VaultSlowApproachSteps * math.max(0f, speed) / s.RunFrequencyMin;

        /// <summary>Running speed (m/s) from which the vault is offered: the gait's run threshold (Froude).</summary>
        public static float MinimumSpeed(in UHPABodyData body, in UHPAGaitSettings s)
            => math.sqrt(s.RunExitFroude * s.Gravity * math.max(body.MinimumLegReach, 1e-4f));

        /// <summary>Reference folded-leg vector, adapted laterally to the rig's sole and pelvis envelope.
        /// Legs swing farther to the side when short arms require an upright, lower crossing.</summary>
        public static float3 TuckOffset(in UHPABodyData body, in UHPAGaitSettings s)
        {
            float l = body.MinimumLegReach;
            quaternion pelvis = math.mul(quaternion.RotateY(math.radians(s.VaultPelvisYawDegrees)),
                quaternion.RotateZ(math.radians(s.VaultPelvisRollDegrees)));
            float3 offset = new float3(s.VaultTuckSideFraction, -s.VaultTuckDownFraction, s.VaultTuckForwardFraction) * l;
            float liftPerSide = math.mul(pelvis, new float3(1, 0, 0)).y;
            if (liftPerSide <= 1e-4f) return math.normalizesafe(offset) * math.min(math.length(offset), .95f * l);
            quaternion sole = pelvis;
            for (int side = 0; side < 2; side++)
            {
                var leg = side == 0 ? body.LeftLeg : body.RightLeg;
                float3 hip = math.mul(pelvis, leg.UpperReference - body.HipsReference);
                for (int point = 0; point < 4; point++)
                {
                    float bottom = (hip + math.mul(pelvis, offset) + math.mul(sole,
                        FootClearance.SoleOffset(leg, s.FootLengthHeightFraction * body.Height, point))).y;
                    offset.x += math.max(0f, -s.VaultPelvisRadiusFraction * body.Height - bottom) / liftPerSide;
                }
            }
            float maximum = .95f * l;
            offset.x = math.min(offset.x, math.sqrt(math.max(0f, maximum * maximum - offset.y * offset.y - offset.z * offset.z)));
            return math.normalizesafe(offset) * math.min(math.length(offset), maximum);
        }

        public static float2 TuckDepthBounds(in UHPABodyData body, in UHPAGaitSettings s, bool hurdle = false, float obstacleHeight = 0f)
        {
            quaternion pelvis = math.mul(quaternion.RotateY(math.radians(hurdle ? 0f : s.VaultPelvisYawDegrees)),
                quaternion.RotateZ(math.radians(hurdle ? 0f : s.VaultPelvisRollDegrees)));
            quaternion sole = pelvis;
            float2 bounds = new float2(float.PositiveInfinity, float.NegativeInfinity);
            for (int sample = 0; sample < (hurdle ? 4 : 2); sample++)
            {
                int side = hurdle ? sample / 2 : sample;
                bool lead = (sample & 1) == 0;
                var leg = side == 0 ? body.LeftLeg : body.RightLeg;
                quaternion legRotation = hurdle && !lead ? math.mul(pelvis, HurdleAbductionRotation(leg, body, s)) : pelvis;
                sole = legRotation;
                float3 ankle = math.mul(pelvis, leg.UpperReference - body.HipsReference + FlightOffset(leg, body, s, hurdle, lead, obstacleHeight));
                for (int point = 0; point < 4; point++)
                {
                    float z = (ankle + math.mul(sole, FootClearance.SoleOffset(leg, s.FootLengthHeightFraction * body.Height, point))).z;
                    bounds.x = math.min(bounds.x, z); bounds.y = math.max(bounds.y, z);
                }
            }
            return bounds;
        }

        /// <summary>Required hips height above the top (metres), derived from the posed pelvis, leg capsules
        /// and sole points, plus the profile clearance margin.</summary>
        public static float HipClearance(in UHPABodyData body, in UHPAGaitSettings s, bool hurdle = false, float obstacleHeight = 0f)
        {
            float l = body.MinimumLegReach;
            quaternion pelvis = math.mul(quaternion.RotateY(math.radians(hurdle ? 0f : s.VaultPelvisYawDegrees)),
                quaternion.RotateZ(math.radians(hurdle ? 0f : s.VaultPelvisRollDegrees)));
            float clearance = s.VaultPelvisRadiusFraction * body.Height;
            for (int sample = 0; sample < (hurdle ? 4 : 2); sample++)
            {
                int side = hurdle ? sample / 2 : sample;
                bool lead = (sample & 1) == 0;
                var leg = side == 0 ? body.LeftLeg : body.RightLeg;
                quaternion legRotation = hurdle && !lead ? math.mul(pelvis, HurdleAbductionRotation(leg, body, s)) : pelvis;
                quaternion sole = legRotation;
                float3 hip = math.mul(pelvis, leg.UpperReference - body.HipsReference);
                float3 ankle = hip + math.mul(pelvis, FlightOffset(leg, body, s, hurdle, lead, obstacleHeight));
                float3 knee = MantleCycle.KneePoint(leg, hip, ankle, MantleCycle.KneeBend(leg, ankle - hip, legRotation));
                clearance = math.max(clearance, s.VaultThighRadiusFraction * body.Height - math.min(hip.y, knee.y));
                clearance = math.max(clearance, s.VaultShinRadiusFraction * body.Height - math.min(knee.y, ankle.y));
                for (int point = 0; point < 4; point++)
                    clearance = math.max(clearance, -(ankle + math.mul(sole, FootClearance.SoleOffset(leg, s.FootLengthHeightFraction * body.Height, point))).y);
            }
            return clearance + s.VaultClearanceFraction * l;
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

        public static float CentredLaunchHeight(in UHPAVaultObstacle o, in UHPABodyData body, in UHPAGaitSettings s,
            float capturedHeight, float launchDepth, float speed)
        {
            float centreTime = (.5f * o.Depth - launchDepth) / speed;
            float halfTime = (.5f * o.Depth + s.VaultPelvisRadiusFraction * body.Height) / speed;
            float apex = o.EdgePoint.y + HipClearance(body, s, IsHurdle(o, body, s), o.Height) + .5f * s.Gravity * halfTime * halfTime;
            return math.clamp(apex - .5f * s.Gravity * centreTime * centreTime, o.FloorHeight, capturedHeight);
        }

        public static float VaultLandingHeight(in UHPAVaultObstacle o, in UHPABodyData body, in UHPAGaitSettings s, float landingReach)
            => math.min(LandingHeight(body, s, o.BackFloorHeight, landingReach), o.EdgePoint.y + HipClearance(body, s, IsHurdle(o, body, s), o.Height));

        /// <summary>Largest vertical takeoff speed (m/s): the rise of a jump of VaultJumpFraction L.</summary>
        public static float MaximumVerticalSpeed(in UHPABodyData body, in UHPAGaitSettings s, bool hurdle = false)
            => math.sqrt(2f * s.Gravity * (hurdle ? math.min(s.VaultJumpFraction, s.HurdleJumpFraction) : s.VaultJumpFraction) * body.MinimumLegReach);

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

        /// <summary>Quintic supported preparation: captured height/zero core speed and acceleration
        /// to the ballistic launch height/speed/gravity. Entry velocity is carried by the captured offset.</summary>
        public static float LoadingHeight(float start, float launch, float speed, float gravity, float duration, float time)
        {
            float u = math.saturate(time / math.max(duration, 1e-4f));
            float d = launch - start, m = speed * duration, n = -gravity * duration * duration;
            return start + u * u * u * ((10f * d - 4f * m + .5f * n)
                + u * ((-15f * d + 7f * m - n) + u * (6f * d - 3f * m + .5f * n)));
        }

        public static float LoadingPeakAcceleration(float start, float launch, float speed, float gravity, float duration)
        {
            float d = launch - start, m = speed * duration, n = -gravity * duration * duration;
            float a = 6f * (10f * d - 4f * m + .5f * n);
            float b = 12f * (-15f * d + 7f * m - n);
            float c = 20f * (6f * d - 3f * m + .5f * n);
            float peak = math.abs(a + b + c);
            float discriminant = b * b - 3f * c * a;
            if (discriminant >= 0f && math.abs(c) > 1e-6f)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    float u = (-b + sign * math.sqrt(discriminant)) / (3f * c);
                    if (u > 0f && u < 1f) peak = math.max(peak, math.abs(u * (a + u * (b + u * c))));
                }
            else if (math.abs(b) > 1e-6f)
            {
                float u = -a / (2f * b);
                if (u > 0f && u < 1f) peak = math.max(peak, math.abs(u * (a + u * b)));
            }
            return peak / math.max(duration * duration, 1e-8f);
        }

        private static float SegmentClearingSpeed(in UHPAVaultObstacle o, float3 a, float3 b, float radius,
            float margin, float launchDepth, float launchHeight, float speed, float gravity, bool evolvingHurdle = false)
        {
            float front = -math.max(a.z, b.z) - radius;
            float back = o.Depth - math.min(a.z, b.z) + radius;
            float height = o.EdgePoint.y - math.min(a.y, b.y) + radius + margin;
            // A hurdle's lead foot is still swinging at launch. Its hypothetical final-fold
            // front edge can already be past the wall; only future edges seed the ballistic lower bound.
            // The complete interpolated pose still has to pass the exact sampled clearance check.
            if (evolvingHurdle && launchDepth >= front)
            {
                float distance = back - launchDepth;
                return distance <= 0f ? 0f : math.max(0f,
                    (height - launchHeight + gravity * distance * distance / (2f * speed * speed)) * speed / distance);
            }
            return ClearingSpeed(launchDepth - front, launchHeight, height, back - front, speed, gravity);
        }

        /// <summary>Each posed capsule/sole has its own crossing interval and required height.
        /// A symmetric padded box needlessly raises the hips over thin, low walls.</summary>
        public static float PosedClearingSpeed(in UHPAVaultObstacle o, in UHPABodyData body, in UHPAGaitSettings s,
            float launchDepth, float launchHeight, float speed)
        {
            bool hurdle = IsHurdle(o, body, s);
            float margin = s.VaultClearanceFraction * body.MinimumLegReach;
            quaternion pelvis = math.mul(quaternion.RotateY(math.radians(hurdle ? 0f : s.VaultPelvisYawDegrees)),
                quaternion.RotateZ(math.radians(hurdle ? 0f : s.VaultPelvisRollDegrees)));
            quaternion sole = pelvis;
            float required = SegmentClearingSpeed(o, float3.zero, float3.zero, s.VaultPelvisRadiusFraction * body.Height,
                margin, launchDepth, launchHeight, speed, s.Gravity);
            for (int sample = 0; sample < (hurdle ? 4 : 2); sample++)
            {
                int side = hurdle ? sample / 2 : sample;
                bool lead = (sample & 1) == 0;
                var leg = side == 0 ? body.LeftLeg : body.RightLeg;
                quaternion legRotation = hurdle && !lead ? math.mul(pelvis, HurdleAbductionRotation(leg, body, s)) : pelvis;
                sole = legRotation;
                float3 hip = math.mul(pelvis, leg.UpperReference - body.HipsReference);
                float3 ankle = hip + math.mul(pelvis, FlightOffset(leg, body, s, hurdle, lead, o.Height));
                float3 knee = MantleCycle.KneePoint(leg, hip, ankle, MantleCycle.KneeBend(leg, ankle - hip, legRotation));
                required = math.max(required, SegmentClearingSpeed(o, hip, knee, s.VaultThighRadiusFraction * body.Height, margin, launchDepth, launchHeight, speed, s.Gravity, hurdle));
                required = math.max(required, SegmentClearingSpeed(o, knee, ankle, s.VaultShinRadiusFraction * body.Height, margin, launchDepth, launchHeight, speed, s.Gravity, hurdle));
                for (int axis = 0; axis < 2; axis++)
                {
                    float3 a = ankle + math.mul(sole, FootClearance.SoleOffset(leg, s.FootLengthHeightFraction * body.Height, axis * 2));
                    float3 b = ankle + math.mul(sole, FootClearance.SoleOffset(leg, s.FootLengthHeightFraction * body.Height, axis * 2 + 1));
                    required = math.max(required, SegmentClearingSpeed(o, a, b, 0f, margin, launchDepth, launchHeight, speed, s.Gravity, hurdle));
                }
            }
            return required;
        }

        /// <summary>Least lift that keeps the descending landing after the requested horizontal
        /// clearance time. Preserve an already sufficient arc, including a naturally longer fall.</summary>
        public static float LandingClearingSpeed(float launch, float landing, float verticalSpeed, float gravity, float minimumTime)
        {
            if (minimumTime <= 0f) return verticalSpeed;
            float flight = (verticalSpeed + math.sqrt(math.max(0f,
                verticalSpeed * verticalSpeed + 2f * gravity * (launch - landing)))) / gravity;
            return flight >= minimumTime ? verticalSpeed
                : math.max(verticalSpeed, (landing - launch) / minimumTime + .5f * gravity * minimumTime);
        }

        /// <summary>One takeoff candidate: from the touchdown at hips depth p0 (height y0), the best stance time
        /// within the stance range and the arc it needs. Vertical speed is the least required by the posed
        /// clearance envelope and landing height, within the body's rise budget. Flight uses configured
        /// gravity throughout; palm contact does not change it. False when no stance time works.</summary>
        public static bool TryTakeoff(in UHPAVaultObstacle o, in UHPABodyData body, in UHPAGaitSettings s, float p0,
            float y0, float speed, float stance, out float toeOff, out float verticalSpeed, out float gravity, float landingReach = 0f, float launchHeight = float.NaN)
        {
            toeOff = verticalSpeed = 0f;
            gravity = s.Gravity;
            float g = s.Gravity, l = body.MinimumLegReach;
            float minimum = 0f;
            float cap = MaximumVerticalSpeed(body, s, IsHurdle(o, body, s));
            float landY = VaultLandingHeight(o, body, s, landingReach);

            float footLength = s.FootLengthHeightFraction * body.Height;
            // Capture and launch must precede the face; the full path check verifies folding clearance.
            if (p0 >= 0f) return false;
            float best = float.PositiveInfinity;
            int count = s.VaultStanceMinimumFactor == s.VaultStanceMaximumFactor ? 0 : 4;
            for (int i = 0; i <= count; i++)
            {
                float ts = stance * math.lerp(s.VaultStanceMinimumFactor, s.VaultStanceMaximumFactor, i / 4f);
                float p = p0 + speed * ts;
                if (p >= 0f) continue;
                float launch = math.isfinite(launchHeight) ? launchHeight : y0;
                if (launch < o.FloorHeight) continue;
                minimum = math.sqrt(2f * g * math.max(0f, landY - launch));
                float vy = math.max(PosedClearingSpeed(o, body, s, p, launch, speed), minimum);
                float minimumFlight = (o.Depth + s.VaultClearanceFraction * l + .5f * footLength
                    - math.max(s.VaultLandingReachFraction * l, landingReach) - p) / speed;
                vy = LandingClearingSpeed(launch, landY, vy, g, minimumFlight);
                float ge = g;
                if (vy > cap) continue;
                // Bound the supported quintic's analytic peak acceleration. The 23 g default is
                // the project's supplied jump-comparison budget, not a human physiology constant.
                if (LoadingPeakAcceleration(y0, launch, vy, g, ts) > s.VaultLoadAccelerationG * g) continue;
                // The lead foot lands beyond the back face (heel clear by the margin).
                float flight = (vy + math.sqrt(math.max(0f, vy * vy + 2f * ge * (launch - landY)))) / ge;
                float landing = p + speed * flight + math.max(s.VaultLandingReachFraction * l, landingReach);
                if (landing - .5f * footLength + 1e-5f * l < o.Depth + s.VaultClearanceFraction * l) continue;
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
            // A separating axis proves every sphere on the segment clear. Most trajectory samples
            // are wholly before/after/above the wall; avoid solving their nearest box feature again.
            if (Separated(start, finish, size, r, r)) return 0f;
            if (math.all(start == finish)) return math.max(0f, r - BoxDistance(start, size));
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

        /// <summary>Penetration of a tapered capsule: the union of spheres whose centres and radii
        /// interpolate along the segment. Signed box distance minus the linear radius is convex, so
        /// bounded ternary search finds its minimum; endpoints are checked exactly. The 48 iterations
        /// match the independent showcase capsule oracle, without changing its collision tolerance.</summary>
        public static float Penetration(in UHPAVaultObstacle o, float3 a, float3 b, float radiusA, float radiusB)
        {
            if (radiusA == radiusB) return Penetration(o, a, b, radiusA);
            float2 start = new float2(math.dot(a - o.EdgePoint, o.Into), a.y - o.FloorHeight);
            float2 finish = new float2(math.dot(b - o.EdgePoint, o.Into), b.y - o.FloorHeight);
            float2 size = new float2(o.Depth, o.EdgePoint.y - o.FloorHeight);
            if (Separated(start, finish, size, radiusA, radiusB)) return 0f;
            float minimum = math.min(BoxDistance(start, size) - radiusA, BoxDistance(finish, size) - radiusB);
            float low = 0f, high = 1f;
            for (int k = 0; k < 48; k++)
            {
                float t0 = (2f * low + high) / 3f, t1 = (low + 2f * high) / 3f;
                float d0 = BoxDistance(math.lerp(start, finish, t0), size) - math.lerp(radiusA, radiusB, t0);
                float d1 = BoxDistance(math.lerp(start, finish, t1), size) - math.lerp(radiusA, radiusB, t1);
                if (d0 < d1) high = t1; else low = t0;
            }
            float t = (low + high) * .5f;
            minimum = math.min(minimum, BoxDistance(math.lerp(start, finish, t), size) - math.lerp(radiusA, radiusB, t));
            return math.max(0f, -minimum);
        }

        /// <summary>Vault elbow plane in root coordinates. Interpolate its angle around the blended
        /// shoulder-to-wrist axis, rather than interpolating hint magnitudes through a zero vector.
        /// Both the planner and the motion source use this same plane; side is the anatomical arm side.</summary>
        public static float3 ArmBend(float3 baselineHint, float3 contactHint, float3 wristAxis, float weight,
            float side, float referenceAngle)
        {
            float angle = ArmBendAngle(baselineHint, contactHint, wristAxis, side, out var axis, out var from);
            // atan2 has a branch cut at opposing planes. Keep this fade on the branch captured at its
            // midpoint, including when changing input geometry carries its signed angle across +/-pi.
            angle += 2f * math.PI * math.round((referenceAngle - angle) / (2f * math.PI));
            return math.mul(quaternion.AxisAngle(axis, angle * math.saturate(weight)), from);
        }

        public static float ArmBendReference(float3 baselineHint, float3 contactHint, float3 wristAxis, float side)
            => ArmBendAngle(baselineHint, contactHint, wristAxis, side, out _, out _);

        private static float ArmBendAngle(float3 baselineHint, float3 contactHint, float3 wristAxis, float side,
            out float3 axis, out float3 from)
        {
            axis = math.normalizesafe(wristAxis, new float3(0f, 0f, 1f));
            from = baselineHint - axis * math.dot(baselineHint, axis);
            float3 to = contactHint - axis * math.dot(contactHint, axis);
            // Same projection-conditioning guard as BurstTwoSegmentSolver.ResolveBend.
            bool fromValid = math.lengthsq(from) >= math.max(1e-10f, 1e-6f * math.lengthsq(baselineHint));
            bool toValid = math.lengthsq(to) >= math.max(1e-10f, 1e-6f * math.lengthsq(contactHint));
            float3 outward = new float3(side < 0f ? -1f : 1f, 0f, 0f);
            outward -= axis * math.dot(outward, axis);
            if (math.lengthsq(outward) < 1e-6f)
                outward = new float3(0f, 0f, -1f) + axis * axis.z;
            outward = math.normalize(outward);
            from = fromValid ? math.normalize(from) : toValid ? math.normalize(to) : outward;
            to = toValid ? math.normalize(to) : from;
            float sine = math.dot(axis, math.cross(from, to));
            float cosine = math.clamp(math.dot(from, to), -1f, 1f);
            float angle = math.atan2(sine, cosine);
            // Exactly opposing planes have two equal arcs. Resolve that numerical ambiguity toward
            // the projected anatomical outside, consistently in the root frame on both call sites.
            if (cosine < 0f && math.abs(sine) < 1e-6f)
                angle = math.dot(math.cross(axis, from), outward) < 0f ? -math.PI : math.PI;
            return angle;
        }

        private static bool Separated(float2 start, float2 finish, float2 size, float radiusA, float radiusB)
            => math.max(start.x + radiusA, finish.x + radiusB) < 0f
                || math.min(start.x - radiusA, finish.x - radiusB) > size.x
                || math.max(start.y + radiusA, finish.y + radiusB) < 0f
                || math.min(start.y - radiusA, finish.y - radiusB) > size.y;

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
        private static readonly ProfilerMarker VaultPlanMarker = new ProfilerMarker("UHPA.Vault.Plan");
        private static readonly ProfilerMarker VaultCaptureMarker = new ProfilerMarker("UHPA.Vault.Capture");
        private static readonly ProfilerMarker VaultReachMarker = new ProfilerMarker("UHPA.Vault.Reach");
        private static readonly ProfilerMarker VaultFlightMarker = new ProfilerMarker("UHPA.Vault.Flight");
        private static readonly ProfilerMarker VaultReturnMarker = new ProfilerMarker("UHPA.Vault.Return");
        private struct VaultPlanCandidate
        {
            public float Factor, Launch, Speed;
            public int Candidate, Lowering;
        }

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
            in UHPAGaitInput input, ref UHPAGaitOutput output, bool nativeTraversal)
        {
            ref var v = ref state.Vault;
            if (!VaultActive(v.Phase))
            {
                if (v.BlendOut > 0f) VaultInertia(ref v, body, s, input, ref output);
                VaultArm(ref state, body, s, input, output, nativeTraversal);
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
        internal struct VaultPlanContext
        {
            public float Height, Depth, Speed, Stance, LandingLead;
            public float3 LeadVelocity, HipVelocity;
            public byte TrailLeft, Hand;
        }
        internal struct VaultPlanChoice
        {
            public int Candidate, Lowering;
            public byte Found, Envelope;
            public float VerticalSpeed;
        }

        private static float VaultStanceFactor(int candidate, in UHPAGaitSettings s)
            => candidate <= 4
                ? math.lerp(s.VaultStanceMinimumFactor, math.min(s.VaultStanceMaximumFactor, 1f), candidate / 4f)
                : math.lerp(1f, s.VaultStanceMaximumFactor, (candidate - 4) / 2f);

        private static void VaultArm(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, in UHPAGaitOutput output, bool nativeTraversal)
        {
            if (!VaultPrepare(ref state, body, s, input, output, out var context)) return;
            if (!nativeTraversal)
            {
                VaultArmSearch(ref state, body, s, input, output, context, out _);
                return;
            }
            var beforeVault = state.Vault;
            var beforeJump = state.Jump;
            bool executed = false;
            var choice = default(VaultPlanChoice);
            UHPATraversalPlanner.TryVault(ref executed, ref state, body, s, input, output, context, out choice);
            if (!executed)
            {
                VaultArmSearch(ref state, body, s, input, output, context, out _);
                return;
            }
            state.Vault = beforeVault; state.Jump = beforeJump;
            if (choice.Found == 0)
            {
                if (context.Depth > -s.VaultClearanceFraction * math.max(body.MinimumLegReach, 1e-4f))
                {
                    state.Vault.Phase = UHPAVaultPhase.Missed;
                    state.Vault.Missed++;
                }
                return;
            }
            // Native math ranks/validates candidates, but finite-difference velocities amplify even
            // one ULP at world coordinates. Recapture the winner with host math before posing it.
            var candidateSettings = s;
            float factor = VaultStanceFactor(choice.Candidate, s);
            candidateSettings.VaultStanceMinimumFactor = candidateSettings.VaultStanceMaximumFactor = factor;
            var o = state.Vault.Obstacle;
            float minimumLaunch = VaultCycle.CentredLaunchHeight(o, body, candidateSettings, context.Height,
                context.Depth + context.Speed * context.Stance * factor, context.Speed);
            float launch = math.lerp(context.Height, minimumLaunch, choice.Lowering / 16f);
            bool captured = VaultCapture(ref state, body, candidateSettings, input, output, o, context.TrailLeft != 0, context.Hand != 0,
                context.Depth, context.Speed, context.Stance, context.LeadVelocity, context.HipVelocity, launch, choice.VerticalSpeed);
            state.Vault.EdgeSwing = choice.Envelope;
            if (captured && (state.Vault.Hurdle != 0 || state.Vault.HandUsed != 0))
            {
                bool certified = false, bodyClear = false;
                UHPATraversalPlanner.TryVaultBody(ref certified, ref bodyClear, state, body, s, input);
                if (!certified) bodyClear = VaultBodyClears(state, body, s, input);
                if (bodyClear && VaultPlanHandReturn(ref state.Vault, body, s, input)) return;
            }
            // Keep host capture at numerical thresholds, but do not interpret every fallback trajectory
            // on Mono while the other showcase stations are walking.
            state.Vault = beforeVault; state.Jump = beforeJump;
            VaultArmSearch(ref state, body, s, input, output, context, out _, true);
        }

        internal static bool VaultBodyClears(in UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input)
            => VaultTakeoffReachable(state.Vault, body, s, input) && VaultFlightClears(state.Vault, body, s, input);

        private static bool VaultPrepare(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, in UHPAGaitOutput output, out VaultPlanContext context)
        {
            context = default;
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
                return false;
            }
            var o = command.Obstacle;
            float depth = math.dot(hip - o.EdgePoint, o.Into);
            // Past the face (a finished vault the host has not disarmed yet, or a body already beside it).
            if (depth >= 0f) { if (v.Phase == UHPAVaultPhase.Armed) v.Phase = UHPAVaultPhase.None; return false; }
            if (v.Phase == UHPAVaultPhase.Missed) return false;
            v.Phase = UHPAVaultPhase.Armed;
            v.Obstacle = o;
            if (!leftPlanted && !rightPlanted) return false;
            if ((state.Jump.Phase == UHPAJumpPhase.Air || state.Jump.Phase == UHPAJumpPhase.Crouch) || state.Crawl.Blend > 0f || MantleEngaged(state)) return false;
            float l = math.max(body.MinimumLegReach, 1e-4f);
            float speed = math.dot(input.ActualVelocity, o.Into);
            if (speed < VaultCycle.MinimumSpeed(body, s)) return false;
            bool trailLeft = leftPlanted && (!rightPlanted || leftDown);
            // The selected speed vault uses the takeoff foot's same-side hand. A held hand cannot plant.
            bool hand = (trailLeft ? input.LeftHandHeld : input.RightHandHeld) == 0;
            float rate = speed / math.max(state.Stride, 1e-3f);
            float selectedPhase = trailLeft ? state.LeftFoot.Phase : state.RightFoot.Phase;
            if (selectedPhase >= state.DutyFactor) return false;
            float stance = (state.DutyFactor - selectedPhase) / rate;
            float landingLead = math.max(s.VaultLandingReachFraction * l, .5f * state.DutyFactor * state.Stride);
            context = new VaultPlanContext
            {
                Height = hip.y, Depth = depth, Speed = speed, Stance = stance, LandingLead = landingLead,
                LeadVelocity = trailLeft ? rightVelocity : leftVelocity, HipVelocity = hipVelocity,
                TrailLeft = (byte)(trailLeft ? 1 : 0), Hand = (byte)(hand ? 1 : 0)
            };
            return true;
        }

        internal static void VaultArmSearch(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, in UHPAGaitOutput output, in VaultPlanContext context, out VaultPlanChoice choice, bool nativeValidation = false)
        {
            choice = default;
            ref var v = ref state.Vault;
            var o = v.Obstacle;
            float depth = context.Depth, speed = context.Speed, stance = context.Stance;
            float landingLead = context.LandingLead, l = math.max(body.MinimumLegReach, 1e-4f);
            using var planning = VaultPlanMarker.Auto();
            var beforeVault = state.Vault;
            var beforeJump = state.Jump;
            // Rank cheap ballistic candidates first. The exhaustive search kept the first feasible
            // minimum speed; stable ordering retains that exact winner, without posing every slower plan.
            var candidates = new FixedList4096Bytes<VaultPlanCandidate>();
            bool extend = s.VaultStanceMaximumFactor > 1f;
            for (int candidate = 0; candidate <= (extend ? 6 : 4); candidate++)
            {
                var candidateSettings = s;
                float factor = VaultStanceFactor(candidate, s);
                candidateSettings.VaultStanceMinimumFactor = candidateSettings.VaultStanceMaximumFactor = factor;
                float minimumLaunch = VaultCycle.CentredLaunchHeight(o, body, candidateSettings, context.Height, depth + speed * stance * factor, speed);
                float previousLaunch = float.NaN;
                for (int lowering = 0; lowering <= 16; lowering++)
                {
                    float launch = math.lerp(context.Height, minimumLaunch, lowering / 16f);
                    // Clamped launch ranges can repeat the identical failed trajectory seventeen times.
                    if (launch == previousLaunch) continue;
                    previousLaunch = launch;
                    if (!VaultCycle.TryTakeoff(o, body, candidateSettings, depth, context.Height, speed, stance, out _, out float vy, out _, landingLead, launch)) continue;
                    var item = new VaultPlanCandidate { Factor = factor, Launch = launch, Speed = vy, Candidate = candidate, Lowering = lowering };
                    int index = candidates.Length;
                    candidates.Add(item);
                    while (index > 0 && candidates[index - 1].Speed > vy)
                    {
                        candidates[index] = candidates[index - 1];
                        index--;
                    }
                    candidates[index] = item;
                }
            }
            // Retain every original minimum-energy candidate first. Only previously failed plans
            // explore additional rise: partially folded feet can need more lift than the folded envelope.
            float maximumSpeed = VaultCycle.MaximumVerticalSpeed(body, s, VaultCycle.IsHurdle(o, body, s));
            for (int boost = 0; boost <= 4; boost++)
            for (int candidate = 0; candidate < candidates.Length; candidate++)
            {
                var item = candidates[candidate];
                var candidateSettings = s;
                candidateSettings.VaultStanceMinimumFactor = candidateSettings.VaultStanceMaximumFactor = item.Factor;
                float chosenSpeed = math.lerp(item.Speed, maximumSpeed, boost / 4f);
                // A power-capped trajectory may be identical at successive boosts. Each starts from
                // the same captured stance, so repeating a failed one cannot discover a new winner.
                if (boost > 0 && math.asuint(chosenSpeed)
                    == math.asuint(math.lerp(item.Speed, maximumSpeed, (boost - 1) / 4f))) continue;
                state.Vault = beforeVault; state.Jump = beforeJump;
                if (!VaultCapture(ref state, body, candidateSettings, input, output, o, context.TrailLeft != 0, context.Hand != 0, depth, speed, stance,
                    context.LeadVelocity, context.HipVelocity, item.Launch, chosenSpeed)) continue;
                if (VaultCycle.LoadingPeakAcceleration(context.Height, item.Launch, v.VerticalSpeed, s.Gravity, v.ToeOff)
                    > s.VaultLoadAccelerationG * s.Gravity) continue;
                bool reachable = (v.Hurdle != 0 || v.HandUsed != 0) && VaultTakeoffReachable(v, body, s, input);
                if (!reachable) continue;
                if (!VaultFlightClears(state.Vault, body, s, input, nativeValidation: nativeValidation))
                {
                    // Nonzero envelopes differ only before both legs finish folding. Certify their
                    // shared suffix once, including its fixed-grid continuity checks, then reuse it.
                    int common = VaultCommonFlightSample(state.Vault);
                    state.Vault.EdgeSwing = 1;
                    if (!VaultFlightClears(state.Vault, body, s, input, common, nativeValidation: nativeValidation)) continue;
                    bool edgeClear = false;
                    for (byte envelope = 1; envelope <= 5; envelope++)
                    {
                        state.Vault.EdgeSwing = envelope;
                        // Include the first shared sample: continuity across the prefix boundary
                        // still depends on this envelope's last varying pose.
                        if (!VaultFlightClears(state.Vault, body, s, input, 0, common, nativeValidation)) continue;
                        edgeClear = true;
                        break;
                    }
                    if (!edgeClear) continue;
                }
                if (VaultPlanHandReturn(ref state.Vault, body, s, input))
                {
                    choice = new VaultPlanChoice { Found = 1, Candidate = item.Candidate, Lowering = item.Lowering, Envelope = state.Vault.EdgeSwing, VerticalSpeed = state.Vault.VerticalSpeed };
                    return;
                }
            }
            state.Vault = beforeVault; state.Jump = beforeJump;
            if (depth > -s.VaultClearanceFraction * l)
            {
                v.Phase = UHPAVaultPhase.Missed;
                v.Missed++;
            }
        }

        // Capture the plan from the current planted stance.
        private static bool VaultCapture(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, in UHPAGaitOutput output, in UHPAVaultObstacle o, bool trailLeft, bool hand,
            float depth, float speed, float stance, float3 leadVelocity, float3 hipVelocity, float launchHeight, float verticalSpeed = 0f)
        {
            using var profile = VaultCaptureMarker.Auto();
            ref var v = ref state.Vault;
            float l = math.max(body.MinimumLegReach, 1e-4f), g = s.Gravity;
            float landingLead = math.max(s.VaultLandingReachFraction * l, .5f * state.DutyFactor * state.Stride);
            float3 hip = input.RootPosition + math.mul(input.RootRotation, body.HipsReference + output.PelvisOffsetInRoot);
            if (!VaultCycle.TryTakeoff(o, body, s, depth, hip.y, speed, stance, out float toeOff, out float vy, out float ge, landingLead, launchHeight)) return false;
            vy = math.max(vy, verticalSpeed);
            if (vy > VaultCycle.MaximumVerticalSpeed(body, s, VaultCycle.IsHurdle(o, body, s))
                || VaultCycle.LoadingPeakAcceleration(hip.y, launchHeight, vy, s.Gravity, toeOff) > s.VaultLoadAccelerationG * s.Gravity) return false;
            v.Obstacle = o;
            v.Hurdle = (byte)(VaultCycle.IsHurdle(o, body, s) ? 1 : 0);
            v.Seconds = 0f;
            v.EdgeSwing = 0;
            v.TrailLeft = (byte)(trailLeft ? 1 : 0);
            if (v.Hurdle != 0)
            {
                v.HurdleAbduction = VaultCycle.HurdleAbduction(trailLeft ? body.LeftLeg : body.RightLeg, body, s);
                v.HurdleLeftOffset = VaultCycle.HurdleAnkleOffset(body.LeftLeg, body, s, !trailLeft, o.Height);
                v.HurdleRightOffset = VaultCycle.HurdleAnkleOffset(body.RightLeg, body, s, trailLeft, o.Height);
            }
            // The legs swing opposite the takeoff foot and planted palm (root frame).
            float3 rootRight = math.mul(input.RootRotation, new float3(1, 0, 0));
            v.Side = trailLeft ? 1f : -1f;
            v.Speed = speed;
            v.Lateral = math.dot(hip - o.EdgePoint, o.Right);
            v.StartDepth = depth;
            v.StartHeight = hip.y;
            v.FlightHeight = launchHeight;
            v.LandHeight = VaultCycle.VaultLandingHeight(o, body, s, landingLead);
            v.StartPelvisRotation = output.PelvisRotation;
            v.StartLean = output.TorsoLeanRadians;
            v.StartCounterYaw = output.TorsoCounterYawRadians;
            v.ToeOff = toeOff;
            // The supported quintic meets this ballistic launch velocity and acceleration continuously.
            v.VerticalSpeed = vy;
            v.Gravity = ge;
            v.Apex = toeOff + vy / ge;
            float fall = math.sqrt(math.max(0f, vy * vy + 2f * ge * (v.FlightHeight - v.LandHeight)));
            v.Touchdown = toeOff + (vy + fall) / ge;
            // Landing absorption as the jump's (spec jump.md): depth from the impact speed, critically damped.
            v.ImpactSpeed = fall;
            float absorb = l * math.lerp(s.JumpAbsorbMinFraction, s.JumpAbsorbMaxFraction, math.saturate(fall / math.sqrt(2f * g * l)));
            v.Omega = fall > 1e-3f ? fall / (math.E * absorb) : 4f / math.max(stance, 1e-3f);
            // The lead foot carries the body for a running stance, at least until the absorption peaks; then the
            // trail foot lands as the next stride.
            v.End = v.Touchdown + math.max(state.DutyFactor * state.Stride / speed, 1f / v.Omega);
            float Time(float d) => (d - depth) / speed;
            // The posed sole bounds locate front/back passage; the minimum fold time can delay full tuck.
            // Candidate validation checks the interpolated limbs throughout that passage.
            float2 feetDepth = VaultCycle.TuckDepthBounds(body, s, v.Hurdle != 0, o.Height);
            v.CrossStart = math.max(Time(-feetDepth.y - s.VaultClearanceFraction * l), toeOff + s.VaultFoldTimeFactor * math.sqrt(l / g));
            v.CrossEnd = math.min(Time(o.Depth - feetDepth.x + s.VaultClearanceFraction * l), v.Touchdown - s.VaultStartHalfLife);
            // Palm: on the top under the planting shoulder, in the middle of a thin top.
            var arm = trailLeft ? body.LeftArm : body.RightArm;
            float halfPalm = UHPAMantleQuery.HalfPalm(body);
            float palmDepth = o.Depth < 2f * halfPalm ? .5f * o.Depth : o.Depth - halfPalm;
            quaternion crossingPelvis = VaultPelvis(v, s, v.CrossStart, out float crossingLean, out float crossingCounter);
            float3 crossingShoulder = MantleCycle.ShoulderInRoot(body, arm, float3.zero, crossingPelvis,
                math.mul(quaternion.RotateY(crossingCounter), quaternion.RotateX(crossingLean)));
            float shoulderLateral = math.abs(crossingShoulder.x);
            v.Palm = o.EdgePoint + o.Into * palmDepth + o.Right * (v.Lateral + math.dot(rootRight * (-v.Side * shoulderLateral), o.Right));
            v.Palm.y = o.EdgePoint.y;
            v.StartPlantHand = trailLeft ? output.LeftHand : output.RightHand;
            v.StartFreeHand = trailLeft ? output.RightHand : output.LeftHand;
            quaternion startTorso = math.mul(quaternion.RotateY(output.TorsoCounterYawRadians), quaternion.RotateX(output.TorsoLeanRadians));
            float3 startShoulder = MantleCycle.ShoulderInRoot(body, arm, body.HipsReference + output.PelvisOffsetInRoot, output.PelvisRotation, startTorso);
            float3 startWrist = input.RootPosition + math.mul(input.RootRotation, startShoulder + math.mul(math.mul(startTorso, output.PelvisRotation), v.StartPlantHand.TargetInRoot - arm.UpperReference));
            v.StartPalm = startWrist - o.TopNormal * CrawlContact.PalmDepth(arm, body, s);
            v.HandPlant = toeOff;
            v.HandRelease = v.Touchdown;
            v.StartHipOffset = float3.zero;
            v.StartHipVelocity = hipVelocity - o.Into * speed;
            v.HandUsed = 0;
            if (hand && v.Hurdle == 0)
            {
                float first = -1f, last = -1f;
                for (int sample = 0; sample <= 100; sample++)
                {
                    float at = math.lerp(toeOff + .01f, v.Touchdown, sample / 100f);
                    float3 wrist = v.Palm + o.TopNormal * CrawlContact.PalmDepth(arm, body, s);
                    float ratio = VaultShoulderDistance(v, body, s, input, arm, VaultHip(v, at) + Decay(v.StartHipOffset, v.StartHipVelocity, at, s.VaultStartHalfLife), at, wrist) / CrawlBodySolver.MaximumArmDistance(arm);
                    bool reachable = ratio <= 1f;
                    if (reachable)
                    { if (first < 0f) first = at; last = at; }
                }
                last = math.min(last, v.Touchdown - s.VaultHandReleaseSeconds);
                if (last - first >= 2f * halfPalm / speed && first >= 0f)
                { v.HandPlant = first; v.HandRelease = math.min(last, first + s.VaultHandContactSeconds); v.HandUsed = 1; }
            }
            if (v.HandUsed == 0) v.HandPlant = v.HandRelease = 0f;
            v.HandReturn = v.HandRelease;
            // Reference event ordering: the lead leg reaches its deepest fold during palm/hip
            // passage, then immediately extends for landing. No stationary tuck plateau.
            float passage = Time(.5f * o.Depth);
            float peak = v.HandUsed != 0 ? math.clamp(passage, v.HandPlant, v.HandRelease) : passage;
            float recovery = s.VaultFoldTimeFactor * math.sqrt(l / g);
            v.LandStart = math.max(v.ToeOff, math.min(peak, v.Touchdown - recovery));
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
            // Preserve the captured swing velocity; route the lead foot around the front edge
            // rather than allowing a decaying pose offset to cut through a low wall.
            v.StartLeadPosition = leadOut.Position;
            v.StartLeadVelocity = leadVelocity;
            var leadFoldFrame = VaultFrameAt(v, body, s, input, v.LandStart);
            v.LeadFold = VaultTuck(v, body, s, leadLeg, leadFoldFrame);
            v.LeadFoldVelocity = (VaultTuck(v, body, s, leadLeg, VaultFrameAt(v, body, s, input, v.LandStart + 1e-3f)) - v.LeadFold) / 1e-3f;
            v.LeadFoldSole = leadFoldFrame.World;
            var foldFrame = VaultFrameAt(v, body, s, input, v.CrossStart);
            v.TrailFold = VaultTuck(v, body, s, trailLeg, foldFrame);
            v.FoldVelocity = (VaultTuck(v, body, s, trailLeg, VaultFrameAt(v, body, s, input, v.CrossStart + 1e-3f)) - v.TrailFold) / 1e-3f;
            v.FoldSole = VaultLegFrame(trailLeg, body, foldFrame);
            var toeFrame = VaultFrameAt(v, body, s, input, v.ToeOff);
            var toeFoot = new UHPAFootGaitOutput { Position = v.TrailContact, Rotation = v.TrailRotation, Planted = 1 };
            for (int pass = 0; pass < 5; pass++)
            {
                var before = toeFoot;
                VaultContactLimits(trailLeg, body, s, o, toeFrame, ref toeFoot);
                if (math.all(math.asuint(before.Position) == math.asuint(toeFoot.Position))
                    && math.all(math.asuint(before.Rotation.value) == math.asuint(toeFoot.Rotation.value))) break;
            }
            v.TrailToeContact = toeFoot.Position;
            v.TrailToeRotation = toeFoot.Rotation;
            // Reach weight is S(2*t/HandPlant), so its midpoint is .25*HandPlant.
            v.ApproachArmBendAngle = VaultArmBendReferenceAt(v, body, s, input, .25f * v.HandPlant);
            return true;
        }

        // A partially folded leg can already clear a low wall. Check the actual interpolated
        // path instead of requiring its final toe envelope to be fully folded before the front face.
        private static int VaultCommonFlightSample(in UHPAVaultState v)
        {
            int samples = math.max(1, (int)math.ceil(v.End * 120f));
            float after = math.max(v.CrossStart, v.LandStart);
            int first = math.max(0, (int)math.floor(v.Hurdle != 0 ? after * 120f : after * samples / v.End));
            // Strictly after LeadOn: at its exact endpoint the lead still samples the varying Hermite.
            while (first <= samples && (v.Hurdle != 0 ? math.min(v.End, first / 120f) : v.End * first / samples) <= after) first++;
            return first;
        }

        internal static bool VaultFlightClears(in UHPAVaultState v, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input, int firstSample = 0, int lastSample = int.MaxValue, bool nativeValidation = false)
        {
            if (nativeValidation)
            {
                bool executed = false, clear = false;
                UHPATraversalPlanner.TryVaultFlight(ref executed, ref clear, v, body, s, input, firstSample, lastSample);
                if (executed) return clear;
            }
            using var profile = VaultFlightMarker.Auto();
            if (v.CrossStart >= v.Touchdown) return false;
            int samples = math.max(1, (int)math.ceil(v.End * 120f));
            float3 tuckOffset = VaultCycle.TuckOffset(body, s);
            float3 previousLeft = float3.zero, previousRight = float3.zero;
            float3 previousLeftKnee = float3.zero, previousRightKnee = float3.zero;
            float3 previousLeftFoot = float3.zero, previousRightFoot = float3.zero;
            // Same velocity budget as the existing 0.3 L / 60 Hz pose-pop regression.
            float previousTime = 0f;
            for (int k = firstSample; k <= math.min(samples, lastSample); k++)
            {
                float t = v.Hurdle != 0 ? math.min(v.End, k / 120f) : v.End * k / samples;
                float sampleTime = k > firstSample ? t - previousTime : v.End / samples;
                previousTime = t;
                float maximumStep = .3f * body.MinimumLegReach * 60f * sampleTime;
                float minimumBendDot = math.cos(math.radians(30f) * 60f * sampleTime);
                var pose = default(UHPAGaitOutput);
                var frame = VaultFrameAt(v, body, s, input, t, false);
                VaultFeet(v, body, s, input, frame, t, tuckOffset, out pose.LeftFoot, out pose.RightFoot);
                pose.PelvisOffsetInRoot = math.mul(math.inverse(input.RootRotation), frame.Hip - input.RootPosition) - body.HipsReference;
                pose.PelvisRotation = frame.Pelvis;
                float3 hip = input.RootPosition + math.mul(input.RootRotation, body.HipsReference + pose.PelvisOffsetInRoot);
                quaternion pelvis = math.mul(input.RootRotation, pose.PelvisRotation);
                if (VaultCycle.Penetration(v.Obstacle, hip, hip, s.VaultPelvisRadiusFraction * body.Height) > 0f) return false;
                for (int side = 0; side < 2; side++)
                {
                    var leg = side == 0 ? body.LeftLeg : body.RightLeg;
                    var foot = side == 0 ? pose.LeftFoot : pose.RightFoot;
                    float3 joint = hip + math.mul(pelvis, leg.UpperReference - body.HipsReference);
                    float3 knee = MantleCycle.KneePoint(leg, joint, foot.Position, MantleCycle.KneeBend(leg, foot.Position - joint, VaultLegFrame(leg, body, frame)));
                    float3 legAxis = math.normalizesafe(foot.Position - joint);
                    float3 bend = math.normalizesafe(knee - joint - legAxis * math.dot(knee - joint, legAxis));
                    float3 previous = side == 0 ? previousLeft : previousRight;
                    if (k > firstSample && math.dot(previous, bend) < minimumBendDot) return false;
                    if (k > firstSample && (math.distance(knee, side == 0 ? previousLeftKnee : previousRightKnee) >= maximumStep
                        || math.distance(foot.Position, side == 0 ? previousLeftFoot : previousRightFoot) >= maximumStep)) return false;
                    if (side == 0) { previousLeft = bend; previousLeftKnee = knee; previousLeftFoot = foot.Position; }
                    else { previousRight = bend; previousRightKnee = knee; previousRightFoot = foot.Position; }
                    if (VaultCycle.Penetration(v.Obstacle, joint, knee, s.VaultThighRadiusFraction * body.Height) > 0f
                        || VaultCycle.Penetration(v.Obstacle, knee, foot.Position, s.VaultShinRadiusFraction * body.Height) > 0f) return false;
                    quaternion sole = math.mul(foot.Rotation, math.inverse(leg.EndRotationInRoot));
                    for (int axis = 0; axis < 2; axis++)
                    {
                        float3 a = foot.Position + math.mul(sole, FootClearance.SoleOffset(leg, s.FootLengthHeightFraction * body.Height, axis * 2));
                        float3 b = foot.Position + math.mul(sole, FootClearance.SoleOffset(leg, s.FootLengthHeightFraction * body.Height, axis * 2 + 1));
                        if (VaultCycle.Penetration(v.Obstacle, a, b, 0f) > 0f) return false;
                        if (axis == 0)
                        {
                            float radius = .5f * math.abs(leg.EndReference.y - leg.ContactReference.y);
                            float3 up = math.mul(sole, new float3(0, radius, 0));
                            if (VaultCycle.Penetration(v.Obstacle, a + up, b + up, radius) > 0f) return false;
                        }
                    }
                }
            }
            return true;
        }

        // Keep the measured support duration separate from arm recovery. The earliest collision-free
        // return is selected from geometry, using the same 120 Hz planning resolution as body clearance.
        // This does not extend palm contact, change the existing fade duration or delay the running exit.
        private static bool VaultPlanHandReturn(ref UHPAVaultState v, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            using var profile = VaultReturnMarker.Auto();
            if (v.HandUsed == 0) return true;
            float last = v.End - s.VaultHandReleaseSeconds;
            if (last < v.HandRelease) return false;
            int candidates = math.max(1, (int)math.ceil((last - v.HandRelease) * 120f));
            for (int k = 0; k <= candidates; k++)
            {
                v.HandReturn = math.lerp(v.HandRelease, last, k / (float)candidates);
                v.ReturnArmBendAngle = VaultArmBendReferenceAt(v, body, s, input,
                    v.HandReturn + .5f * s.VaultHandReleaseSeconds);
                if (VaultArmReturnClears(v, body, s, input)) return true;
            }
            return false;
        }

        // Capture the branch from the same root-frame shoulder, blended wrist and hints used by
        // VaultArmReturnClears and UHPAGaitMotionSource.MantleHand; no extra pose or timing parameter.
        private static float VaultArmBendReferenceAt(in UHPAVaultState v, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input, float t)
        {
            bool left = v.TrailLeft != 0;
            var arm = left ? body.LeftArm : body.RightArm;
            var leg = left ? body.LeftLeg : body.RightLeg;
            float side = left ? -1f : 1f;
            float midline = (body.LeftArm.UpperReference.x + body.RightArm.UpperReference.x) * .5f;
            var hand = HandOutput(arm, leg, side, v.StartPlantHand.ShoulderRadians,
                v.StartPlantHand.ElbowRadians, left ? input.LeftHandHeld : input.RightHandHeld, default, midline);
            var frame = VaultFrameAt(v, body, s, input, t);
            quaternion torso = math.mul(quaternion.RotateY(frame.Counter),
                quaternion.RotateX(VaultTorsoLean(v, body, s, frame.Lean, t)));
            quaternion carried = math.mul(torso, frame.Pelvis);
            float3 shoulder = frame.Hip + math.mul(input.RootRotation,
                MantleCycle.ShoulderInRoot(body, arm, float3.zero, frame.Pelvis, torso));
            float3 baselineWrist = shoulder + math.mul(math.mul(input.RootRotation, carried), hand.TargetInRoot - arm.UpperReference);
            float3 wrist = math.lerp(baselineWrist,
                frame.PalmPoint + v.Obstacle.TopNormal * CrawlContact.PalmDepth(arm, body, s), frame.PalmWeight);
            return VaultCycle.ArmBendReference(math.mul(carried, hand.ElbowInRoot - arm.UpperReference),
                new float3(side * .4f, 0f, -1f), math.mul(math.inverse(input.RootRotation), wrist - shoulder), side);
        }

        private static bool VaultArmReturnClears(in UHPAVaultState v, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            bool left = v.TrailLeft != 0;
            var arm = left ? body.LeftArm : body.RightArm;
            var leg = left ? body.LeftLeg : body.RightLeg;
            float side = left ? -1f : 1f;
            float midline = (body.LeftArm.UpperReference.x + body.RightArm.UpperReference.x) * .5f;
            var hand = HandOutput(arm, leg, side, v.StartPlantHand.ShoulderRadians,
                v.StartPlantHand.ElbowRadians, left ? input.LeftHandHeld : input.RightHandHeld, default, midline);
            if (hand.Weight <= 0f) return false;
            float palmDepth = CrawlContact.PalmDepth(arm, body, s);
            float duration = v.End - v.HandRelease;
            int samples = math.max(1, (int)math.ceil(duration * 120f));
            int firstTick = (int)math.floor(v.HandRelease * 120f);
            int fixedSamples = (int)math.ceil(v.End * 120f) - firstTick;
            // Check both release-relative and fixed 120 Hz grids. The latter includes the tested
            // 30/60/120 Hz evaluation times, so a phase-offset grid cannot skip their elbow poses.
            // The existing showcase's anatomical collision envelopes, with roundoff tolerance only.
            float tolerance = 1e-5f * body.MinimumLegReach;
            for (int k = 0; k <= samples + fixedSamples + 1; k++)
            {
                float t = k <= samples ? v.HandRelease + duration * k / samples
                    : math.clamp((firstTick + k - samples - 1) / 120f, v.HandRelease, v.End);
                var frame = VaultFrameAt(v, body, s, input, t);
                quaternion torso = math.mul(quaternion.RotateY(frame.Counter),
                    quaternion.RotateX(VaultTorsoLean(v, body, s, frame.Lean, t)));
                quaternion carried = math.mul(torso, frame.Pelvis);
                quaternion world = math.mul(input.RootRotation, carried);
                float3 shoulder = frame.Hip + math.mul(input.RootRotation,
                    MantleCycle.ShoulderInRoot(body, arm, float3.zero, frame.Pelvis, torso));
                float3 baselineWrist = shoulder + math.mul(world, hand.TargetInRoot - arm.UpperReference);
                float3 wrist = math.lerp(baselineWrist,
                    frame.PalmPoint + v.Obstacle.TopNormal * palmDepth, frame.PalmWeight);
                // Match UHPAGaitMotionSource.Hand/MantleHand, including its existing elbow-out hint.
                float3 bend = math.mul(input.RootRotation, VaultCycle.ArmBend(
                    math.mul(carried, hand.ElbowInRoot - arm.UpperReference),
                    new float3(side * .4f, 0f, -1f),
                    math.mul(math.inverse(input.RootRotation), wrist - shoulder), frame.PalmWeight, side, v.ReturnArmBendAngle));
                var geometry = new UHPA.Animation.BurstLimbGeometry
                {
                    Root = shoulder, UpperLength = arm.UpperLength, LowerLength = arm.LowerLength,
                    UpperRotation = math.mul(world, arm.UpperRotationInRoot),
                    LowerRotation = math.mul(world, arm.MiddleRotationInRoot),
                    UpperAxis = arm.UpperAxisLocal, LowerAxis = arm.LowerAxisLocal,
                    FlexionLimitsRadians = arm.FlexionLimitsRadians
                };
                var target = new UHPA.Animation.BurstLimbTarget
                { Position = wrist, BendDirection = bend, Rotation = quaternion.identity };
                var solved = UHPA.Animation.BurstTwoSegmentSolver.Solve(geometry, target);
                if (!solved.Valid
                    || VaultCycle.Penetration(v.Obstacle, shoulder, solved.Joint, .025f * body.Height) > tolerance
                    // The distal forearm cannot be thicker than the tangent palm at the wrist.
                    // Calibrated hands at least .02 H deep retain the existing constant-radius capsule.
                    || VaultCycle.Penetration(v.Obstacle, solved.Joint, solved.End,
                        .02f * body.Height, math.min(.02f * body.Height, palmDepth)) > tolerance
                    || VaultCycle.Penetration(v.Obstacle, solved.End, solved.End, palmDepth) > tolerance)
                    return false;
            }
            return true;
        }

        private static float VaultTorsoLean(in UHPAVaultState v, in UHPABodyData body,
            in UHPAGaitSettings s, float baseLean, float t)
        {
            float drop = -VaultAbsorb(v, t) / math.max(body.MinimumLegReach, 1e-4f);
            return baseLean + math.radians(s.JumpCrouchLeanDegrees)
                * math.min(1.5f, drop / math.max(s.JumpCrouchFraction, 1e-3f));
        }

        private static bool VaultTakeoffReachable(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            using var profile = VaultReachMarker.Auto();
            var leg = v.TrailLeft != 0 ? body.LeftLeg : body.RightLeg;
            int samples = math.max(1, (int)math.ceil(v.ToeOff * 240f));
            for (int k = 0; k <= samples; k++)
            {
                float t = v.ToeOff * k / samples;
                var frame = VaultFrameAt(v, body, s, input, t);
                float3 joint = VaultJoint(body, leg, frame), ankle = v.TrailContact;
                quaternion rotation = v.TrailRotation;
                var foot = new UHPAFootGaitOutput { Position = ankle, Rotation = rotation, Planted = 1 };
                for (int pass = 0; pass < 5; pass++)
                {
                    var before = foot;
                    VaultContactLimits(leg, body, s, v.Obstacle, frame, ref foot);
                    if (math.all(math.asuint(before.Position) == math.asuint(foot.Position))
                        && math.all(math.asuint(before.Rotation.value) == math.asuint(foot.Rotation.value))) break;
                }
                ankle = foot.Position;
                float span = math.distance(joint, ankle);
                float minimum = math.sqrt(math.max(0f, leg.UpperLength * leg.UpperLength + leg.LowerLength * leg.LowerLength
                    + 2f * leg.UpperLength * leg.LowerLength * math.cos(leg.FlexionLimitsRadians.y)));
                if (span > leg.Reach || span < minimum) return false;
                float3 knee = MantleCycle.KneePoint(leg, joint, ankle, MantleCycle.KneeBend(leg, ankle - joint, VaultLegFrame(leg, body, frame)));
                if (MantleCycle.HipFlexion(leg, knee - joint, frame.World) > 120f) return false;
            }
            return true;
        }

        /// <summary>Core hips (world) at t seconds from the start of the selected takeoff stance: horizontal speed kept; height through
        /// the supported quintic preparation, ballistic flight and landing absorption
        /// (critically damped, as the jump).</summary>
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
                return VaultCycle.LoadingHeight(y0, v.FlightHeight, vy, v.Gravity, v.ToeOff, t);
            if (t < v.Touchdown)
            {
                float u = t - v.ToeOff;
                return v.FlightHeight + vy * u - .5f * v.Gravity * u * u;
            }
            return v.LandHeight + VaultAbsorb(v, t);
        }

        // Landing absorption offset (metres, negative) and the jump's critically damped response.
        private static float VaultAbsorb(in UHPAVaultState v, float t)
        {
            float u = math.max(0f, t - v.Touchdown);
            return -v.ImpactSpeed * u * math.exp(-v.Omega * u);
        }

        // Style rises during preparation, stays through full fold and support, then fades to landing.
        private static float VaultStyle(in UHPAVaultState v, float t)
        {
            if (t < v.CrossStart) return VaultCycle.S(t / math.max(v.CrossStart, 1e-4f));
            float release = math.max(v.CrossStart, math.max(v.CrossEnd, v.HandRelease));
            release = math.min(release, v.Touchdown);
            if (t < release) return 1f;
            return 1f - VaultCycle.S((t - release) / math.max(v.Touchdown - release, 1e-4f));
        }

        /// <summary>Bounded root-frame pelvis turn/tilt toward the legs' side, with spine lean and counter-yaw.
        /// The folded-leg seed and moderate tilt follow the reference analysis; torso counter-yaw
        /// keeps the chest facing along travel without an unsupported backward-lean pose.</summary>
        private static quaternion VaultPelvis(in UHPAVaultState v, in UHPAGaitSettings s, float t,
            out float lean, out float counter)
        {
            float w = v.Hurdle != 0 ? 0f : VaultStyle(v, t);
            float yaw = v.Side * math.radians(s.VaultPelvisYawDegrees) * w;
            float tilt = v.Side * math.radians(s.VaultPelvisRollDegrees) * w;
            lean = 0f;
            counter = -.8f * yaw;
            quaternion style = math.mul(quaternion.RotateY(yaw), quaternion.RotateZ(tilt));
            return style;
        }

        private struct VaultFrame
        {
            public float3 Hip;
            public quaternion Pelvis, World, LeftLegWorld, RightLegWorld;
            public float Lean, Counter;
            public float PalmWeight;
            public float3 PalmPoint;
            public byte PalmPlanted;
        }

        // Hips, bounded pelvis/trunk pose and palm at t (world). Unreachable free wrists are clamped
        // to anatomical arm reach; the contact planner never adds roll to reach the wall.
        private static VaultFrame VaultFrameAt(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, float t, bool includePalm = true)
        {
            float3 hip = VaultHip(v, t) + Decay(v.StartHipOffset, v.StartHipVelocity, t, s.VaultStartHalfLife);
            var frame = new VaultFrame { Hip = hip };
            if (includePalm && v.HandUsed != 0)
            {
                var arm = v.TrailLeft != 0 ? body.LeftArm : body.RightArm;
                float3 wrist = v.Palm + v.Obstacle.TopNormal * CrawlContact.PalmDepth(arm, body, s);
                float maximum = CrawlBodySolver.MaximumArmDistance(arm);
                float reach = math.saturate(t / math.max(v.HandPlant, 1e-3f));
                float release = math.max(0f, (t - v.HandRelease) / s.VaultHandReleaseSeconds);
                float returnBlend = math.saturate((t - v.HandReturn) / s.VaultHandReleaseSeconds);
                float distance = VaultShoulderDistance(v, body, s, input, arm, hip, t, wrist);
                // An unreachable contact is marked unplanted; its wrist target is reach-clamped below.
                bool feasible = distance <= maximum * (1f - 1e-5f);
                // Support ends at HandRelease. Airborne IK remains until the arm can return clear.
                frame.PalmWeight = VaultCycle.S(reach / .5f) * (1f - VaultCycle.S(returnBlend));
                frame.PalmPlanted = (byte)(reach >= 1f && release <= 0f && feasible ? 1 : 0);
                frame.PalmPoint = VaultPalmPath(v, body, s, reach, release);
            }
            frame.Pelvis = VaultPelvis(v, s, t, out frame.Lean, out frame.Counter);
            // Out of the gait's rotations at the touchdown.
            float w = VaultCycle.S(t / s.VaultRotationBlendSeconds);
            frame.Pelvis = math.mul(frame.Pelvis, math.slerp(v.StartPelvisRotation, quaternion.identity, w));
            frame.Lean += v.StartLean * (v.Hurdle != 0 ? 1f : 1f - w);
            frame.Counter += v.StartCounterYaw * (1f - w);
            frame.World = math.mul(input.RootRotation, frame.Pelvis);
            frame.LeftLegWorld = VaultCycle.HurdleLegRotation(v, body, body.LeftLeg, frame.World, t);
            frame.RightLegWorld = VaultCycle.HurdleLegRotation(v, body, body.RightLeg, frame.World, t);
            if (frame.PalmWeight > 0f && frame.PalmPlanted == 0)
            {
                var arm = v.TrailLeft != 0 ? body.LeftArm : body.RightArm;
                float depth = CrawlContact.PalmDepth(arm, body, s);
                float3 wrist = frame.PalmPoint + v.Obstacle.TopNormal * depth;
                float3 shoulder = hip + math.mul(input.RootRotation, MantleCycle.ShoulderInRoot(body, arm,
                    float3.zero, frame.Pelvis, math.mul(quaternion.RotateY(frame.Counter),
                        quaternion.RotateX(VaultTorsoLean(v, body, s, frame.Lean, t)))));
                float3 delta = wrist - shoulder;
                float maximum = CrawlBodySolver.MaximumArmDistance(arm) * (1f - 1e-5f);
                if (math.lengthsq(delta) > maximum * maximum)
                    wrist = shoulder + math.normalizesafe(delta) * maximum;
                frame.PalmPoint = wrist - v.Obstacle.TopNormal * depth;
            }
            return frame;
        }

        private static float VaultShoulderDistance(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, in UHPALimbData arm, float3 hip, float t, float3 wrist)
        {
            quaternion pelvis = VaultPelvis(v, s, t, out float lean, out float counter);
            float w = VaultCycle.S(t / s.VaultRotationBlendSeconds);
            pelvis = math.mul(pelvis, math.slerp(v.StartPelvisRotation, quaternion.identity, w));
            lean += v.StartLean * (1f - w);
            counter += v.StartCounterYaw * (1f - w);
            float3 shoulder = hip + math.mul(input.RootRotation, MantleCycle.ShoulderInRoot(body, arm, float3.zero, pelvis,
                math.mul(quaternion.RotateY(counter), quaternion.RotateX(lean))));
            return math.distance(shoulder, wrist);
        }

        // Reach from the captured running palm through an edge waypoint derived from palm size.
        // After release, lift by the palm span and travel forward with the captured running speed.
        private static float3 VaultPalmPath(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s, float reach, float release)
        {
            if (release > 0f)
                return v.Palm + v.Obstacle.TopNormal * (2f * UHPAMantleQuery.HalfPalm(body) * VaultCycle.S(math.saturate(release)))
                    + v.Obstacle.Into * (v.Speed * s.VaultHandReleaseSeconds * release);
            float halfPalm = UHPAMantleQuery.HalfPalm(body);
            float palmDepth = math.dot(v.Palm - v.Obstacle.EdgePoint, v.Obstacle.Into);
            float3 edge = v.Palm - v.Obstacle.Into * (palmDepth + halfPalm) + v.Obstacle.TopNormal * halfPalm;
            float before = math.distance(v.StartPalm, edge), after = math.distance(edge, v.Palm);
            float split = before / math.max(before + after, 1e-4f);
            return reach < split ? math.lerp(v.StartPalm, edge, VaultCycle.S(reach / math.max(split, 1e-4f)))
                : math.lerp(edge, v.Palm, VaultCycle.S((reach - split) / math.max(1f - split, 1e-4f)));
        }

        private static quaternion VaultLegFrame(in UHPALimbData leg, in UHPABodyData body, in VaultFrame frame)
        {
            quaternion rotation = leg.UpperRole == body.LeftLeg.UpperRole ? frame.LeftLegWorld : frame.RightLegWorld;
            return math.lengthsq(rotation.value) > .5f ? rotation : frame.World;
        }

        private static float3 VaultJoint(in UHPABodyData body, in UHPALimbData leg, in VaultFrame frame)
            => frame.Hip + math.mul(frame.World, leg.UpperReference - body.HipsReference);

        private static float3 HurdleOffset(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s, in UHPALimbData leg)
        {
            bool left = leg.UpperReference.x < .5f * (body.LeftLeg.UpperReference.x + body.RightLeg.UpperReference.x);
            return left ? v.HurdleLeftOffset : v.HurdleRightOffset;
        }

        // Both legs tuck opposite the palm with anatomical hip spacing. The reference seed is
        // adapted laterally to the measured rig's sole and pelvis envelope.
        private static float3 VaultTuck(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s, in UHPALimbData leg, in VaultFrame frame)
        {
            float3 tuck = v.Hurdle != 0 ? HurdleOffset(v, body, s, leg) : VaultCycle.TuckOffset(body, s);
            if (v.Hurdle == 0) tuck.x *= v.Side;
            return VaultJoint(body, leg, frame) + math.mul(frame.World, tuck);
        }

        private static float3 VaultTuck(in UHPAVaultState v, in UHPABodyData body, in UHPALimbData leg,
            in VaultFrame frame, float3 tuck, in UHPAGaitSettings s)
        {
            if (v.Hurdle != 0) tuck = HurdleOffset(v, body, s, leg);
            if (v.Hurdle == 0) tuck.x *= v.Side;
            return VaultJoint(body, leg, frame) + math.mul(frame.World, tuck);
        }

        // Lead foot core target (ankle, world) before the start offset decay: tucked, then down onto its landing.
        private static float3 VaultLeadCore(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s,
            in VaultFrame frame, float t, bool left, float3 tuckOffset)
        {
            var leg = left ? body.LeftLeg : body.RightLeg;
            float3 tuck = VaultTuck(v, body, leg, frame, tuckOffset, s);
            if (t < v.LandStart)
            {
                tuck = VaultEdgeSwing(v, body, s, leg, v.StartLeadPosition, v.LeadFold, v.StartLeadVelocity,
                    v.LeadFoldVelocity, v.LeadFoldSole, v.LandStart, t / math.max(v.LandStart, 1e-4f));
            }
            if (t <= v.LandStart) return tuck;
            float u = math.saturate((t - v.LandStart) / math.max(v.Touchdown - v.LandStart, 1e-4f));
            return VaultArc(VaultJoint(body, leg, frame), tuck, v.LeadLanding, math.smoothstep(0f, 1f, u));
        }

        private static float VaultHermite(float a, float va, float b, float vb, float u)
        {
            float u2 = u * u, u3 = u2 * u;
            return (2f * u3 - 3f * u2 + 1f) * a + (u3 - 2f * u2 + u) * va
                + (-2f * u3 + 3f * u2) * b + (u3 - u2) * vb;
        }

        // Same lift-before-face construction as MantleSwing: a C1 Hermite path through
        // a waypoint derived from the rotated measured sole/capsule, with path-length timing.
        private static float3 VaultEdgeSwing(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPALimbData leg, float3 from, float3 to, float3 velocity, float3 endVelocity, quaternion sole, float duration, float u)
        {
            var o = v.Obstacle;
            u = math.saturate(u);
            float front = 0f, bottom = 0f, envelope = 0f;
            float radius = .5f * math.abs(leg.EndReference.y - leg.ContactReference.y);
            for (int point = 0; point < 4; point++)
            {
                float3 offset = math.mul(sole, FootClearance.SoleOffset(leg, s.FootLengthHeightFraction * body.Height, point));
                envelope = math.max(envelope, math.length(offset));
                front = math.max(front, math.dot(offset, o.Into));
                bottom = math.min(bottom, offset.y);
                if (point < 2)
                {
                    float3 centre = offset + math.mul(sole, new float3(0, radius, 0));
                    envelope = math.max(envelope, math.length(centre) + radius);
                    front = math.max(front, math.dot(centre, o.Into) + radius);
                    bottom = math.min(bottom, centre.y - radius);
                }
            }
            float margin = s.VaultClearanceFraction * body.MinimumLegReach;
            float fd = math.dot(from - o.EdgePoint, o.Into), td = math.dot(to - o.EdgePoint, o.Into);
            float fr = math.dot(from - o.EdgePoint, o.Right), tr = math.dot(to - o.EdgePoint, o.Right);
            // The ankle limiter can rotate the foot during the lift. Its measured bounding
            // sphere bounds every intermediate orientation at the front-edge waypoint.
            float reserve = math.max(0f, (v.EdgeSwing - 1) / 4f);
            float wd = -math.lerp(front, envelope, reserve) - margin;
            float wy = o.EdgePoint.y - math.lerp(bottom, -envelope, reserve) + margin;
            float depth, height, lateral;
            if (fd < wd && td > wd && from.y < wy)
            {
                float3 edge = o.EdgePoint + o.Into * wd + o.Right * tr;
                edge.y = wy;
                float before = math.distance(from, edge), after = math.distance(edge, to);
                float split = math.clamp(before / math.max(before + after, 1e-4f), 1e-3f, 1f - 1e-3f);
                float d0 = (wd - fd) / split, d1 = (td - wd) / (1f - split);
                float tangent = math.min(.5f * (d0 + d1), 3f * math.min(d0, d1));
                if (u < split)
                {
                    float q = u / split;
                    depth = VaultHermite(fd, math.dot(velocity, o.Into) * duration * split, wd, tangent * split, q);
                    height = VaultHermite(from.y, velocity.y * duration * split, wy, 0f, q);
                    lateral = VaultHermite(fr, math.dot(velocity, o.Right) * duration * split, tr, 0f, q);
                }
                else
                {
                    float q = (u - split) / (1f - split);
                    depth = VaultHermite(wd, tangent * (1f - split), td, math.dot(endVelocity, o.Into) * duration * (1f - split), q);
                    height = VaultHermite(wy, 0f, to.y, endVelocity.y * duration * (1f - split), q);
                    lateral = VaultHermite(tr, 0f, tr, math.dot(endVelocity, o.Right) * duration * (1f - split), q);
                }
            }
            else
            {
                depth = VaultHermite(fd, math.dot(velocity, o.Into) * duration, td, math.dot(endVelocity, o.Into) * duration, u);
                height = VaultHermite(from.y, velocity.y * duration, to.y, endVelocity.y * duration, u);
                lateral = VaultHermite(fr, math.dot(velocity, o.Right) * duration, tr, math.dot(endVelocity, o.Right) * duration, u);
            }
            float3 target = o.EdgePoint + o.Into * depth + o.Right * lateral;
            target.y = height;
            return target;
        }

        private static void VaultFeet(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, in VaultFrame frame, float t, float3 tuckOffset, out UHPAFootGaitOutput left, out UHPAFootGaitOutput right)
        {
            bool trailLeft = v.TrailLeft != 0;
            left = VaultFoot(v, body, s, input, frame, t, true, trailLeft, tuckOffset);
            right = VaultFoot(v, body, s, input, frame, t, false, trailLeft, tuckOffset);
            float3 across = math.mul(input.RootRotation, new float3(1, 0, 0));
            float minimumSeparation = .25f * math.distance(body.LeftLeg.UpperReference, body.RightLeg.UpperReference);
            for (int pass = 0; pass < 5; pass++)
            {
                var previousLeft = left;
                var previousRight = right;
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
                // At a fixed point the remaining deterministic passes cannot change either target.
                if (math.all(math.asuint(left.Position) == math.asuint(previousLeft.Position)) && math.all(math.asuint(right.Position) == math.asuint(previousRight.Position))
                    && math.all(math.asuint(left.Rotation.value) == math.asuint(previousLeft.Rotation.value))
                    && math.all(math.asuint(right.Rotation.value) == math.asuint(previousRight.Rotation.value))) break;
            }
        }

        private static void VaultPose(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, ref UHPAGaitOutput output)
        {
            ref var v = ref state.Vault;
            float t = v.Seconds;
            var frame = VaultFrameAt(v, body, s, input, t);
            bool trailLeft = v.TrailLeft != 0;
            VaultFeet(v, body, s, input, frame, t, VaultCycle.TuckOffset(body, s), out var left, out var right);
            output.LeftFoot = left;
            output.RightFoot = right;
            output.PelvisOffsetInRoot = math.mul(math.inverse(input.RootRotation), frame.Hip - input.RootPosition) - body.HipsReference;
            output.PelvisRotation = frame.Pelvis;
            // Landing: the trunk flexes with the absorption, as the jump's landing.
            float lean = VaultTorsoLean(v, body, s, frame.Lean, t);
            output.TorsoLeanRadians = lean;
            output.TorsoCounterYawRadians = frame.Counter;
            // Keep the head upright along travel; no inherited lateral dive or landing-floor fixation.
            quaternion trunk = math.mul(math.mul(quaternion.RotateY(frame.Counter), quaternion.RotateX(lean)), frame.Pelvis);
            output.HeadRotation = math.slerp(v.StartHead, math.inverse(trunk), VaultCycle.S(t / s.VaultRotationBlendSeconds));
            // Start from the captured running arms. The free arm counter-swings with the existing
            // running amplitude; the support arm follows its captured-palm trajectory.
            float midline = (body.LeftArm.UpperReference.x + body.RightArm.UpperReference.x) * .5f;
            float flight = VaultStyle(v, t);
            float free = math.lerp(v.StartFreeHand.ShoulderRadians, -math.radians(s.RunArmDegrees), flight);
            float freeElbow = math.lerp(v.StartFreeHand.ElbowRadians, math.radians(s.RunElbowDegrees), flight);
            bool palmLeft = trailLeft;
            output.LeftHand = HandOutput(body.LeftArm, body.LeftLeg, -1f, palmLeft ? v.StartPlantHand.ShoulderRadians : free,
                palmLeft ? v.StartPlantHand.ElbowRadians : freeElbow, input.LeftHandHeld, default, midline);
            output.RightHand = HandOutput(body.RightArm, body.RightLeg, 1f, palmLeft ? free : v.StartPlantHand.ShoulderRadians,
                palmLeft ? freeElbow : v.StartPlantHand.ElbowRadians, input.RightHandHeld, default, midline);
            if (v.Hurdle != 0)
            {
                // Same contralateral drive and profile angles as the running jump. Both arms keep
                // their captured start and recover once the lead leg extends; neither owns a palm.
                float drive = math.radians(s.JumpRunArmDegrees);
                float back = -math.radians(s.JumpArmBackDegrees);
                float enter = VaultCycle.S(t / math.max(v.ToeOff, s.VaultRotationBlendSeconds));
                float recover = VaultCycle.S((t - v.LandStart) / math.max(v.End - v.LandStart, 1e-3f));
                float leftStart = trailLeft ? v.StartPlantHand.ShoulderRadians : v.StartFreeHand.ShoulderRadians;
                float rightStart = trailLeft ? v.StartFreeHand.ShoulderRadians : v.StartPlantHand.ShoulderRadians;
                float leftAngle = math.lerp(math.lerp(leftStart, trailLeft ? drive : back, enter), leftStart, recover);
                float rightAngle = math.lerp(math.lerp(rightStart, trailLeft ? back : drive, enter), rightStart, recover);
                float leftElbow = trailLeft ? v.StartPlantHand.ElbowRadians : v.StartFreeHand.ElbowRadians;
                float rightElbow = trailLeft ? v.StartFreeHand.ElbowRadians : v.StartPlantHand.ElbowRadians;
                float elbow = math.radians(s.RunElbowDegrees);
                output.LeftHand = HandOutput(body.LeftArm, body.LeftLeg, -1f, leftAngle,
                    math.lerp(leftElbow, elbow, enter * (1f - recover)), input.LeftHandHeld, default, midline);
                output.RightHand = HandOutput(body.RightArm, body.RightLeg, 1f, rightAngle,
                    math.lerp(rightElbow, elbow, enter * (1f - recover)), input.RightHandHeld, default, midline);
            }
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

        // Apply limits to the final paired targets, after foot ordering. This also runs during exit:
        // a damped offset must not put a sole below its support or over-flex an ankle.
        private static void VaultContactLimits(in UHPALimbData leg, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAVaultObstacle obstacle, in VaultFrame frame, ref UHPAFootGaitOutput foot)
        {
            float3 joint = VaultJoint(body, leg, frame);
            float footLength = s.FootLengthHeightFraction * body.Height;
            for (int pass = 0; pass < 3; pass++)
            {
                float3 previousPosition = foot.Position;
                quaternion previousRotation = foot.Rotation;
                float3 knee = MantleCycle.KneePoint(leg, joint, foot.Position, MantleCycle.KneeBend(leg, foot.Position - joint, VaultLegFrame(leg, body, frame)));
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
                        knee = MantleCycle.KneePoint(leg, joint, target, MantleCycle.KneeBend(leg, target - joint, VaultLegFrame(leg, body, frame)));
                        if (MantleCycle.HipFlexion(leg, knee - joint, frame.World) > flexionLimit) low = mid; else high = mid;
                    }
                    foot.Position = VaultArc(joint, foot.Position, rest, high);
                }
                knee = MantleCycle.KneePoint(leg, joint, foot.Position, MantleCycle.KneeBend(leg, foot.Position - joint, VaultLegFrame(leg, body, frame)));
                quaternion sole = math.mul(foot.Rotation, math.inverse(leg.EndRotationInRoot));
                float3 shin = math.mul(math.inverse(sole), knee - foot.Position);
                float angle = math.atan2(shin.z, shin.y);
                float clamped = math.clamp(angle, -math.radians(s.VaultPlantarflexionDegrees), math.radians(math.max(0f, s.AnkleDorsiflexionDegrees - 1f)));
                // A zero angle is the identity. Computing q*I*inverse(q) still introduced ULP drift,
                // preventing the existing fixed-point guards from terminating repeated contact solves.
                if (angle != clamped)
                {
                    quaternion correction = math.mul(math.mul(sole, quaternion.RotateX(angle - clamped)), math.inverse(sole));
                    if (foot.Planted != 0)
                    {
                        float3 pivot = foot.Position + math.mul(sole, FootClearance.SoleOffset(leg, footLength, angle > clamped ? 1 : 0));
                        foot.Position = pivot + math.mul(correction, foot.Position - pivot);
                    }
                    foot.Rotation = math.mul(correction, foot.Rotation);
                }
                sole = math.mul(foot.Rotation, math.inverse(leg.EndRotationInRoot));
                float floor = math.dot(foot.Position - obstacle.EdgePoint, obstacle.Into) < 0f ? obstacle.FloorHeight : obstacle.BackFloorHeight;
                float lift = 0f;
                for (int point = 0; point < 4; point++)
                    lift = math.max(lift, floor - (foot.Position + math.mul(sole, FootClearance.SoleOffset(leg, footLength, point))).y);
                foot.Position.y += lift;
                if (math.all(math.asuint(foot.Position) == math.asuint(previousPosition)) && math.all(math.asuint(foot.Rotation.value) == math.asuint(previousRotation.value))) break;
            }
            foot.ContactPosition = foot.Position - VaultAnkleOffset(leg, foot.Rotation);
        }

        private static UHPAFootGaitOutput VaultFoot(in UHPAVaultState v, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, in VaultFrame frame, float t, bool left, bool trailLeft, float3 tuckOffset)
        {
            var leg = left ? body.LeftLeg : body.RightLeg;
            bool trail = left == trailLeft;
            float l = math.max(body.MinimumLegReach, 1e-4f);
            quaternion landing = left ? v.LandingRotationLeft : v.LandingRotationRight;
            // Carry the calibrated neutral sole with the pelvis; anatomical ankle limiting follows.
            quaternion air = math.mul(VaultLegFrame(leg, body, frame), leg.EndRotationInRoot);
            float3 ankle;
            quaternion rotation;
            byte planted = 0;
            if (trail)
            {
                if (t < v.ToeOff)
                {
                    ankle = v.TrailContact;
                    rotation = v.TrailRotation;
                    planted = 1;
                }
                else if (t < v.End)
                {
                    float3 rolled = v.TrailToeContact;
                    quaternion rolledRotation = v.TrailToeRotation;
                    float3 extended = VaultTuck(v, body, leg, frame, tuckOffset, s);
                    // Cubic Hermite keeps zero endpoint velocity without the quintic's narrow speed peak.
                    float out_ = math.smoothstep(0f, 1f, (t - v.ToeOff) / math.max(v.CrossStart - v.ToeOff, 1e-3f));
                    float3 joint = VaultJoint(body, leg, frame);
                    if (v.EdgeSwing != 0)
                        ankle = t < v.CrossStart
                            ? VaultEdgeSwing(v, body, s, leg, rolled, v.TrailFold, float3.zero, v.FoldVelocity,
                                v.FoldSole, v.CrossStart - v.ToeOff, (t - v.ToeOff) / math.max(v.CrossStart - v.ToeOff, 1e-4f))
                            : extended;
                    else
                    {
                        float3 start = joint + math.normalizesafe(rolled - joint) * math.min(math.distance(rolled, joint), .95f * math.min(l, leg.Reach));
                        ankle = VaultArc(joint, start, extended, out_);
                    }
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
                    ankle = VaultLeadCore(v, body, s, frame, t, left, tuckOffset);
                    rotation = math.slerp(v.StartLeadRotation, air, VaultCycle.S(t / math.max(v.LandStart, 1e-3f)));
                    if (t > v.LandStart)
                        rotation = math.slerp(rotation, landing, VaultCycle.S((t - v.LandStart) / math.max(v.Touchdown - v.LandStart, 1e-3f)));
                }
                else
                {
                    ankle = v.LeadLanding;
                    rotation = landing;
                    planted = 1;
                    // The shared anatomical ankle limiter pivots the support foot around its toe/heel.
                }
            }
            if (planted == 0)
            {
                float3 joint = VaultJoint(body, leg, frame);
                ankle = MantleCycle.KeepLegSpan(leg, joint, VaultLegFrame(leg, body, frame), ankle, MantleCycle.MinimumLegFraction * l, .95f * math.min(l, leg.Reach));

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
