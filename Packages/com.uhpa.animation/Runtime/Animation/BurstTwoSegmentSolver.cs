using Unity.Mathematics;

namespace UHPA.Animation
{
    public struct BurstLimbGeometry
    {
        public float3 Root;
        public float UpperLength, LowerLength;
        public quaternion UpperRotation, LowerRotation;
        public float3 UpperAxis, LowerAxis;
        public float2 FlexionLimitsRadians;
    }

    public struct BurstLimbTarget
    {
        public float3 Position, BendDirection;
        public quaternion Rotation;
    }

    public struct BurstLimbSolution
    {
        public float3 Root, Joint, End;
        public quaternion UpperRotation, LowerRotation, EndRotation;
        public float Error;
        public bool Unreachable, Valid;
    }

    // Not [BurstCompile]: Burst-compiled static entry points cannot return structs (BC1064).
    // The solver is plain Burst-compatible code that compiles inside the calling job.
    public static class BurstTwoSegmentSolver
    {
        public static BurstLimbSolution Solve(in BurstLimbGeometry limb, in BurstLimbTarget target)
        {
            float a = limb.UpperLength;
            float b = limb.LowerLength;
            if (!math.isfinite(a) || !math.isfinite(b) || a <= 0 || b <= 0
                || !Finite(limb.Root) || !Finite(target.Position) || !Finite(target.BendDirection)
                || !Finite(limb.UpperAxis) || !Finite(limb.LowerAxis)
                || !Finite(limb.UpperRotation) || !Finite(limb.LowerRotation)
                || !Finite(target.Rotation) || !math.all(math.isfinite(limb.FlexionLimitsRadians)))
                return default;

            // Share the managed oracle's pure vector primitives at this cancellation-sensitive boundary.
            // A nearly parallel hint can amplify an ulp in the forward direction into millimetres at the joint.
            UnityEngine.Vector3 delta = (UnityEngine.Vector3)target.Position - (UnityEngine.Vector3)limb.Root;
            float requested = delta.magnitude;
            var direction = requested > 1e-8f ? delta / requested : UnityEngine.Vector3.up;
            float3 forward = direction;
            float minAngle = math.clamp(limb.FlexionLimitsRadians.x, 0, math.PI);
            float maxAngle = math.clamp(limb.FlexionLimitsRadians.y, minAngle, math.PI);
            float minimum = math.sqrt(math.max(0, a * a + b * b + 2 * a * b * math.cos(maxAngle)));
            float maximum = math.sqrt(math.max(0, a * a + b * b + 2 * a * b * math.cos(minAngle)));
            // Unity's Clamp tests the lower bound first, including the fully folded zero-distance case.
            float lowerBound = math.max(minimum, 1e-7f * math.max(a, b));
            float distance = requested < lowerBound ? lowerBound : requested > maximum ? maximum : requested;
            float3 bend = ResolveBend(target.BendDirection, direction);
            float projection = (distance * distance + a * a - b * b) / (2 * distance);
            float altitude = math.sqrt(math.max(0, a * a - projection * projection));
            float3 joint = AddUnity(AddUnity(limb.Root, ScaleUnity(forward, projection)), ScaleUnity(bend, altitude));
            float3 end = AddUnity(limb.Root, ScaleUnity(forward, distance));
            quaternion upper = math.mul(FromToRotation(math.rotate(limb.UpperRotation, limb.UpperAxis), joint - limb.Root), limb.UpperRotation);
            quaternion lower = math.mul(FromToRotation(math.rotate(limb.LowerRotation, limb.LowerAxis), end - joint), limb.LowerRotation);
            float error = MagnitudeUnity(SubtractUnity(end, target.Position));
            return new BurstLimbSolution
            {
                Root = limb.Root, Joint = joint, End = end,
                UpperRotation = upper, LowerRotation = lower, EndRotation = target.Rotation,
                Error = error, Unreachable = error > 1e-5f * math.max(a, b),
                Valid = Finite(joint) && Finite(end) && Finite(upper) && Finite(lower) && math.isfinite(error)
            };
        }

        public static quaternion FromToRotation(float3 from, float3 to)
        {
            float fromLength = MagnitudeUnity(from);
            float toLength = MagnitudeUnity(to);
            if (!math.isfinite(fromLength) || !math.isfinite(toLength) || fromLength < 1e-15f || toLength < 1e-15f)
                return quaternion.identity;
            from = DivideUnity(from, fromLength);
            to = DivideUnity(to, toLength);
            float dot = math.clamp(math.dot(from, to), -1, 1);
            float3 cross = math.cross(from, to);
            if (math.lengthsq(cross) < 1e-12f)
            {
                if (dot >= 0)
                    return quaternion.identity;
                // A half turn has no unique axis. Pick a stable orthogonal one, as Unity does.
                float3 axis = math.abs(from.z) > .70710678f
                    ? new float3(0, -from.z, from.y)
                    : new float3(-from.y, from.x, 0);
                return new quaternion(new float4(math.normalize(axis), 0));
            }
            // atan2 keeps near-antiparallel vectors well conditioned (1 + dot loses precision).
            return quaternion.AxisAngle(math.normalize(cross), math.atan2(math.length(cross), dot));
        }

        private static float3 ResolveBend(float3 hint, UnityEngine.Vector3 direction)
        {
            var hintVector = (UnityEngine.Vector3)hint;
            var projected = UnityEngine.Vector3.ProjectOnPlane(hintVector, direction);
            // A hint within ~0.06 degrees of the reach direction leaves a residue dominated by rounding error;
            // normalizing it yields a bend that is not perpendicular to the limb and stretches the segments.
            // Treat it like the managed solver's zero-hint case (bend plane undefined) and use the fallback axis.
            // Deliberate deviation from TwoSegmentSolver, which keeps the ill-conditioned residue.
            if (projected.sqrMagnitude < 1e-10f || projected.sqrMagnitude < 1e-6f * hintVector.sqrMagnitude)
                projected = UnityEngine.Vector3.ProjectOnPlane(
                    UnityEngine.Mathf.Abs(direction.y) < .9f ? UnityEngine.Vector3.up : UnityEngine.Vector3.forward,
                    direction);
            projected.Normalize();
            // Re-orthogonalize once so rounding can never tilt the bend out of the plane normal to the reach.
            projected -= direction * UnityEngine.Vector3.Dot(projected, direction);
            projected.Normalize();
            return projected;
        }

        private static float DotUnity(float3 left, float3 right) =>
            (left.x * right.x + left.y * right.y) + left.z * right.z;
        private static float MagnitudeUnity(float3 value) => (float)math.sqrt((double)DotUnity(value, value));
        private static float3 DivideUnity(float3 value, float divisor) =>
            new float3(value.x / divisor, value.y / divisor, value.z / divisor);
        private static float3 ScaleUnity(float3 value, float scale) =>
            new float3(value.x * scale, value.y * scale, value.z * scale);
        private static float3 AddUnity(float3 left, float3 right) =>
            new float3(left.x + right.x, left.y + right.y, left.z + right.z);
        private static float3 SubtractUnity(float3 left, float3 right) =>
            new float3(left.x - right.x, left.y - right.y, left.z - right.z);

        public static bool Finite(float3 value) => math.all(math.isfinite(value));
        public static bool Finite(quaternion value) => math.all(math.isfinite(value.value)) && math.lengthsq(value.value) > 1e-12f;
    }
}
