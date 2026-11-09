using Unity.Collections;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Instance-owned arc-length table for one accepted swing. Only geometry changes rebuild it;
    /// advancing time samples the same curve. No allocation, candidate search or physics read.</summary>
    public struct UHPAObstacleSwingCurve
    {
        private FixedList128Bytes<float> distances;
        private float3 start, end, nearPoint, farPoint;
        private float height, leading, trailing, clearance, length, verticalStart, verticalEnd;
        private float4 sections;
        public int Revision { get; private set; }

        public float2 Evaluate(in UHPAObstacleSpan obstacle, float3 from, float3 to,
            float front, float back, float margin, float progress, out byte prelift)
        {
            if (obstacle.Valid == 0) { prelift = 0; return new float2(GaitMath.SmootherStep(progress), 0f); }
            if (distances.Length == 0 || math.any(start != from) || math.any(end != to)
                || math.any(nearPoint != obstacle.Near) || math.any(farPoint != obstacle.Far)
                || height != obstacle.Height || leading != front || trailing != back || clearance != margin)
                Build(obstacle, from, to, front, back, margin);
            prelift = (byte)(verticalStart > 0f ? 1 : 0);
            if (distances.Length == 1) return new float2(GaitMath.SmootherStep(progress), 0f);
            float remaining = math.saturate(progress) * distances[distances.Length - 1];
            for (int k = 1; k < distances.Length; k++)
            {
                float distance = distances[k] - distances[k - 1];
                if (distance <= 1e-8f || remaining > distances[k]) continue;
                float t = math.saturate((remaining - distances[k - 1]) / distance);
                float2 point = math.lerp(Point(k - 1), Point(k), t);
                return new float2(point.x, math.max(0f, point.y - math.lerp(start.y, end.y, point.x)));
            }
            return new float2(1f, 0f);
        }

        private void Build(in UHPAObstacleSpan obstacle, float3 from, float3 to, float front, float back, float margin)
        {
            start = from; end = to; nearPoint = obstacle.Near; farPoint = obstacle.Far;
            height = obstacle.Height; leading = front; trailing = back; clearance = margin;
            verticalStart = verticalEnd = 0f;
            distances.Clear(); distances.Add(0f); Revision++;
            float3 direction = math.normalizesafe((farPoint - nearPoint) * new float3(1, 0, 1));
            length = math.dot(end - start, direction);
            float near = math.dot(nearPoint - start, direction) - leading;
            float far = math.dot(farPoint - start, direction) + trailing;
            if (length <= 1e-5f || near >= length || far <= 0f) return;
            float top = nearPoint.y + height + clearance;
            verticalStart = near <= 0f ? math.max(0f, top - start.y) : 0f;
            verticalEnd = far >= length ? math.max(0f, top - end.y) : 0f;
            sections = new float4(0f, math.saturate(near / length), math.saturate(far / length), 1f);
            // The original three sections and eight samples per section retain the verified whole-sole
            // trajectory. Storing cumulative lengths avoids reconstructing it at every integration tick.
            float2 previous = Point(0);
            for (int k = 1; k <= 3 * UHPASwingProfile.Samples + 2; k++)
            {
                float2 next = Point(k);
                distances.Add(distances[k - 1] + math.length(new float2((next.x - previous.x) * length, next.y - previous.y)));
                previous = next;
            }
        }

        private float2 Point(int index)
        {
            if (index == 0) return new float2(0f, start.y);
            if (index == 1) return new float2(0f, start.y + verticalStart);
            if (index > 3 * UHPASwingProfile.Samples + 1) return new float2(1f, end.y);
            int section = (index - 2) / UHPASwingProfile.Samples;
            float t = ((index - 2) % UHPASwingProfile.Samples + 1f) / UHPASwingProfile.Samples;
            float x = math.lerp(sections[section], sections[section + 1], t);
            if (x <= 0f) return new float2(x, start.y + verticalStart);
            if (x >= 1f) return new float2(x, end.y + verticalEnd);
            var obstacle = new UHPAObstacleSpan { Valid = 1, Near = nearPoint, Far = farPoint, Height = height };
            return new float2(x, math.lerp(start.y, end.y, x)
                + GaitCycle.StepOverLift(obstacle, start, end, leading, trailing, clearance, x));
        }
    }
}
