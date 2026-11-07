using UnityEngine;

namespace UHPA.Playground.Showcase
{
    /// <summary>
    /// One terrain showcase lane along local +Z (spec docs/uhpa/specs/terrain-phase-b.md §8): flat floor
    /// for z &lt; 0, then a slope or a flight of stairs, then a plateau. The same analytic geometry as the
    /// headless TerrainGaitTests harness, so the scene and the tests describe one course.
    /// </summary>
    public readonly struct TerrainCourse
    {
        public readonly float SlopeRadians; // slope courses (Rise == 0)
        public readonly float Rise, Tread;  // stair courses: step k (1..Steps) spans z in [(k-1) Tread, k Tread]
        public readonly int Steps;
        public readonly float Run;          // horizontal length of the slope or flight

        private TerrainCourse(float slope, float rise, float tread, int steps, float run)
        {
            SlopeRadians = slope; Rise = rise; Tread = tread; Steps = steps; Run = run;
        }

        public static TerrainCourse Slope(float degrees, float run) => new TerrainCourse(degrees * Mathf.Deg2Rad, 0, 0, 0, run);
        public static TerrainCourse Stairs(float rise, float tread, int steps) => new TerrainCourse(0, rise, tread, steps, tread * steps);

        public bool IsStairs => Rise > 0;
        public float Top => IsStairs ? Steps * Rise : Run * Mathf.Tan(SlopeRadians);

        /// <summary>True surface height under z.</summary>
        public float Height(float z)
        {
            if (z < 0) return 0;
            if (!IsStairs) return Mathf.Min(z, Run) * Mathf.Tan(SlopeRadians);
            return Mathf.Min(Steps, Mathf.FloorToInt(z / Tread) + 1) * Rise;
        }

        /// <summary>
        /// Height the character root travels at: the slope itself, or the ramp through the stair nosings
        /// (what a capsule controller with an invisible stair ramp rides on).
        /// </summary>
        public float RootHeight(float z)
        {
            if (!IsStairs) return Height(z);
            return Mathf.Clamp(z / Tread + 1, 0, Steps) * Rise;
        }

        public Vector3 RootNormal(float z)
        {
            if (IsStairs)
                return z > -Tread && z < (Steps - 1) * Tread ? new Vector3(0, 1, -Rise / Tread).normalized : Vector3.up;
            return z > 0 && z < Run ? new Vector3(0, 1, -Mathf.Tan(SlopeRadians)).normalized : Vector3.up;
        }
    }
}
