using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Exact sagittal distance to a measured obstacle span. Lateral extent is infinite
    /// because the batched span does not measure side faces.</summary>
    public static class ObstacleSpanGeometry
    {
        /// <summary>Distance from the complete segment to [near,far] x [floor,top].
        /// Nonfinite or malformed spans return zero, conservatively refusing clearance.</summary>
        public static float SegmentDistance(float3 a, float3 b, in UHPAObstacleSpan span)
        {
            if (!math.all(math.isfinite(a)) || !math.all(math.isfinite(b))
                || !math.all(math.isfinite(span.Near)) || !math.all(math.isfinite(span.Far))
                || !math.isfinite(span.Height) || span.Height < 0f) return 0f;
            float2 chord = span.Far.xz - span.Near.xz;
            float depth = SafeLength(chord);
            if (!math.isfinite(depth)) return 0f;
            // A zero-depth span still describes a vertical rectangle edge. World-forward is a
            // deterministic orientation when no horizontal direction can be measured.
            float2 direction = depth > 0f ? chord / depth : new float2(0f, 1f);
            float2 p = new float2(math.dot(a.xz - span.Near.xz, direction), a.y - span.Near.y);
            float2 q = new float2(math.dot(b.xz - span.Near.xz, direction), b.y - span.Near.y);
            float2 maximum = new float2(depth, span.Height);
            if (!math.all(math.isfinite(p)) || !math.all(math.isfinite(q))) return 0f;
            float2 delta = q - p;
            if (!math.all(math.isfinite(delta))) return 0f;
            float enter = 0f, exit = 1f;
            if (ClipAxis(p.x, delta.x, maximum.x, ref enter, ref exit)
                && ClipAxis(p.y, delta.y, maximum.y, ref enter, ref exit)) return 0f;
            // Disjoint convex line segments attain their minimum at a vertex against an edge.
            // Rectangle edges are covered by endpoint-to-box and corner-to-segment distances.
            float distance = math.min(PointRectangleDistance(p, maximum), PointRectangleDistance(q, maximum));
            for (int corner = 0; corner < 4; corner++)
            {
                float2 point = new float2((corner & 1) == 0 ? 0f : maximum.x,
                    (corner & 2) == 0 ? 0f : maximum.y);
                distance = math.min(distance, PointSegmentDistance(point, p, q));
            }
            return math.isfinite(distance) ? distance : 0f;
        }

        private static bool ClipAxis(float point, float delta, float maximum, ref float enter, ref float exit)
        {
            if (delta == 0f) return point >= 0f && point <= maximum;
            float a = -point / delta, b = (maximum - point) / delta;
            enter = math.max(enter, math.min(a, b));
            exit = math.min(exit, math.max(a, b));
            return enter <= exit;
        }

        private static float PointRectangleDistance(float2 point, float2 maximum)
            => SafeLength(math.max(math.max(-point, point - maximum), float2.zero));

        private static float PointSegmentDistance(float2 point, float2 a, float2 b)
        {
            float2 delta = b - a;
            float scale = math.cmax(math.abs(delta));
            if (scale == 0f) return SafeLength(point - a);
            float2 axis = delta / scale;
            float progress = math.saturate(math.dot((point - a) / scale, axis) / math.lengthsq(axis));
            return SafeLength(point - math.lerp(a, b, progress));
        }

        private static float SafeLength(float2 value)
        {
            float scale = math.cmax(math.abs(value));
            return scale == 0f ? 0f : scale * math.length(value / scale);
        }
    }
}
