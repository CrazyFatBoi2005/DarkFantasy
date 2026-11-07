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
        public readonly float CrossRadians; // side slope across the lane (uphill +x); height CrossBase at the lane centre
        public readonly float CrossBase;

        private TerrainCourse(float slope, float rise, float tread, int steps, float run, float cross = 0, float crossBase = 0)
        {
            SlopeRadians = slope; Rise = rise; Tread = tread; Steps = steps; Run = run;
            CrossRadians = cross; CrossBase = crossBase;
        }

        public static TerrainCourse Slope(float degrees, float run) => new TerrainCourse(degrees * Mathf.Deg2Rad, 0, 0, 0, run);
        public static TerrainCourse Stairs(float rise, float tread, int steps) => new TerrainCourse(0, rise, tread, steps, tread * steps);
        /// <summary>Walking across a hillside: the whole lane lies on a side slope, centre at height crossBase.</summary>
        public static TerrainCourse Cross(float degrees, float run, float crossBase)
            => new TerrainCourse(0, 0, 0, 0, run, degrees * Mathf.Deg2Rad, crossBase);

        public bool IsCross => CrossRadians > 0;

        public bool IsStairs => Rise > 0;
        public float Top => IsCross ? CrossBase : IsStairs ? Steps * Rise : Run * Mathf.Tan(SlopeRadians);

        /// <summary>True surface height at lane-relative x (across) and z (along).</summary>
        public float Height(float x, float z)
        {
            if (IsCross) return CrossBase + x * Mathf.Tan(CrossRadians);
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
            if (!IsStairs) return Height(0, z);
            return Mathf.Clamp(z / Tread + 1, 0, Steps) * Rise;
        }

        public Vector3 RootNormal(float z)
        {
            if (IsCross) return new Vector3(-Mathf.Tan(CrossRadians), 1, 0).normalized;
            if (IsStairs)
                return z > -Tread && z < (Steps - 1) * Tread ? new Vector3(0, 1, -Rise / Tread).normalized : Vector3.up;
            return z > 0 && z < Run ? new Vector3(0, 1, -Mathf.Tan(SlopeRadians)).normalized : Vector3.up;
        }
    }
}
