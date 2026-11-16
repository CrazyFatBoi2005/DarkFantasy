using Unity.Mathematics;
using UHPA.Baked;

namespace UHPA.Gait
{
    /// <summary>Pure rules shared by the scheduler and numerical acceptance tests.</summary>
    public static class GaitMath
    {
        public const float MinimumWalkingArmDegrees = 6f;

        // Deviation from spec §10: very low-Fr walking still needs a visible free-arm swing.
        public static float ArmAmplitudeRadians(UHPAGaitMode mode, float froude, in UHPAGaitSettings s)
            => ArmAmplitudeRadians(mode, froude, mode == UHPAGaitMode.Run ? 1f : 0f, s);

        /// <summary>Walking and running arm swing blended by <see cref="RunningWeight"/>, so a mode switch
        /// cannot step the amplitude.</summary>
        public static float ArmAmplitudeRadians(UHPAGaitMode mode, float froude, float running, in UHPAGaitSettings s)
        {
            if (mode == UHPAGaitMode.Idle || froude <= 0f) return 0f;
            float walking = math.max(MinimumWalkingArmDegrees, s.WalkArmDegrees * math.saturate(froude / s.ArmFroude));
            return math.radians(math.lerp(walking, s.RunArmDegrees, running));
        }

        /// <summary>Half the heel-to-toe sole length (calibrated sole points, else the body-height fallback).</summary>
        public static float FootHalfLength(in UHPALimbData limb, in UHPAGaitSettings s, in UHPABodyData body)
            => limb.SolePointsPresent != 0 ? .5f * math.length(limb.SoleToeOffsetInRoot - limb.SoleHeelOffsetInRoot)
                : .5f * s.FootLengthHeightFraction * body.Height;

        /// <summary>
        /// Body yaw per step when turning on the spot: healthy young adults turn 180 deg in 2-3 steps
        /// (median 2 for direct, 3 for pivot/step turns; Southampton turning study), i.e. 180/2.5.
        /// </summary>
        public const float TurnStepRadians = math.PI / 2.5f;

        /// <summary>
        /// Gait phase advance (cycles) for a root displacement and yaw. A cycle is two steps. The larger
        /// demand wins: travel (with the hip arc of the yaw) or turning at TurnStepRadians per step. The
        /// hip arc alone gave ~1 step per 180 deg on the spot, so the legs twisted and crossed; adding the
        /// turn term on top would have sped up cadence on walked curves.
        /// </summary>
        public static float PhaseAdvance(float distance, float turn, in UHPABodyData body, float stride)
        {
            stride = math.max(stride, 1e-4f);
            return math.max((distance + turn * HipWidth(body) * .5f) / stride, turn * .5f / TurnStepRadians);
        }

        /// <summary>
        /// 0 walking, 1 running. Duty factor 0.5 is the walk/run boundary (double support vanishes) and the
        /// profile's slow-run duty is full running. Duty eases continuously across mode switches, and
        /// SmootherStep keeps the blended quantities' rates continuous.
        /// </summary>
        public static float RunningWeight(float duty, in UHPAGaitSettings s)
            => SmootherStep((.5f - duty) / (.5f - s.RunDutySlow));

        /// <summary>
        /// 0 at the fastest walk duty, 1 at slow-run duty: the whole duty progression of a walk/run switch.
        /// Arm swing has no flight constraint, so it changes over the full switch (about one step, as in
        /// humans) instead of the narrower double-support band that the pelvis model needs.
        /// </summary>
        public static float ArmRunningWeight(float duty, in UHPAGaitSettings s)
            => SmootherStep((s.WalkDutyFast - duty) / math.max(1e-3f, s.WalkDutyFast - s.RunDutySlow));

        // Ground samples are world points, while contact references can be far from the visual origin.
        public static float GroundHeightInRoot(in UHPABodyData body, in UHPAGaitInput input)
        {
            float3 reference = (body.LeftLeg.ContactReference + body.RightLeg.ContactReference) * .5f;
            float3 up = math.mul(input.RootRotation, new float3(0, 1, 0));
            return math.dot(input.GroundPoint - input.RootPosition - math.mul(input.RootRotation, reference), up);
        }

        public static float MaximumReachableStride(in UHPABodyData body, in UHPAGaitSettings s,
            float duty, float froude)
        {
            float sway = s.LateralSwayWidthFraction * HipWidth(body)
                * (1f - math.saturate(froude / s.SwayFroude));
            float left = StanceTravel(body.LeftLeg, body, s, sway);
            float right = StanceTravel(body.RightLeg, body, s, sway);
            return math.max(.05f * body.MinimumLegReach, 2f * math.min(left, right) / math.max(duty, .01f));
        }

        private static float StanceTravel(in UHPALimbData leg, in UHPABodyData body,
            in UHPAGaitSettings s, float sway)
        {
            float reach = body.MinimumLegReach * s.LegExtensionLimit;
            float hipMotion = math.length(leg.UpperReference - body.HipsReference)
                * math.sin(math.radians(s.PelvisYawDegrees + s.PelvisListDegrees));
            float vertical = math.max(0f, leg.UpperReference.y - leg.EndReference.y
                - s.MaxPelvisDropFraction * body.MinimumLegReach + hipMotion);
            float horizontal = math.sqrt(math.max(0f, reach * reach - vertical * vertical));
            float neutral = math.length((leg.EndReference - leg.UpperReference).xz);
            // Leave room for rolling ankles and hip motion; cadence absorbs the shorter stance span.
            return .9f * math.max(0f, horizontal - neutral - hipMotion - sway);
        }

        public static float SmootherStep(float u)
        {
            u = math.saturate(u);
            return u * u * u * (u * (u * 6f - 15f) + 10f);
        }

        // spec §7: gamma places the sine peak at the requested early swing fraction.
        public static float SwingLift(float u, float peak)
        {
            u = math.saturate(u);
            if (u <= 0f || u >= 1f) return 0f;
            float gamma = math.log(.5f) / math.log(peak);
            float sine = math.sin(math.PI * math.pow(u, gamma));
            return sine * sine;
        }

        public static float3 SwingPoint(float3 start, float3 target, float3 startNormal,
            float3 endNormal, float u, float height, float peak)
        {
            float blend = SmootherStep(u);
            float3 normal = math.normalizesafe(math.lerp(startNormal, endNormal, blend), startNormal);
            return math.lerp(start, target, blend) + normal * (height * SwingLift(u, peak));
        }

        // spec §3: geometric stride bounds take priority if cadence and stride cannot both fit.
        // This is nominal cadence; the scheduler can exceed its cap when body reach requires shorter strides.
        // Distance, not that bound, advances the moving cycle.
        public static void StrideAndFrequency(float speed, float froude, float legLength,
            bool running, float3 velocityInRoot, in UHPAGaitSettings s, out float stride, out float frequency)
        {
            float minStride = (running ? s.RunStrideMinFraction : s.WalkStrideMinFraction) * legLength;
            float maxStride = (running ? s.RunStrideMaxFraction : s.WalkStrideMaxFraction) * legLength;
            float minHz = running ? s.RunFrequencyMin : s.WalkFrequencyMin;
            float maxHz = running ? s.RunFrequencyMax : s.WalkFrequencyMax;
            stride = math.clamp(s.StrideCoefficient * math.pow(math.max(0f, froude), s.StrideExponent)
                * legLength, minStride, maxStride);
            frequency = math.clamp(speed / stride, minHz, maxHz);
            stride = math.clamp(speed / frequency, minStride, maxStride);
            if (velocityInRoot.z < -math.abs(velocityInRoot.x)) stride *= s.BackwardStrideFactor;
            if (math.abs(velocityInRoot.x) > math.abs(velocityInRoot.z))
                stride = math.min(stride, s.SidewaysStrideMaxFraction * legLength);
            frequency = math.clamp(speed / stride, minHz, maxHz);
        }

        // spec §5
        public static float Duty(float froude, bool running, in UHPAGaitSettings s)
        {
            return running
                ? math.lerp(s.RunDutySlow, s.RunDutyFast,
                    math.saturate((froude - s.RunDutyFroudeStart) / s.RunDutyFroudeRange))
                : math.lerp(s.WalkDutySlow, s.WalkDutyFast, math.saturate(froude / s.WalkDutyFroude));
        }

        // spec §8; positive toe-up is negative rotation about the root's right tangent.
        public static float Roll(float phase, float duty, bool planted, float u,
            bool running, in UHPAGaitSettings s, out UHPAFootPivot pivot)
            => Roll(phase, duty, planted, u, running, 0f, s, out pivot);

        /// <summary>
        /// Foot roll with a backward-walking weight (<see cref="BackwardWeight"/>). Backward walking is close to
        /// forward walking reversed in time (Winter, Pluck &amp; Yang 1989, J Mot Behav 21:291): the toes touch
        /// down first and the heel lifts off last (toe contact to heel off). The backward roll is therefore the
        /// forward one at reversed stance and swing progress: touchdown on the forefoot with the heel raised by
        /// the toe-off angle, the heel lowering early in stance, the toes lifting about the heel at its end.
        /// Walking backward the foot is behind the hip at touchdown, where the shin leans furthest over the
        /// foot; a heel strike (toes up) there added its angle to the dorsiflexion peak (51 deg down a 20 deg
        /// slope, limit 40). The magnitudes are the forward ones (hypothesis, no backward data used).
        /// </summary>
        public static float Roll(float phase, float duty, bool planted, float u,
            bool running, float backward, in UHPAGaitSettings s, out UHPAFootPivot pivot)
        {
            float t = planted ? math.saturate(phase / duty) : math.saturate(u);
            float forward = ForwardRoll(t, planted, running, s, out pivot);
            if (backward <= 0f) return forward;
            float reversed = ForwardRoll(1f - t, planted, running, s, out var reversedPivot);
            if (backward >= 1f) pivot = reversedPivot;
            else pivot = UHPAFootPivot.Ankle;
            return math.lerp(forward, reversed, backward);
        }

        private static float ForwardRoll(float t, bool planted, bool running, in UHPAGaitSettings s, out UHPAFootPivot pivot)
        {
            float heel = math.radians(running ? s.RunHeelDegrees : s.WalkHeelDegrees);
            float toe = math.radians(running ? s.RunToeDegrees : s.WalkToeDegrees);
            pivot = UHPAFootPivot.Ankle;
            if (!planted) return math.lerp(-toe, heel, SmootherStep(t));
            if (t < s.HeelRollEnd)
            {
                pivot = UHPAFootPivot.Heel;
                return heel * (1f - SmootherStep(t / s.HeelRollEnd));
            }
            if (t > s.ToeRollStart)
            {
                pivot = UHPAFootPivot.Toe;
                return -toe * SmootherStep((t - s.ToeRollStart) / (1f - s.ToeRollStart));
            }
            return 0f;
        }

        /// <summary>Roll at touchdown: the heel strike walking forward, the forefoot contact (heel raised by
        /// the toe-off angle) walking backward, blended by the backward weight.</summary>
        internal static float TouchdownRoll(bool running, float backward, in UHPAGaitSettings s)
            => math.lerp(math.radians(running ? s.RunHeelDegrees : s.WalkHeelDegrees),
                -math.radians(running ? s.RunToeDegrees : s.WalkToeDegrees), math.saturate(backward));

        /// <summary>Pivot of a roll angle: toes up turn about the heel, heel up about the toes.</summary>
        internal static UHPAFootPivot RollPivot(float roll)
            => roll > 1e-7f ? UHPAFootPivot.Heel : roll < -1e-7f ? UHPAFootPivot.Toe : UHPAFootPivot.Ankle;

        /// <summary>
        /// 0 walking forward or sideways, 1 walking straight backward: travel more than 120 deg from the
        /// facing fades in to fully backward at 180 deg (smooth, so a diagonal course does not chatter
        /// between the two roll patterns).
        /// </summary>
        internal static float BackwardWeight(float3 velocity, quaternion rootRotation, float3 up)
        {
            float3 travel = Planar(velocity, up);
            float3 facing = Planar(math.mul(rootRotation, new float3(0, 0, 1)), up);
            if (math.lengthsq(travel) < 1e-8f || math.lengthsq(facing) < 1e-8f) return 0f;
            float c = math.dot(math.normalize(travel), math.normalize(facing));
            return SmootherStep((-c - .5f) / .5f);
        }

        /// <summary>
        /// Ankle dorsiflexion (radians, shin tilted over the foot; negative = plantar flexion) for a
        /// two-segment leg solved in its bend plane like the animation IK. Zero is the anatomical neutral:
        /// shin perpendicular to the flat sole (the foot's flat orientation is EndRotationInRoot, as for foot
        /// placement), not the bind pose, which may stand with bent ankles. All inputs in root space: hip
        /// (thigh root), ankle and the foot bone rotation.
        /// </summary>
        public static float AnkleDorsiflexion(in UHPALimbData leg, float3 hip, float3 ankle, quaternion footRotation)
            => AnkleDorsiflexion(leg, hip, ankle, footRotation, leg.BendDirectionInRoot);

        /// <summary>Same ankle measurement with an explicit bend hint, for a posed knee hinge.</summary>
        public static float AnkleDorsiflexion(in UHPALimbData leg, float3 hip, float3 ankle, quaternion footRotation, float3 bendHint)
        {
            float a = leg.UpperLength, b = leg.LowerLength;
            float3 toAnkle = ankle - hip;
            float distance = math.clamp(math.length(toAnkle), math.abs(a - b) + 1e-5f, a + b - 1e-5f);
            float3 axis = math.normalizesafe(toAnkle, new float3(0, -1, 0));
            float3 bend = bendHint - axis * math.dot(bendHint, axis);
            bend = math.normalizesafe(bend, new float3(0, 0, 1));
            float along = (a * a - b * b + distance * distance) / (2f * distance);
            float3 knee = hip + axis * along + bend * math.sqrt(math.max(0f, a * a - along * along));
            float3 shin = math.mul(math.inverse(footRotation), math.normalizesafe(knee - ankle));
            float3 bindShin = math.mul(math.inverse(leg.EndRotationInRoot), new float3(0, 1, 0));
            float3 lateral = math.mul(math.inverse(leg.EndRotationInRoot), new float3(1, 0, 0));
            float3 from = math.normalizesafe(bindShin - lateral * math.dot(bindShin, lateral));
            float3 to = math.normalizesafe(shin - lateral * math.dot(shin, lateral));
            return math.atan2(math.dot(math.cross(from, to), lateral), math.dot(from, to));
        }

        internal static float Response(float dt, float tau) => 1f - math.exp(-dt / tau);
        internal static float3 Project(float3 point, float3 planePoint, float3 normal)
            => point - normal * math.dot(point - planePoint, normal);
        internal static float3 Planar(float3 vector, float3 normal) => vector - normal * math.dot(vector, normal);
        internal static quaternion Unit(quaternion q) => math.normalize(q);
        internal static bool Finite(float3 v) => math.all(math.isfinite(v));
        internal static bool ValidRotation(quaternion q)
            => math.all(math.isfinite(q.value)) && math.lengthsq(q.value) > 1e-12f && math.isfinite(math.lengthsq(q.value));

        internal static float SignedYaw(quaternion from, quaternion to, float3 normal)
        {
            float3 a = math.normalizesafe(Planar(math.mul(from, new float3(0, 0, 1)), normal));
            float3 b = math.normalizesafe(Planar(math.mul(to, new float3(0, 0, 1)), normal));
            return math.atan2(math.dot(normal, math.cross(a, b)), math.dot(a, b));
        }

        internal static quaternion SurfaceRotation(quaternion root, quaternion end, float3 normal)
        {
            float3 forward = math.normalizesafe(Planar(math.mul(root, new float3(0, 0, 1)), normal),
                math.normalizesafe(math.cross(new float3(1, 0, 0), normal), new float3(0, 0, 1)));
            return math.mul(quaternion.LookRotationSafe(forward, normal), end);
        }

        /// <summary>
        /// Planted foot orientation on a surface (terrain §4): the foot follows the surface normal, but its
        /// side tilt is limited to the normal inversion/eversion range (AAOS: 35/15 deg). Beyond it the foot
        /// stays tilted at the limit and rests on its uphill edge (the clearance lift keeps every sole point
        /// on the surface). The side comes from the leg's root-space position (left leg at -x).
        /// </summary>
        internal static quaternion FootRotation(quaternion root, in UHPALimbData limb, float3 normal, in UHPAGaitSettings s)
        {
            float3 up = math.mul(root, new float3(0, 1, 0));
            float3 right = math.mul(root, new float3(1, 0, 0));
            float3 forward = math.mul(root, new float3(0, 0, 1));
            float a = math.dot(normal, up), b = math.dot(normal, right), c = math.dot(normal, forward);
            float tilt = math.atan2(b, a);
            // Normal leaning +x: the surface drops to +x. For the left foot that lowers the inner edge
            // (eversion); for the right foot the outer edge (inversion).
            bool left = limb.UpperReference.x < 0f;
            float inversion = math.radians(s.AnkleInversionDegrees), eversion = math.radians(s.AnkleEversionDegrees);
            float limited = left ? math.clamp(tilt, -inversion, eversion) : math.clamp(tilt, -eversion, inversion);
            if (limited != tilt)
            {
                float r = math.sqrt(a * a + b * b);
                normal = math.normalize(up * (r * math.cos(limited)) + right * (r * math.sin(limited)) + forward * c);
            }
            return SurfaceRotation(root, limb.EndRotationInRoot, normal);
        }

        internal static float HipWidth(in UHPABodyData body)
            => math.max(1e-4f, math.distance(body.LeftLeg.UpperReference, body.RightLeg.UpperReference));
    }
}
