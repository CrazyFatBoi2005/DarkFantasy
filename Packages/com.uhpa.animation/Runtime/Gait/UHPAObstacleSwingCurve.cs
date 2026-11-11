using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Instance-owned, smooth predictive clearance envelope for one accepted swing.
    /// Geometry is cached; advancing time performs only analytic evaluation, without a search.</summary>
    public struct UHPAObstacleSwingCurve
    {
        private float3 start, end, nearPoint, farPoint;
        private float height, leading, trailing, clearance, length, top;
        private float near, far, verticalStart, verticalEnd, carryStart, carryEnd;
        private byte built, crossing, trailingRole;
        public byte PreparationReady;
        public int Revision { get; private set; }
        public UHPAObstaclePairPlan PairPlan;
        public UHPAObstacleRollCurve RollCurve;
        public byte PairTransfer;
        public float PairProgress;

        public float2 Evaluate(in UHPAObstacleSpan obstacle, float3 from, float3 to,
            float front, float back, float margin, float progress, out byte prelift)
        {
            byte trail = (byte)(PairPlan.Valid != 0 && math.dot(PairPlan.SupportPosition - obstacle.Far,
                (obstacle.Far - obstacle.Near) * new float3(1, 0, 1)) > 0f ? 1 : 0);
            if (obstacle.Valid == 0) { prelift = 0; return new float2(GaitMath.SmootherStep(progress), 0f); }
            if (built == 0 || trailingRole != trail || math.any(start != from) || math.any(end != to)
                || math.any(nearPoint != obstacle.Near) || math.any(farPoint != obstacle.Far)
                || height != obstacle.Height || leading != front || trailing != back || clearance != margin)
                Build(obstacle, from, to, front, back, margin, trail);
            prelift = (byte)(verticalStart > 0f ? 1 : 0);
            float u = math.saturate(progress);
            if (crossing == 0) return new float2(GaitMath.SmootherStep(u), 0f);
            // A close trailing sole rises before advancing. Quintic sections meet at zero velocity
            // and acceleration, unlike the old constant-speed polyline's vertical/horizontal corner.
            if (u < carryStart)
                return new float2(0f, verticalStart * GaitMath.SmootherStep(u / carryStart));
            if (u > carryEnd)
                return new float2(1f, verticalEnd * (1f - GaitMath.SmootherStep((u - carryEnd) / (1f - carryEnd))));
            float x = GaitMath.SmootherStep((u - carryStart) / math.max(carryEnd - carryStart, 1e-6f));
            float position = x * length;
            // Predictive ground-envelope warping (Ubisoft, GDC 2016): achieve clearance before
            // the front face and retain it until the entire swept sole passes the back face.
            float rise = near <= 0f ? 1f : GaitMath.SmootherStep(position / near);
            float lower = far >= length ? 1f : GaitMath.SmootherStep((length - position) / (length - far));
            return new float2(x, math.max(0f, top - math.lerp(start.y, end.y, x)) * math.min(rise, lower));
        }

        private void Build(in UHPAObstacleSpan obstacle, float3 from, float3 to, float front, float back, float margin, byte trail)
        {
            start = from; end = to; nearPoint = obstacle.Near; farPoint = obstacle.Far;
            trailingRole = trail;
            height = obstacle.Height; leading = front; trailing = back; clearance = margin;
            built = 1; crossing = 0; verticalStart = verticalEnd = carryStart = 0f; carryEnd = 1f;
            Revision++;
            float3 direction = math.normalizesafe((farPoint - nearPoint) * new float3(1, 0, 1));
            length = math.dot(end - start, direction);
            near = math.dot(nearPoint - start, direction) - leading;
            far = math.dot(farPoint - start, direction) + trailing;
            if (length <= 1e-5f || near >= length || far <= 0f) return;
            crossing = 1;
            top = nearPoint.y + height + clearance;
            // The trail first folds upward before carrying across the front face, as in the
            // human reference. Durations come from rise/carry distance, not a fitted time constant.
            verticalStart = trail != 0 || near <= 0f ? math.max(0f, top - start.y) : 0f;
            if (trail != 0) near = 0f;
            verticalEnd = far >= length ? math.max(0f, top - end.y) : 0f;
            // Allocate stationary rise/lower time from their physical distance, not fixed phase
            // constants. Ordinary crossings keep one smooth horizontal chord without corner stops.
            float total = verticalStart + math.distance(start, end) + verticalEnd;
            carryStart = verticalStart / total;
            carryEnd = 1f - verticalEnd / total;
        }
    }
}
