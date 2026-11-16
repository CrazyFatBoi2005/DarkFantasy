using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Hints
{
    /// <summary>Box tests used by the barrier (server correction, client collider timing). Pure math, no physics scene needed.</summary>
    public static class HintBarrierMath
    {
        /// <summary>Inverse of a unit rotation (its conjugate). Pure managed math, so it also runs outside the engine.</summary>
        private static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);

        /// <summary>Is the world point inside the oriented box (grown by <paramref name="inflate"/> on every side)?</summary>
        public static bool Contains(Vector3 center, Quaternion rotation, Vector3 halfExtents, Vector3 point, float inflate = 0f)
        {
            Vector3 l = Inverse(rotation) * (point - center);
            return Mathf.Abs(l.x) <= halfExtents.x + inflate && Mathf.Abs(l.y) <= halfExtents.y + inflate && Mathf.Abs(l.z) <= halfExtents.z + inflate;
        }

        /// <summary>
        /// Does the straight move from a to b touch the box? Catches fast moves that jump over a thin box between two samples.
        /// </summary>
        public static bool SegmentTouches(Vector3 center, Quaternion rotation, Vector3 halfExtents, Vector3 a, Vector3 b, float inflate = 0f)
        {
            var inv = Inverse(rotation);
            Vector3 p = inv * (a - center), q = inv * (b - center), d = q - p;
            Vector3 h = halfExtents + Vector3.one * inflate;
            float t0 = 0f, t1 = 1f;
            for (int i = 0; i < 3; i++)
            {
                float pi = p[i], di = d[i], hi = h[i];
                if (Mathf.Abs(di) < 1e-7f) { if (Mathf.Abs(pi) > hi) return false; continue; }
                float u = (-hi - pi) / di, v = (hi - pi) / di;
                if (u > v) { float s = u; u = v; v = s; }
                t0 = Mathf.Max(t0, u); t1 = Mathf.Min(t1, v);
                if (t0 > t1) return false;
            }
            return true;
        }

        /// <summary>
        /// Server decision for one held player. Returns true when the player must be put back: the new position is inside the box,
        /// or the move from the last safe position crossed it. A player who started inside the box (a barrier raised around them)
        /// is exempt until they have been outside once: <paramref name="wasSafe"/> is false for them.
        /// </summary>
        public static bool MustCorrect(Vector3 center, Quaternion rotation, Vector3 halfExtents, Vector3 lastSafe, bool wasSafe, Vector3 now, float inflate = 0f)
        {
            if (!wasSafe) return false;
            return Contains(center, rotation, halfExtents, now, inflate) || SegmentTouches(center, rotation, halfExtents, lastSafe, now, inflate);
        }
    }

    /// <summary>
    /// A smooth path through authored waypoints, resampled by distance. The raven follows these paths; there is no free flight.
    /// </summary>
    public sealed class HintPath
    {
        private readonly Vector3[] points;
        private readonly float[] cumulative;
        public float Length { get; }
        public int PointCount => points.Length;
        public Vector3 Start => points[0];
        public Vector3 End => points[points.Length - 1];
        public Vector3 Point(int index) => points[index];

        private HintPath(Vector3[] pts)
        {
            points = pts; cumulative = new float[pts.Length];
            for (int i = 1; i < pts.Length; i++) cumulative[i] = cumulative[i - 1] + Vector3.Distance(pts[i - 1], pts[i]);
            Length = cumulative[pts.Length - 1];
        }

        public static HintPath FromWaypoints(IList<Vector3> waypoints, float resolution = .2f, bool smooth = true)
        {
            if (waypoints == null || waypoints.Count == 0) throw new ArgumentException("A path needs at least one waypoint.");
            if (waypoints.Count == 1) return new HintPath(new[] { waypoints[0], waypoints[0] });
            resolution = Mathf.Max(.02f, resolution);
            var result = new List<Vector3> { waypoints[0] };
            for (int i = 0; i < waypoints.Count - 1; i++)
            {
                Vector3 p0 = waypoints[Mathf.Max(i - 1, 0)], p1 = waypoints[i], p2 = waypoints[i + 1], p3 = waypoints[Mathf.Min(i + 2, waypoints.Count - 1)];
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(p1, p2) / resolution));
                for (int s = 1; s <= steps; s++)
                {
                    float t = (float)s / steps;
                    result.Add(smooth ? CatmullRom(p0, p1, p2, p3, t) : Vector3.Lerp(p1, p2, t));
                }
            }
            return new HintPath(result.ToArray());
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return .5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        /// <summary>Position after travelling <paramref name="distance"/> metres from the start (clamped). Tangent is the direction of travel.</summary>
        public Vector3 Sample(float distance, out Vector3 tangent)
        {
            distance = Mathf.Clamp(distance, 0f, Length);
            int lo = 0, hi = cumulative.Length - 1;
            while (hi - lo > 1) { int mid = (lo + hi) >> 1; if (cumulative[mid] <= distance) lo = mid; else hi = mid; }
            float seg = cumulative[hi] - cumulative[lo];
            float f = seg > 1e-6f ? (distance - cumulative[lo]) / seg : 0f;
            tangent = (points[hi] - points[lo]);
            if (tangent.sqrMagnitude < 1e-10f) tangent = lo > 0 ? points[lo] - points[lo - 1] : Vector3.forward;
            tangent.Normalize();
            return Vector3.Lerp(points[lo], points[hi], f);
        }

        /// <summary>
        /// Sphere-sweeps the whole path against geometry (triggers ignored) and returns the first blocked distance, or -1 if clear.
        /// Used by the route validator so authored paths are proven free of walls before they ship.
        /// </summary>
        public float FirstBlockedDistance(float radius, int layerMask = ~0)
        {
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 d = points[i] - points[i - 1]; float len = d.magnitude;
                if (len < 1e-5f) continue;
                if (Physics.CheckSphere(points[i - 1], radius, layerMask, QueryTriggerInteraction.Ignore)) return cumulative[i - 1];
                if (Physics.SphereCast(points[i - 1], radius, d / len, out _, len, layerMask, QueryTriggerInteraction.Ignore)) return cumulative[i - 1];
            }
            return Physics.CheckSphere(points[points.Length - 1], radius, layerMask, QueryTriggerInteraction.Ignore) ? Length : -1f;
        }
    }
}
