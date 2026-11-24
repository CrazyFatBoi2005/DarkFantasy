using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    internal static class RouteClearanceGeometry
    {
        internal const int SampleBudget = 8192;
        private const float PointEpsilon = .0001f;

        internal static bool TrySample(IReadOnlyList<Vector3> points, float spacing, int budget,
            out List<Vector3> samples)
        {
            samples = new List<Vector3>();
            if (points.Count < 2 || budget < 2 || !float.IsFinite(spacing) || spacing <= 0 ||
                !IsFinite(points[0])) return false;

            samples.Add(points[0]);
            for (int i = 1; i < points.Count; i++)
            {
                if (!IsFinite(points[i])) return false;
                var distance = Vector3.Distance(points[i - 1], points[i]);
                if (distance < PointEpsilon) continue;
                float needed = Mathf.Ceil(distance / spacing);
                if (needed > budget - samples.Count) return false;
                int steps = (int)needed;
                for (int step = 1; step <= steps; step++)
                    samples.Add(Vector3.Lerp(points[i - 1], points[i], step / (float)steps));
            }

            return samples.Count >= 2;
        }

        internal static float Grade(Vector3 start, Vector3 end)
        {
            Vector3 delta = end - start;
            float run = new Vector2(delta.x, delta.z).magnitude;
            return Mathf.Atan2(Mathf.Abs(delta.y), run) * Mathf.Rad2Deg;
        }

        internal static float TangentLift(float radius, Vector3 normal)
        {
            // Keep the lower sphere tangent to the supported slope before applying the safety margin.
            return radius * (1 / Mathf.Max(.01f, normal.y) - 1);
        }

        private static bool IsFinite(Vector3 point) =>
            float.IsFinite(point.x) && float.IsFinite(point.y) && float.IsFinite(point.z);
    }
}
