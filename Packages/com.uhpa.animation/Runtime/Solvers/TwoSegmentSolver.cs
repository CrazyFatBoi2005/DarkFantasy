using System;
using UnityEngine;
namespace UHPA.Solvers
{
    public static class TwoSegmentSolver
    {
        public static LimbSolution Solve(in LimbGeometry limb, in LimbTarget target)
        {
            float a = limb.UpperLength, b = limb.LowerLength;
            if (!Finite(a) || !Finite(b) || a <= 0 || b <= 0)
                throw new ArgumentOutOfRangeException(nameof(limb), "Segment lengths must be positive and finite.");
            if (!Finite(target.Position) || !Finite(limb.Root) || !Finite(target.BendDirection))
                throw new ArgumentException("Target and root must be finite.");
            var delta = target.Position - limb.Root;
            float requested = delta.magnitude;
            var forward = requested > 1e-8f ? delta / requested : Vector3.up;
            float minAngle = Mathf.Clamp(limb.FlexionLimits.x, 0, 180), maxAngle = Mathf.Clamp(limb.FlexionLimits.y, minAngle, 180);
            float minimum = Mathf.Sqrt(Mathf.Max(0, a * a + b * b + 2 * a * b * Mathf.Cos(maxAngle * Mathf.Deg2Rad)));
            float maximum = Mathf.Sqrt(Mathf.Max(0, a * a + b * b + 2 * a * b * Mathf.Cos(minAngle * Mathf.Deg2Rad)));
            float distance = Mathf.Clamp(requested, Mathf.Max(minimum, 1e-7f * Mathf.Max(a, b)), maximum);
            var bend = Vector3.ProjectOnPlane(target.BendDirection, forward);
            if (bend.sqrMagnitude < 1e-10f)
                bend = Vector3.ProjectOnPlane(Mathf.Abs(forward.y) < .9f ? Vector3.up : Vector3.forward, forward);
            bend.Normalize();
            float projection = (distance * distance + a * a - b * b) / (2 * distance);
            float altitude = Mathf.Sqrt(Mathf.Max(0, a * a - projection * projection));
            var joint = limb.Root + forward * projection + bend * altitude;
            var end = limb.Root + forward * distance;
            var frame = limb.Frame;
            var upper = Quaternion.FromToRotation(frame.UpperRotation * frame.UpperAxis, joint - limb.Root) * frame.UpperRotation;
            var lower = Quaternion.FromToRotation(frame.LowerRotation * frame.LowerAxis, end - joint) * frame.LowerRotation;
            float error = Vector3.Distance(end, target.Position);
            return new LimbSolution(limb.Root, joint, end, upper, lower, target.Rotation, error, error > 1e-5f * Mathf.Max(a, b));
        }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
    }
}
