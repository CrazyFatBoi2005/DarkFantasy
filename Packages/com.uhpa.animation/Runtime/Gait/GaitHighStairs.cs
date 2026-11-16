using Unity.Mathematics;

namespace UHPA.Gait
{
    public struct UHPAStairRiserMemory
    {
        public float3 Edge, Uphill;
        public float UpperHeight, Rise, Tread, Radius;
    }

    public static partial class GaitCycle
    {
        /// <summary>Spec terrain §5 policy; the .45 L threshold is a hypothesis, not a biological limit.</summary>
        public static bool HighStairStepTo(float rise, float legLength, in UHPAGaitSettings settings)
            => rise > settings.StairStepToRiseFraction * legLength;

        /// <summary>Inclusive step-height policy with only the error budget of single-precision
        /// arithmetic. Four rounded operations contribute: the two sampled heights, subtraction,
        /// and the proportion-derived limit. This is not additional physical step clearance.</summary>
        public static bool StepExceedsHeightLimit(float height, float support, float legLength,
            in UHPAGaitSettings settings)
        {
            const float singlePrecisionEpsilon = 1.1920928955078125e-7f;
            float magnitude = math.max(math.max(math.abs(height), math.abs(support)), math.abs(legLength));
            float roundoff = 4f * singlePrecisionEpsilon * magnitude;
            return height - support > settings.StepOverFraction * legLength + roundoff;
        }

        private static void RememberStairRiser(ref UHPAGaitState state, float3 start, float width, float upper)
        {
            state.StairMemory = new UHPAStairRiserMemory
            {
                Edge = start + .5f * width * state.StairUphill,
                Uphill = state.StairUphill, UpperHeight = upper, Rise = state.StairRise,
                Tread = state.StairTreadMax, Radius = .5f * math.abs(width)
            };
        }

        // A remembered grid cannot extrapolate a staircase over a later cliff. Only the last
        // observed local riser, with its measured upper/lower planes, authorizes anticipation.
        public static bool IsRememberedStepDown(in UHPAStairRiserMemory memory, float3 liftoff,
            float3 landing, float legLength, float tolerance)
        {
            if (memory.Rise <= 0f || memory.Tread <= 0f
                || math.abs(liftoff.y - memory.UpperHeight) > tolerance
                || math.abs(landing.y - (memory.UpperHeight - memory.Rise)) > tolerance) return false;
            float from = math.dot(liftoff - memory.Edge, memory.Uphill);
            float to = math.dot(landing - memory.Edge, memory.Uphill);
            float margin = memory.Radius + tolerance;
            float3 lateral = new float3(memory.Uphill.z, 0f, -memory.Uphill.x);
            // Liftoff can lie beyond the first plateau tread: the flat approach stride is
            // leg-scaled. The landing must still be on the immediately observed lower tread.
            return from >= -margin && from <= math.max(memory.Tread, legLength) + margin
                && to <= margin && to >= -memory.Tread - margin
                && math.abs(math.dot(liftoff - memory.Edge, lateral)) <= legLength
                && math.abs(math.dot(landing - memory.Edge, lateral)) <= legLength;
        }

        // In step-to the lead leg climbs first and the trailing leg joins it. Comparing tread heights
        // preserves the lead across cycles without a skeleton-specific left/right preference (Reid 2007).
        private static float3 HighStairLanding(float3 candidate, ref UHPAFootGaitState foot,
            in UHPAFootGaitState other, in UHPAGaitState state, float direction, float current, float otherAt)
        {
            float ownAt = math.dot(foot.LiftoffPoint - state.StairEdge, state.StairUphill);
            float ownTread = TreadOf(foot.LiftoffPoint.y, ownAt, state.StairTread, state);
            float otherTread = TreadOf(other.ContactPosition.y, otherAt, state.StairTread, state);
            bool join = direction * (otherTread - ownTread) > 0f;
            float tread = otherTread + (join ? 0f : direction);
            float next = (tread + .5f) * state.StairTread;
            foot.StairLead = next - current;
            foot.StairLead *= direction;
            float3 target = candidate + state.StairUphill * (next - current);
            target.y = other.ContactPosition.y + (join ? 0f : direction * state.StairRise);
            return target;
        }
    }
}
