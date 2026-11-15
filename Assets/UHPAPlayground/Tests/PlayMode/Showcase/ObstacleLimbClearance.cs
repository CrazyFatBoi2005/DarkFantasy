#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UHPA.Anatomy;
using UHPA.Gait;
using UHPA.Playground.Showcase;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Playground.Tests.Showcase
{
    /// <summary>Independent evaluated-volume oracle; never used by runtime planning.</summary>
    public static class ObstacleLimbClearance
    {
        public struct Measurement
        {
            public float FootDepth, ShinDepth, ThighDepth, MaximumDepth;
            public string Part, Obstacle;
            public int Side;
        }

        public static BoxCollider[] CourseBoxes(GaitShowcaseLoop body, Transform courseParent)
        {
            var result = new List<BoxCollider>();
            foreach (Transform child in courseParent)
                if (child.name == "Obstacle course · " + body.name || child.name == "Obstacle course · " + body.BodyName)
                    result.AddRange(child.GetComponentsInChildren<BoxCollider>());
            return result.ToArray();
        }

        public static Measurement Measure(GaitShowcaseLoop body, BoxCollider[] obstacles)
        {
            var result = new Measurement();
            for (int side = 0; side < 2; side++)
            {
                var leg = side == 0 ? body.Character.RigData.Body.LeftLeg : body.Character.RigData.Body.RightLeg;
                var foot = body.Rig[side == 0 ? BoneRole.LeftFoot : BoneRole.RightFoot];
                var knee = body.Rig[side == 0 ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg];
                var hip = body.Rig[side == 0 ? BoneRole.LeftUpperLeg : BoneRole.RightUpperLeg];
                Vector3 min = Vector3.one * float.PositiveInfinity, max = Vector3.one * float.NegativeInfinity;
                for (int point = 0; point < 4; point++)
                {
                    var sole = (Vector3)FootClearance.SoleOffset(leg, body.Settings.FootLengthHeightFraction * body.BodyHeight, point);
                    min = Vector3.Min(min, sole); max = Vector3.Max(max, sole);
                }
                // Measured sole footprint extruded to ankle height: a finite shoe volume rather
                // than four floor samples. This is a conservative box, not a skinned-mesh claim.
                max.y = Mathf.Max(0f, max.y);
                Quaternion rotation = foot.rotation * (Quaternion)math.inverse(leg.EndRotationInRoot);
                Vector3 centre = foot.position + rotation * ((min + max) * .5f);
                Vector3 half = (max - min) * .5f;
                foreach (var obstacle in obstacles)
                {
                    if (obstacle == null || !obstacle.enabled) continue;
                    float footDepth = BoxPenetration(centre, half, rotation, obstacle);
                    // Match the existing vault's finite-volume hypotheses; both radii scale with
                    // the measured body height and come from the actual showcase profile.
                    float shinDepth = CapsulePenetration(knee.position, foot.position,
                        body.Settings.VaultShinRadiusFraction * body.BodyHeight, obstacle);
                    float thighDepth = CapsulePenetration(hip.position, knee.position,
                        body.Settings.VaultThighRadiusFraction * body.BodyHeight, obstacle);
                    result.FootDepth = Mathf.Max(result.FootDepth, footDepth);
                    result.ShinDepth = Mathf.Max(result.ShinDepth, shinDepth);
                    result.ThighDepth = Mathf.Max(result.ThighDepth, thighDepth);
                    Record(ref result, footDepth, "foot", obstacle.name, side);
                    Record(ref result, shinDepth, "shin", obstacle.name, side);
                    Record(ref result, thighDepth, "thigh", obstacle.name, side);
                }
            }
            return result;
        }

        private static void Record(ref Measurement result, float depth, string part, string obstacle, int side)
        {
            if (depth <= result.MaximumDepth) return;
            result.MaximumDepth = depth; result.Part = part; result.Obstacle = obstacle; result.Side = side;
        }

        /// <summary>Minimum separating translation on the 15 SAT axes of two oriented boxes.</summary>
        public static float BoxPenetration(Vector3 centre, Vector3 half, Quaternion rotation, BoxCollider box)
        {
            Quaternion inverse = Quaternion.Inverse(box.transform.rotation);
            Vector3 offset = inverse * (centre - box.transform.TransformPoint(box.center));
            Quaternion relative = inverse * rotation;
            Vector3 x = relative * Vector3.right, y = relative * Vector3.up, z = relative * Vector3.forward;
            Vector3 boxHalf = Vector3.Scale(box.size, Abs(box.transform.lossyScale)) * .5f;
            float depth = float.PositiveInfinity;
            for (int axis = 0; axis < 15; axis++)
            {
                Vector3 n;
                if (axis < 3) n = Axis(axis);
                else if (axis < 6) n = axis == 3 ? x : axis == 4 ? y : z;
                else { int k = axis - 6; n = Vector3.Cross(Axis(k / 3), k % 3 == 0 ? x : k % 3 == 1 ? y : z); }
                float length = n.magnitude;
                if (length < 1e-6f) continue;
                n /= length;
                float radius = Vector3.Dot(Abs(n), boxHalf)
                    + half.x * Mathf.Abs(Vector3.Dot(n, x)) + half.y * Mathf.Abs(Vector3.Dot(n, y)) + half.z * Mathf.Abs(Vector3.Dot(n, z));
                float overlap = radius - Mathf.Abs(Vector3.Dot(n, offset));
                if (overlap <= 0f) return 0f;
                depth = Mathf.Min(depth, overlap);
            }
            return depth;
        }

        /// <summary>Radius minus the minimum signed box distance along the complete bone segment.</summary>
        public static float CapsulePenetration(Vector3 a, Vector3 b, float radius, BoxCollider box)
        {
            Quaternion inverse = Quaternion.Inverse(box.transform.rotation);
            Vector3 centre = box.transform.TransformPoint(box.center);
            a = inverse * (a - centre); b = inverse * (b - centre);
            Vector3 half = Vector3.Scale(box.size, Abs(box.transform.lossyScale)) * .5f;
            return Mathf.Max(0f, radius - SegmentBoxDistance(a, b, half));
        }

        /// <summary>Exact piecewise minimization, including an axis passing through the box interior.</summary>
        public static float SegmentBoxDistance(Vector3 a, Vector3 b, Vector3 half)
        {
            Vector3 d = b - a;
            float best = Mathf.Min(BoxDistance(a, half), BoxDistance(b, half));
            // Inside the box the signed distance is the maximum of six affine face distances.
            // Its minimum is at an endpoint or an intersection of two of those affine pieces.
            for (int first = 0; first < 6; first++)
                for (int second = first + 1; second < 6; second++)
                {
                    float signA = first % 2 == 0 ? 1f : -1f, signB = second % 2 == 0 ? 1f : -1f;
                    float va = signA * a[first / 2] - half[first / 2], vb = signB * a[second / 2] - half[second / 2];
                    float slope = signA * d[first / 2] - signB * d[second / 2];
                    if (Mathf.Abs(slope) < 1e-12f) continue;
                    float t = (vb - va) / slope;
                    if (t > 0f && t < 1f) best = Mathf.Min(best, BoxDistance(a + t * d, half));
                }
            if (best <= 0f) return best;
            // Outside, each slab interval has one fixed set of closest faces; squared distance
            // is quadratic there. Solve its stationary point rather than sampling the bone.
            Span<float> cuts = stackalloc float[8];
            int count = 2; cuts[0] = 0f; cuts[1] = 1f;
            for (int axis = 0; axis < 3; axis++)
            {
                if (Mathf.Abs(d[axis]) < 1e-12f) continue;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    float t = (sign * half[axis] - a[axis]) / d[axis];
                    if (t > 0f && t < 1f) cuts[count++] = t;
                }
            }
            for (int i = 1; i < count; i++)
            {
                float value = cuts[i]; int j = i - 1;
                while (j >= 0 && cuts[j] > value) { cuts[j + 1] = cuts[j]; j--; }
                cuts[j + 1] = value;
            }
            for (int i = 1; i < count; i++)
            {
                float lo = cuts[i - 1], hi = cuts[i], mid = .5f * (lo + hi), aa = 0f, ab = 0f;
                for (int axis = 0; axis < 3; axis++)
                {
                    float p = a[axis] + mid * d[axis];
                    if (Mathf.Abs(p) <= half[axis]) continue;
                    float q = a[axis] - Mathf.Sign(p) * half[axis];
                    aa += d[axis] * d[axis]; ab += d[axis] * q;
                }
                float t = aa > 0f ? Mathf.Clamp(-ab / aa, lo, hi) : lo;
                best = Mathf.Min(best, BoxDistance(a + t * d, half));
            }
            return best;
        }

        private static float BoxDistance(Vector3 point, Vector3 half)
        {
            Vector3 q = Abs(point) - half;
            return Vector3.Max(q, Vector3.zero).magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0f);
        }
        private static Vector3 Abs(Vector3 value) => new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
        private static Vector3 Axis(int axis) => axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
    }
}
#endif
