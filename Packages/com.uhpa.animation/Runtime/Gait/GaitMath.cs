using Unity.Mathematics;
using UHPA.Baked;

namespace UHPA.Gait
{
    /// <summary>Pure rules shared by the scheduler and numerical acceptance tests.</summary>
    public static class GaitMath
    {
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
        // Frequency remains bounded telemetry; distance, not that bound, advances the moving cycle.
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
        {
            float heel = math.radians(running ? s.RunHeelDegrees : s.WalkHeelDegrees);
            float toe = math.radians(running ? s.RunToeDegrees : s.WalkToeDegrees);
            pivot = UHPAFootPivot.Ankle;
            if (!planted) return math.lerp(-toe, heel, SmootherStep(u));
            float t = math.saturate(phase / duty);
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

        internal static float HipWidth(in UHPABodyData body)
            => math.max(1e-4f, math.distance(body.LeftLeg.UpperReference, body.RightLeg.UpperReference));
    }
}
