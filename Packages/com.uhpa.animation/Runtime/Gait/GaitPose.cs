using Unity.Mathematics;
using UHPA.Baked;

namespace UHPA.Gait
{
    public static partial class GaitCycle
    {
        // spec §9: a bounded pelvis adaptation always emits a pose; unreachable requests never fail.
        private static void UpdateBody(ref UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            float dt = input.DeltaTime;
            float length = body.MinimumLegReach;
            bool active = state.Transition != UHPAGaitTransition.Rest
                && state.Transition != UHPAGaitTransition.Returning;
            float wave = math.sin(2f * math.PI * state.Phase);
            bool run = state.Mode == UHPAGaitMode.Run;
            // Walking bob only; running height comes from the spring-mass model below.
            float bob = -s.WalkBobFraction * math.saturate(state.Froude / s.WalkBobFroude) * length
                * math.cos(4f * math.PI * state.Phase);
            float sway = -s.LateralSwayWidthFraction * GaitMath.HipWidth(body)
                * (1f - math.saturate(state.Froude / s.SwayFroude)) * wave;
            float speed = math.length(state.SmoothedVelocity);
            float yaw = math.radians(s.PelvisYawDegrees)
                * math.saturate(speed / (s.PelvisYawSpeedFraction * math.sqrt(s.Gravity * length))) * wave;
            float list = -math.radians(s.PelvisListDegrees) * wave;
            float running = GaitMath.RunningWeight(state.DutyFactor, s);
            bool measuredTerrain = state.LeftFoot.MeasuredLanding != 0 || state.RightFoot.MeasuredLanding != 0
                || state.LeftFoot.TerrainRejected != 0 || state.RightFoot.TerrainRejected != 0
                || state.LeftFoot.RecoveringSupport != 0 || state.RightFoot.RecoveringSupport != 0;
            // A terrain reach ceiling can disappear at liftoff even though the flat running curve is
            // continuous. Retain its existing spring, then fade out using the same profile half-life.
            state.TerrainPelvisBlend = measuredTerrain ? 1f : state.TerrainPelvisBlend
                * (s.PelvisSmoothingHalfLife > 0f ? math.exp(-math.LN2 * dt / s.PelvisSmoothingHalfLife) : 0f);
            float supportHeight = SupportHeight(body, state, input);
            float3 rest = new float3(0, supportHeight - s.PelvisRestLowerFraction * length, 0);
            if (active)
            {
                float3 offset = new float3(sway, rest.y + bob + ObstaclePelvisRise(state, body, s), 0);
                quaternion pelvisRotation = math.mul(quaternion.RotateY(yaw), quaternion.RotateZ(list));
                bool obstaclePair = ObstaclePairPelvis(ref offset, ref pelvisRotation, state, body, s, dt, input.RootPosition);
                // Blend walking into spring-mass running as double support vanishes (RunningWeight).
                if (running > 0f && !obstaclePair)
                    offset.y = math.lerp(offset.y,
                        RunningPelvisHeight(state, body, s, input, offset, pelvisRotation, supportHeight), running);
                float ceiling = offset.y;
                ConstrainPelvis(ref ceiling, offset, pelvisRotation, state.LeftFoot, body.LeftLeg, body, s, input);
                ConstrainPelvis(ref ceiling, offset, pelvisRotation, state.RightFoot, body.RightLeg, body, s, input);
                // Flat running is already anchored at touchdown. Measured terrain needs the actual
                // upcoming foot's reach bound before contact, as walking does, to avoid a downward snap.
                float anticipation = math.max(1f - running, state.TerrainPelvisBlend);
                AnticipateTouchdown(ref ceiling, offset, pelvisRotation, anticipation, state, state.LeftFoot, body.LeftLeg, body, s, input);
                AnticipateTouchdown(ref ceiling, offset, pelvisRotation, anticipation, state, state.RightFoot, body.RightLeg, body, s, input);
                float floor = supportHeight - s.MaxPelvisDropFraction * length;
                offset.y = math.max(floor, ceiling);
                // The target jumps when the cycle phase restarts (sway and bob follow the phase) or a landing
                // re-plan moves the support (20-38 g at the pelvis at 60 Hz). A critically damped spring
                // (Holden, "Spring-It-On") follows it; planted-leg reach still caps the smoothed height.
                // Flat running is continuous by construction, and lagging it let the reach cap kink it
                // (5.5 g at Froude 3). Terrain reach changes retain this spring until their blend fades.
                // Accepted obstacle support already follows a smooth cached profile. A second
                // spring would delay it behind the pose used to validate limb clearance.
                float halfLife = obstaclePair ? 0f : s.PelvisSmoothingHalfLife * math.max(1f - running, state.TerrainPelvisBlend);
                if (halfLife <= 1e-4f)
                    state.PelvisVelocity = (offset - state.PelvisOffsetInRoot) / dt;
                else
                {
                    float y = 2f * math.LN2 / halfLife;
                    float3 j0 = state.PelvisOffsetInRoot - offset;
                    float3 j1 = state.PelvisVelocity + j0 * y;
                    float decay = math.exp(-y * dt);
                    float3 smoothed = decay * (j0 + j1 * dt) + offset;
                    state.PelvisVelocity = decay * (state.PelvisVelocity - j1 * y * dt);
                    // The reach cap at the smoothed horizontal offset, where the pelvis actually is: at the
                    // target's, the spring's lag behind the sway left the trailing leg of a sideways walk at
                    // 0.983 of its reach (limit 0.98).
                    float reach = float.MaxValue;
                    ConstrainPelvis(ref reach, smoothed, pelvisRotation, state.LeftFoot, body.LeftLeg, body, s, input);
                    ConstrainPelvis(ref reach, smoothed, pelvisRotation, state.RightFoot, body.RightLeg, body, s, input);
                    // Anticipation must constrain the rendered spring state too: smoothing only its target
                    // leaves a lag that the planted reach cap removes in one frame at touchdown.
                    if (state.StairTread > 0f)
                    {
                        AnticipateTouchdown(ref reach, smoothed, pelvisRotation, 1f - running, state, state.LeftFoot, body.LeftLeg, body, s, input);
                        AnticipateTouchdown(ref reach, smoothed, pelvisRotation, 1f - running, state, state.RightFoot, body.RightLeg, body, s, input);
                    }
                    float bound = math.max(floor, reach);
                    if (smoothed.y > bound)
                    {
                        smoothed.y = bound;
                        state.PelvisVelocity.y = math.min(state.PelvisVelocity.y, 0f);
                    }
                    offset = smoothed;
                }
                state.PelvisOffsetInRoot = offset;
                state.PelvisRotation = pelvisRotation;
            }
            else state.PelvisVelocity = float3.zero;
            float3 acceleration = (state.SmoothedVelocity - state.PreviousSmoothedVelocity) / dt;
            float forwardAcceleration = math.mul(math.inverse(input.RootRotation), acceleration).z;
            float accelerationLean = math.clamp(s.AccelerationLeanGain * forwardAcceleration / s.Gravity,
                math.radians(s.LeanMinDegrees), math.radians(s.LeanMaxDegrees));
            float speedLean = math.radians(run ? math.lerp(s.RunLeanMinDegrees, s.RunLeanMaxDegrees,
                math.saturate((state.Froude - s.RunDutyFroudeStart) / s.RunDutyFroudeRange)) : s.WalkLeanDegrees);
            TerrainPosture(state, body, s, input, out float terrainLean, out float headPitch);
            float lean = state.Mode == UHPAGaitMode.Idle ? 0f : accelerationLean + speedLean + terrainLean;
            float leanResponse = GaitMath.Response(dt, s.LeanResponseSeconds);
            state.TorsoLeanRadians = math.lerp(state.TorsoLeanRadians, lean, leanResponse);
            state.HeadPitchRadians = math.lerp(state.HeadPitchRadians, state.Mode == UHPAGaitMode.Idle ? 0f : headPitch, leanResponse);
            state.TorsoCounterYawRadians = active ? -s.TorsoCounterRotation * yaw : 0f;

            if (state.Transition == UHPAGaitTransition.Returning)
            {
                state.TransitionSeconds += dt;
                float blend = GaitMath.SmootherStep(state.TransitionSeconds / s.RestReturnSeconds);
                state.PelvisOffsetInRoot = math.lerp(state.ReturnPelvisOffset, rest, blend);
                state.PelvisRotation = math.slerp(state.ReturnPelvisRotation, quaternion.identity, blend);
                state.TorsoLeanRadians = math.lerp(state.ReturnLean, 0f, blend);
                if (blend >= 1f) state.Transition = UHPAGaitTransition.Rest;
            }
            if (state.Transition == UHPAGaitTransition.Rest)
            {
                state.PelvisOffsetInRoot = rest;
                state.PelvisRotation = quaternion.identity;
            }
            float armAmplitude = GaitMath.ArmAmplitudeRadians(state.Mode, state.Froude,
                GaitMath.ArmRunningWeight(state.DutyFactor, s), s);
            float leftArm = active ? -armAmplitude * wave : 0f;
            state.LeftArmRadians = leftArm;
            state.RightArmRadians = -leftArm;
        }

        // Spring-mass running (Blickhan 1989; McMahon & Cheng 1990) with the sine-wave vertical force of
        // Morin et al. 2005 (J Appl Biomech 21:167): contact time tc and flight time tf come from the
        // cadence and duty factor, F_max/m = g*pi/2*(tf/tc + 1), flight is ballistic. Height and vertical
        // velocity are continuous and acceleration stays within [-g, F_max/m - g], so stance changes cannot
        // snap the pelvis. The curve is anchored at touchdown: the landing leg at its extension limit with
        // the planned lead (half the stance travel) and the heel-strike roll, as the landing planner uses.
        private static float RunningPelvisHeight(in UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input, float3 offset, quaternion pelvisRotation, float supportHeight)
        {
            float frequency = math.max(state.Frequency, 1e-3f);
            float contact = math.max(state.DutyFactor, 1e-3f) / frequency;
            float flight = math.max(0f, .5f / frequency - contact);
            float time = math.frac(2f * state.Phase) * .5f / frequency;
            float g = s.Gravity;
            float height;
            if (time < contact)
            {
                float force = g * math.PI * .5f * (flight / contact + 1f);
                float w = math.PI / contact;
                height = -.5f * g * flight * time - .5f * g * time * time
                    + force / w * (time - math.sin(w * time) / w);
            }
            else
            {
                float t = time - contact;
                height = .5f * g * flight * t - .5f * g * t * t;
            }
            float lead = .5f * state.DutyFactor * state.Stride;
            float touchdown = float.MaxValue;
            TouchdownHeight(ref touchdown, state.LeftFoot, body.LeftLeg, body, s, input, offset, pelvisRotation, supportHeight, lead);
            TouchdownHeight(ref touchdown, state.RightFoot, body.RightLeg, body, s, input, offset, pelvisRotation, supportHeight, lead);
            return touchdown + height;
        }

        private static void TouchdownHeight(ref float touchdown, in UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, float3 offset,
            quaternion pelvisRotation, float supportHeight, float lead)
        {
            float3 up = math.mul(input.RootRotation, new float3(0, 1, 0));
            var landing = new UHPAFootGaitState
            {
                ContactPosition = input.RootPosition + math.mul(input.RootRotation,
                    limb.ContactReference + new float3(0, supportHeight, lead)),
                ContactRotation = GaitMath.SurfaceRotation(input.RootRotation, limb.EndRotationInRoot, up),
                Normal = up, Planted = 1, Pivot = UHPAFootPivot.Heel, Pivots = foot.Pivots,
                RollRadians = math.radians(s.RunHeelDegrees)
            };
            ConstrainPelvis(ref touchdown, offset, pelvisRotation, landing, limb, body, s, input);
        }

        // A planted-only reach bound appears at heel strike and snaps the pelvis down (UE5 Foot Placement
        // smooths the same planted-leg swap). Instead the swinging leg's bound at its planned touchdown
        // (landing target, heel-strike roll, root advanced by the remaining swing time) fades in over the
        // swing, reaching its full value exactly when the foot plants, so the bound has no jump.
        private static void AnticipateTouchdown(ref float ceiling, float3 offset, quaternion pelvisRotation,
            float weight, in UHPAGaitState state, in UHPAFootGaitState foot, in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            if (foot.Planted != 0 || weight <= 0f) return;
            var obstaclePlan = limb.UpperRole == body.LeftLeg.UpperRole ? state.LeftObstacleCurve.PairPlan : state.RightObstacleCurve.PairPlan;
            // This complete profile already returns smoothly to a validated common support pose.
            // Blending its higher mid-flight pelvis toward the endpoint reach cap erases the
            // anticipatory rise and puts the still-planted thigh through the front/top corner.
            if (foot.Obstacle.Valid != 0 && obstaclePlan.Valid != 0
                && math.all(obstaclePlan.Landing == foot.LandingTarget) && math.all(obstaclePlan.Takeoff == foot.LiftoffPoint)) return;
            // The touchdown roll: a heel strike forward, a forefoot contact backward (GaitMath.Roll).
            float roll = GaitMath.TouchdownRoll(state.Mode == UHPAGaitMode.Run,
                GaitMath.BackwardWeight(state.SmoothedVelocity, input.RootRotation, input.GroundNormal), s);
            var landing = new UHPAFootGaitState
            {
                ContactPosition = foot.LandingTarget, ContactRotation = foot.LandingRotation,
                Normal = foot.LandingNormal, Planted = 1, Pivot = GaitMath.RollPivot(roll), Pivots = foot.Pivots,
                RollRadians = roll
            };
            var touchdown = input;
            touchdown.RootPosition += state.SmoothedVelocity * (1f - foot.SwingProgress) * foot.SwingSeconds;
            float bound = offset.y;
            ConstrainPelvis(ref bound, offset, pelvisRotation, landing, limb, body, s, touchdown);
            ceiling = math.min(ceiling, math.lerp(offset.y, bound, weight * GaitMath.SmootherStep(foot.SwingProgress)));
        }

        // Spec terrain §4/§6: the pelvis height follows the LOWER foot. A swinging foot counts at its
        // unlifted surface point (liftoff -> landing), so the height is continuous across liftoff and
        // touchdown. Averaging planted feet let the pelvis rise to the upper foot on a slope; at the
        // trailing foot's liftoff it jumped up and left the swinging leg out of reach.
        private static float SupportHeight(in UHPABodyData body, in UHPAGaitState state, in UHPAGaitInput input)
        {
            float3 up = math.mul(input.RootRotation, new float3(0, 1, 0));
            return math.min(FootSupportHeight(state.LeftFoot, body.LeftLeg, input, up),
                FootSupportHeight(state.RightFoot, body.RightLeg, input, up));
        }

        private static float FootSupportHeight(in UHPAFootGaitState foot, in UHPALimbData limb, in UHPAGaitInput input, float3 up)
        {
            float3 point = foot.Planted != 0 ? foot.ContactPosition
                : math.lerp(foot.LiftoffPoint, foot.LandingTarget, GaitMath.SmootherStep(foot.SwingProgress));
            return math.dot(point - input.RootPosition - math.mul(input.RootRotation, limb.ContactReference), up);
        }

        private static void ConstrainPelvis(ref float ceiling, float3 offset, quaternion pelvisRotation,
            in UHPAFootGaitState foot,
            in UHPALimbData limb, in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            ceiling = math.min(ceiling, PlantedPelvisCeiling(foot, limb, body, s, offset,
                pelvisRotation, input.RootPosition, input.RootRotation));
        }

        internal static float PlantedPelvisCeiling(in UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings s, float3 offset, quaternion pelvisRotation,
            float3 rootPosition, quaternion rootRotation)
        {
            if (foot.Planted == 0) return float.MaxValue;
            float3 ankle = FootOutput(foot, limb, body, s).Position;
            return PelvisCeilingForAnkle(ankle, limb, body, s, offset, pelvisRotation, rootPosition, rootRotation);
        }

        internal static float PelvisCeilingForAnkle(float3 ankle, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings s, float3 offset, quaternion pelvisRotation,
            float3 rootPosition, quaternion rootRotation)
        {
            float3 localAnkle = math.mul(math.inverse(rootRotation), ankle - rootPosition);
            float3 hip = body.HipsReference + math.mul(pelvisRotation, limb.UpperReference - body.HipsReference);
            float3 difference = hip + new float3(offset.x, 0, offset.z) - localAnkle;
            float reach = body.MinimumLegReach * s.LegExtensionLimit;
            float height = math.sqrt(math.max(0f, reach * reach - difference.x * difference.x - difference.z * difference.z));
            return localAnkle.y + height - hip.y;
        }

        // spec §8: the sole anchor stays fixed; the ankle moves around the heel/metatarsal pivot.
        private static UHPAFootGaitOutput FootOutput(in UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings s, UHPAGroundHit groundHit = default, bool hasTerrainQueries = false)
        {
            quaternion surface = math.mul(foot.ContactRotation, math.inverse(limb.EndRotationInRoot));
            float3 ankle = foot.ContactPosition + math.mul(surface, limb.EndReference - limb.ContactReference);
            float3 forward = math.mul(surface, new float3(0, 0, 1));
            float3 right = math.normalizesafe(math.cross(foot.Normal, forward), new float3(1, 0, 0));
            quaternion roll = quaternion.AxisAngle(right, -foot.RollRadians);
            float3 correction;
            if (foot.Planted != 0)
                correction = PivotCorrection(foot, limb, body, s, foot.Pivot);
            else
            {
                // Preserve the actual toe-off ankle, then meet the touchdown ankle at landing.
                // Only the ankle correction blends; the material contact trajectory remains spec §7.
                // The touchdown pivot follows the roll sign as for a planted foot: a forefoot contact (walking
                // backward, or toe-first on a steep ascent) turns about the toes. Turning a heel-raised foot
                // about the heel drove the toes under the landing surface and the ankle jumped at the plant,
                // where the planted pivot became the toes.
                var touchdown = foot;
                if (foot.Obstacle.Valid != 0)
                {
                    // An airborne shoe rotates around the ankle. Its positional correction meets
                    // the accepted heel strike; it must not orbit a ground pivot as ankle IK turns it.
                    touchdown.RollRadians = foot.ObstacleTouchdownRoll;
                    touchdown.ContactRotation = foot.LandingRotation;
                    touchdown.Normal = foot.LandingNormal;
                }
                correction = math.lerp(foot.LiftoffAnkleCorrection,
                    PivotCorrection(touchdown, limb, body, s, GaitMath.RollPivot(touchdown.RollRadians)),
                    GaitMath.SmootherStep(foot.SwingProgress));
            }
            quaternion rotation = math.mul(roll, foot.ContactRotation);
            float3 position = ankle + correction;
            // ContactPosition includes swing lift. Its unlifted interpolation defines the
            // sampled per-foot plane, and follows moving supports through the existing anchors.
            float3 plane = foot.Planted != 0 ? foot.ContactPosition
                : math.lerp(foot.LiftoffPoint, foot.LandingTarget, GaitMath.SmootherStep(foot.SwingProgress));
            // A positive gap at u=0/1 would jump away from the material pivot. Fade only
            // at those contact boundaries; the interior swing has the full 0.005 L margin.
            float margin = foot.Planted != 0 ? 0f : .005f * body.MinimumLegReach
                * GaitMath.SmootherStep(foot.SwingProgress / .05f)
                * GaitMath.SmootherStep((1f-foot.SwingProgress) / .05f);
            // A host hit is authoritative even when swing interpolation is above another plane - except for
            // a swinging foot of a terrain host (swing profile present, LiftoffTreadEnd > 0): its hit is the
            // landing spot, and that plane extended back under the liftoff tread threw the foot up to the
            // landing height at liftoff (0.7 m in two frames, 450 g, up stairs and slopes). There the swing
            // profile lift and the liftoff-surface clearance below cover the terrain.
            // Profiles can arrive before tread metadata or be missing for one ray. The terrain
            // host still owns future landing hits; never extend those planes under the departing foot.
            bool useHit = groundHit.Valid != 0 && (foot.Planted != 0
                || foot.LandingUnsupported == 0 && !hasTerrainQueries && foot.LiftoffTreadEnd <= 0f);
            float3 clearanceNormal = useHit ? math.normalize(groundHit.Normal) : foot.Normal;
            if (useHit) plane = groundHit.Point;
            if (useHit || foot.Planted == 0 || foot.Pivot != UHPAFootPivot.Ankle)
                position = FootClearance.Lift(position,rotation,limb,s.FootLengthHeightFraction*body.Height,
                    plane,clearanceNormal,margin);
            if (foot.Planted == 0 && foot.LiftoffTreadEnd > 0f)
            {
                // The clearance plane above is the landing surface. Walking down (stairs, the foot of a slope)
                // the toe-off pitch dipped the toe 5-7 mm into the surface it was leaving, which lies above the
                // landing plane. Keep the sole clear of the liftoff surface plane too until the toe passes the
                // first profile sample off that plane, released over one spacing beyond it (over-holding there
                // only lifts the foot).
                float footLength = s.FootLengthHeightFraction * body.Height;
                // The toe's signed place along the chord: ahead walking forward, behind walking backward,
                // where it is the last to leave the liftoff tread (the toes-down touchdown roll dipped it 0.0096 L
                // into the nosing it was leaving, walking backward down 0.4 L stairs).
                SoleAlongChord(foot, limb, body, s, out _, out float toe);
                float spacing = foot.SwingProfileSpacing > 0f ? foot.SwingProfileSpacing : 1f / (UHPASwingProfile.Samples + 1f);
                float reach = GaitMath.SmootherStep(foot.SwingProgress) + toe;
                float hold = math.saturate((foot.LiftoffTreadEnd + spacing - reach) / spacing);
                if (hold > 0f)
                    position = math.lerp(position, FootClearance.Lift(position, rotation, limb, footLength,
                        foot.LiftoffPoint, math.normalizesafe(foot.LiftoffNormal, new float3(0, 1, 0)), margin), hold);
                // Landing side: the toe-first touchdown pitch (ankle range on steep ascents) dipped the toe
                // 2-5 cm into the landing tread. Once the toe reaches the landing surface (ramping in over the
                // spacing before it, where its riser may be), the pitched sole stays above that plane.
                float landingHold = math.saturate((reach - (foot.LandingTreadStart - spacing)) / spacing);
                if (landingHold > 0f)
                    position = math.lerp(position, FootClearance.Lift(position, rotation, limb, footLength,
                        foot.LandingTarget, math.normalizesafe(foot.LandingNormal, new float3(0, 1, 0)), margin), landingHold);
            }
            return new UHPAFootGaitOutput
            {
                Position = position,
                Rotation = rotation,
                ContactPosition = foot.ContactPosition,
                Planted = foot.Planted,
                Weight = 1f
            };
        }

        /// <summary>
        /// Signed places of the heel and toe along the horizontal swing chord, relative to the contact point
        /// and as fractions of the chord: walking forward the toe leads (+) and the heel trails (-), walking
        /// backward the heel leads. Measured in the landing sole's horizontal plane (the sole is horizontal
        /// for the swing clearance), so forward walking keeps the plain heel and toe offsets.
        /// </summary>
        internal static void SoleAlongChord(in UHPAFootGaitState foot, in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings s, out float heel, out float toe)
        {
            float3 chord = (foot.LandingTarget - foot.LiftoffPoint) * new float3(1, 0, 1);
            float chordLength = math.max(math.length(chord), 1e-4f);
            float3 along = new float3(0, 0, 1);
            if (math.lengthsq(chord) > 1e-8f)
            {
                quaternion sole = math.mul(foot.LandingRotation, math.inverse(limb.EndRotationInRoot));
                float3 local = math.mul(math.inverse(sole), chord);
                along = math.normalizesafe(new float3(local.x, 0f, local.z), along);
            }
            float length = s.FootLengthHeightFraction * body.Height;
            float3 contact = limb.ContactReference - limb.EndReference;
            float3 h = FootClearance.SoleOffset(limb, length, 0) - contact;
            float3 t = FootClearance.SoleOffset(limb, length, 1) - contact;
            heel = (h.x * along.x + h.z * along.z) / chordLength;
            toe = (t.x * along.x + t.z * along.z) / chordLength;
        }

        /// <summary>
        /// The sole's trailing and leading extents along the horizontal swing chord, relative to the contact
        /// point and as fractions of the chord (trailing &lt;= 0 &lt;= leading): the extremes of all four sole
        /// points (heel, toe, inner and outer edge). Walking forward or backward these are the heel and toe;
        /// walking sideways the chord runs across the foot and they are its inner and outer edges, which
        /// <see cref="SoleAlongChord"/> (heel and toe only) put at the contact point: the leading edge then
        /// met each riser before the swing lifted over it (0.07 L into the step up 0.25 L risers) and the
        /// trailing edge cut the tread being left on the way down.
        /// </summary>
        internal static void SoleExtentAlongChord(in UHPAFootGaitState foot, in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings s, out float trailing, out float leading)
        {
            float3 chord = (foot.LandingTarget - foot.LiftoffPoint) * new float3(1, 0, 1);
            float chordLength = math.max(math.length(chord), 1e-4f);
            float3 along = new float3(0, 0, 1);
            if (math.lengthsq(chord) > 1e-8f)
            {
                quaternion sole = math.mul(foot.LandingRotation, math.inverse(limb.EndRotationInRoot));
                float3 local = math.mul(math.inverse(sole), chord);
                along = math.normalizesafe(new float3(local.x, 0f, local.z), along);
            }
            float length = s.FootLengthHeightFraction * body.Height;
            float3 contact = limb.ContactReference - limb.EndReference;
            trailing = 0f;
            leading = 0f;
            for (int point = 0; point < 4; point++)
            {
                float3 p = FootClearance.SoleOffset(limb, length, point) - contact;
                float place = (p.x * along.x + p.z * along.z) / chordLength;
                trailing = math.min(trailing, place);
                leading = math.max(leading, place);
            }
        }

        private static float3 PivotCorrection(in UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings s, UHPAFootPivot kind)
        {
            if (kind == UHPAFootPivot.Ankle) return float3.zero;
            quaternion surface = math.mul(foot.ContactRotation, math.inverse(limb.EndRotationInRoot));
            float3 ankleOffset = math.mul(surface, limb.EndReference - limb.ContactReference);
            float3 forward = math.mul(surface, new float3(0, 0, 1));
            float3 right = math.normalizesafe(math.cross(foot.Normal, forward), new float3(1, 0, 0));
            float sign = kind == UHPAFootPivot.Heel ? -1f : 1f;
            float3 pivotOffset = foot.Pivots.HasValue != 0
                ? math.mul(surface, kind == UHPAFootPivot.Heel
                    ? foot.Pivots.HeelOffsetInRoot : foot.Pivots.ToeOffsetInRoot)
                : sign * .5f * s.FootLengthHeightFraction * body.Height * forward;
            quaternion roll = quaternion.AxisAngle(right, -foot.RollRadians);
            return pivotOffset + math.mul(roll, ankleOffset - pivotOffset) - ankleOffset;
        }

        private static void CaptureLiftoffCorrection(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings s)
        {
            var output = FootOutput(foot, limb, body, s);
            quaternion surface = math.mul(foot.ContactRotation, math.inverse(limb.EndRotationInRoot));
            foot.LiftoffAnkleCorrection = output.Position - foot.ContactPosition
                - math.mul(surface, limb.EndReference - limb.ContactReference);
        }

        // spec §10: the neutral reach is anatomical, independent of the imported A/T-pose.
        private static UHPAHandGaitOutput HandOutput(in UHPALimbData arm, in UHPALimbData leg,
            float side, float angle, float elbow, byte held, in UHPArmClearanceData profile, float midline)
        {
            float skeletonLateral = side*(side*math.max(math.abs(arm.UpperReference.x),
                math.abs(leg.UpperReference.x))-midline) + .06f*arm.Reach;
            ArmClearanceTargets.Resolve(arm,profile,side,midline,skeletonLateral,angle,elbow,
                out var target,out var elbowTarget);
            return new UHPAHandGaitOutput
            {
                TargetInRoot = target,
                ElbowInRoot = elbowTarget,
                HasArmClearance = profile.IsCalibrated ? (byte)1 : (byte)0,
                Weight = held != 0 ? 0f : 1f,
                ShoulderRadians = angle,
                ElbowRadians = elbow
            };
        }

        /// <summary>
        /// Terrain §4/§5 posture. The trunk leans toward the pitch of the ground along the walking direction:
        /// forward going up a slope or stairs (Leroux, Fung & Barbeau 2002; stair ascent trunk flexion at least
        /// twice that of level walking), back going down a slope (progressively with the grade, at most
        /// DownhillLeanMaxDegrees), upright going down stairs (as on level ground). Only when walking forward:
        /// it fades with the angle between walking and facing (no data for backward or sideways walking).
        /// <para>Going down stairs the head pitches toward the treads StairGazeTreads ahead (Zietz & Hollands
        /// 2009), only by the extra angle compared with level ground at the same distance; eye height
        /// 0.936 of body height (Drillis & Contini).</para>
        /// </summary>
        private static void TerrainPosture(in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, out float lean, out float headPitch)
        {
            lean = 0f;
            headPitch = 0f;
            float3 travel = state.SmoothedVelocity * new float3(1, 0, 1);
            if (math.lengthsq(travel) < 1e-6f) return;
            travel = math.normalize(travel);
            float3 facing = math.mul(input.RootRotation, new float3(0, 0, 1)) * new float3(1, 0, 1);
            float forward = math.lengthsq(facing) > 1e-6f ? math.saturate(math.dot(travel, math.normalize(facing))) : 0f;
            if (forward <= 0f) return;
            bool stairs = state.StairTread > 0f && state.StairEdgeValid != 0 && state.StairRise > 0f
                && math.abs(math.dot(travel, state.StairUphill)) >= math.SQRT2 * .5f;
            float pitch;
            if (stairs) pitch = math.sign(math.dot(travel, state.StairUphill)) * math.atan(state.StairRise / state.StairTread);
            else
            {
                float3 normal = math.normalizesafe(input.GroundNormal, new float3(0, 1, 0));
                pitch = -math.asin(math.clamp(math.dot(normal, travel), -1f, 1f));
            }
            if (pitch > 0f) lean = s.TerrainLeanFraction * pitch;
            else if (!stairs) lean = math.max(s.TerrainLeanFraction * pitch, -math.radians(s.DownhillLeanMaxDegrees));
            lean *= forward;
            if (stairs && pitch < 0f && s.StairGazeTreads > 0f)
            {
                float eye = .936f * body.Height;
                float distance = s.StairGazeTreads * state.StairTread;
                headPitch = forward * (math.atan((eye + s.StairGazeTreads * state.StairRise) / distance) - math.atan(eye / distance));
            }
        }

        private static void BuildOutput(ref UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input, out UHPAGaitOutput output)
        {
            float elbow = math.radians(math.lerp(s.WalkElbowDegrees, s.RunElbowDegrees,
                math.saturate((state.Froude - s.RunExitFroude) / math.max(.01f, s.RunEnterFroude - s.RunExitFroude))));
            output = new UHPAGaitOutput
            {
                LeftFoot = FootOutput(state.LeftFoot, body.LeftLeg, body, s, input.LeftGroundHit,
                    input.HasTerrainProbeSample != 0 || input.LeftSwingProfile.Valid != 0),
                RightFoot = FootOutput(state.RightFoot, body.RightLeg, body, s, input.RightGroundHit,
                    input.HasTerrainProbeSample != 0 || input.RightSwingProfile.Valid != 0),
                PelvisOffsetInRoot = state.PelvisOffsetInRoot,
                PelvisRotation = state.PelvisRotation,
                TorsoLeanRadians = state.TorsoLeanRadians,
                TorsoCounterYawRadians = state.TorsoCounterYawRadians,
                HeadRotation = math.mul(math.inverse(math.mul(
                    math.mul(quaternion.RotateY(state.TorsoCounterYawRadians), quaternion.RotateX(state.TorsoLeanRadians)),
                    state.PelvisRotation)), quaternion.RotateX(state.HeadPitchRadians)),
                LeftHand = HandOutput(body.LeftArm, body.LeftLeg, -1f, state.LeftArmRadians, elbow, input.LeftHandHeld, MantleEngaged(state) && (state.Mantle.Plan.ReferenceDriven == 0 || state.Mantle.Active != 0) ? default : body.LeftArmClearance, (body.LeftArm.UpperReference.x + body.RightArm.UpperReference.x)*.5f),
                RightHand = HandOutput(body.RightArm, body.RightLeg, 1f, state.RightArmRadians, elbow, input.RightHandHeld, MantleEngaged(state) && (state.Mantle.Plan.ReferenceDriven == 0 || state.Mantle.Active != 0) ? default : body.RightArmClearance, (body.LeftArm.UpperReference.x + body.RightArm.UpperReference.x)*.5f),
                LeftStepCount = state.LeftFoot.StepCount,
                RightStepCount = state.RightFoot.StepCount,
                ResetCount = state.ResetCount,
                NonFiniteInputCount = state.NonFiniteInputCount,
                Mode = state.Mode
            };
            // A swinging foot travels straight from liftoff to landing; during turns that line can
            // pass through the stance leg. Hold it at least half a hip width laterally from the other
            // foot (the same clearance the landing planner enforces), in the root frame.
            // Walking sideways on stairs, the step-to planner may set the feet closer on a shallow tread
            // (GaitFootPlanning.OnTread); held at the half hip width, the joining foot was pushed off its
            // landing for the whole swing and snapped back at touchdown.
            float clearance = .5f * GaitMath.HipWidth(body);
            if (output.LeftFoot.Planted == 0 && output.RightFoot.Planted != 0)
                SeparateSwing(ref output.LeftFoot, output.RightFoot, input.RootPosition, input.RootRotation, -1f,
                    state.LeftFoot.StepToSpacing > 0f ? math.min(clearance, state.LeftFoot.StepToSpacing) : clearance);
            else if (output.RightFoot.Planted == 0 && output.LeftFoot.Planted != 0)
                SeparateSwing(ref output.RightFoot, output.LeftFoot, input.RootPosition, input.RootRotation, 1f,
                    state.RightFoot.StepToSpacing > 0f ? math.min(clearance, state.RightFoot.StepToSpacing) : clearance);
            if (input.Walls.Valid != 0)
            {
                ConstrainWallFoot(ref output.LeftFoot, body.LeftLeg, body, s, input.Walls.Feet);
                ConstrainWallFoot(ref output.RightFoot, body.RightLeg, body, s, input.Walls.Feet);
            }
        }

        private static void ConstrainWallFoot(ref UHPAFootGaitOutput foot, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAWallPlanes walls)
        {
            float3 safe = WallAvoidance.ConstrainSole(foot.Position, foot.Rotation, limb,
                s.FootLengthHeightFraction * body.Height, walls, s.WallFootClearanceFraction * body.MinimumLegReach);
            foot.ContactPosition += safe - foot.Position;
            foot.Position = safe;
        }

        private static void SeparateSwing(ref UHPAFootGaitOutput swing, in UHPAFootGaitOutput stance,
            float3 rootPosition, quaternion rootRotation, float side, float clearance)
        {
            quaternion inverse = math.inverse(rootRotation);
            float swingX = math.rotate(inverse, swing.ContactPosition - rootPosition).x;
            float stanceX = math.rotate(inverse, stance.ContactPosition - rootPosition).x;
            float push = side < 0f ? math.max(0f, swingX - (stanceX - clearance)) : math.max(0f, (stanceX + clearance) - swingX);
            if (push <= 0f) return;
            float3 shift = math.rotate(rootRotation, new float3(side * push, 0f, 0f));
            swing.Position += shift;
            swing.ContactPosition += shift;
        }
    }
}
