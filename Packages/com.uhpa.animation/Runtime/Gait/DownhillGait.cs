using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Terrain §4 conservative downhill policy, independent of body facing and world position.</summary>
    public static class DownhillGait
    {
        /// <summary>Signed grade along actual support-relative travel: uphill positive. Surface normal
        /// comes from the existing host surface sample; no extra perception is needed.</summary>
        public static float GradeDegrees(float3 velocity, float3 normal)
        {
            float2 direction = math.normalizesafe(velocity.xz);
            return math.degrees(math.atan2(-math.dot(normal.xz, direction), math.max(normal.y, 1e-6f)));
        }

        public static bool RestrictsRunning(ref byte limited, float3 velocity, float3 normal,
            in UHPAGaitSettings settings)
        {
            // A stop has no travel direction. Retain the decision until motion supplies one, rather
            // than briefly enabling the running pose again while the actor pauses on a steep slope.
            if (math.lengthsq(velocity.xz) <= 1e-8f) return limited != 0;
            float grade = GradeDegrees(velocity, normal);
            if (limited != 0)
            {
                float release = -settings.DownhillRunLimitDegrees
                    + math.min(settings.DownhillRunHysteresisDegrees, settings.DownhillRunLimitDegrees);
                if (grade >= release) limited = 0;
            }
            else if (grade < -settings.DownhillRunLimitDegrees) limited = 1;
            return limited != 0;
        }
    }
}
