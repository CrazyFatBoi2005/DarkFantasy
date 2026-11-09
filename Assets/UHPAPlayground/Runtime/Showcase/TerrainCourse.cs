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
        public readonly byte Variant; // 1 rocks, 2 gaps/edge, 3 two flights and landing
        public readonly float Leg, LandingLength, SecondRise;
        public bool IsUneven => Variant == 1;
        public bool IsGaps => Variant == 2;
        public bool HasLanding => Variant == 3;
        public float FirstFlightEnd => 3f * Tread;
        public float SecondFlightStart => FirstFlightEnd + LandingLength;
        public float SmallGapStart => .7f * Leg;
        public float SmallGapEnd => 1.05f * Leg;
        public float LedgeStart => 2f * Leg;
        public float LedgeEnd => 3.5f * Leg;
        public float LedgeWidth => .9f * Leg;
        public float WideGapStart => 4f * Leg;
        public float WideGapEnd => 6f * Leg;
        public float BumpsStart => 5.5f * Leg;
        public const int StoneRows = 6, StoneColumns = 3;

        private TerrainCourse(float slope, float rise, float tread, int steps, float run, float cross = 0, float crossBase = 0, byte variant = 0, float leg = 0, float landing = 0, float secondRise = 0)
        {
            SlopeRadians = slope; Rise = rise; Tread = tread; Steps = steps; Run = run;
            CrossRadians = cross; CrossBase = crossBase;
            Variant = variant; Leg = leg; LandingLength = landing; SecondRise = secondRise;
        }

        public static TerrainCourse Slope(float degrees, float run) => new TerrainCourse(degrees * Mathf.Deg2Rad, 0, 0, 0, run);
        public static TerrainCourse Stairs(float rise, float tread, int steps) => new TerrainCourse(0, rise, tread, steps, tread * steps);
        /// <summary>Walking across a hillside: the whole lane lies on a side slope, centre at height crossBase.</summary>
        public static TerrainCourse Cross(float degrees, float run, float crossBase)
            => new TerrainCourse(0, 0, 0, 0, run, degrees * Mathf.Deg2Rad, crossBase);

        // Geometry dimensions are showcase hypotheses in measured Watcher leg units, not human norms.
        public static TerrainCourse Uneven(float leg) => new TerrainCourse(0, 0, 0, 0, 8f * leg, variant: 1, leg: leg);
        public static TerrainCourse Gaps(float leg) => new TerrainCourse(0, 0, 0, 0, 9f * leg, variant: 2, leg: leg);
        public static TerrainCourse LandingStairs(float leg)
            => new TerrainCourse(0, .2f * leg, .5f * leg, 6, 5f * leg, variant: 3,
                leg: leg, landing: 2f * leg, secondRise: .3f * leg);

        public bool IsCross => CrossRadians > 0;

        public bool IsStairs => Rise > 0;
        public float Top => HasLanding ? 3 * (Rise + SecondRise) : IsCross ? CrossBase : IsStairs ? Steps * Rise : Run * Mathf.Tan(SlopeRadians);

        /// <summary>True surface height at lane-relative x (across) and z (along).</summary>
        public float Height(float x, float z)
        {
            if (IsUneven)
            {
                float height = BumpHeight(z);
                for (int row = 0; row < StoneRows; row++)
                    for (int column = 0; column < StoneColumns; column++)
                    {
                        Stone(row, column, out var center, out var size, out var rotation);
                        var n = rotation * Vector3.up;
                        float y = center.y + size.y * .5f / n.y - (n.x * (x - center.x) + n.z * (z - center.z)) / n.y;
                        var local = Quaternion.Inverse(rotation) * (new Vector3(x, y, z) - center);
                        if (Mathf.Abs(local.x) <= size.x * .5f && Mathf.Abs(local.z) <= size.z * .5f)
                            height = Mathf.Max(height, y);
                    }
                return height;
            }
            if (IsGaps) return z >= SmallGapStart && z < SmallGapEnd || z >= WideGapStart && z < WideGapEnd
                || z >= LedgeStart && z < LedgeEnd && Mathf.Abs(x) > .5f * LedgeWidth ? -1.5f * Leg : 0f;
            if (HasLanding)
            {
                if (z < 0) return 0;
                if (z < FirstFlightEnd) return Mathf.Min(3, Mathf.FloorToInt(z / Tread) + 1) * Rise;
                if (z < SecondFlightStart) return 3f * Rise;
                return 3f * Rise + Mathf.Clamp(Mathf.FloorToInt((z - SecondFlightStart) / Tread) + 1, 0, 3) * SecondRise;
            }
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
            if (IsUneven) return BumpHeight(z);
            if (IsGaps) return 0f;
            if (HasLanding) return Mathf.Clamp(z / Tread + 1, 0, 3) * Rise
                + Mathf.Clamp((z - SecondFlightStart) / Tread + 1, 0, 3) * SecondRise;
            if (!IsStairs) return Height(0, z);
            return Mathf.Clamp(z / Tread + 1, 0, Steps) * Rise;
        }

        public float BumpHeight(float z)
        {
            if (!IsUneven || z <= BumpsStart || z >= Run) return 0f;
            float u = (z - BumpsStart) / (Run - BumpsStart);
            float envelope = Mathf.Sin(Mathf.PI * u);
            return Leg * (.04f * envelope * envelope * (1f + .5f * Mathf.Sin(6f * Mathf.PI * u)));
        }

        public void Stone(int row, int column, out Vector3 center, out Vector3 size, out Quaternion rotation)
        {
            int seed = (row * 7 + column * 11) % 10;
            float top = Mathf.Lerp(.02f, .2f, seed / 9f) * Leg;
            // Occasional narrow ridges force the planner to prefer the adjacent flat landing.
            bool narrow = (row + column) % 5 == 0;
            size = new Vector3((narrow ? .12f : .8f) * Leg, top, .72f * Leg);
            center = new Vector3((column - 1) * .9f * Leg, top * .5f, (.4f + .85f * row) * Leg);
            rotation = Quaternion.Euler((seed % 3 - 1) * 6f, 0, (seed % 4 - 1) * 5f);
            center.y = top - .5f * (Mathf.Abs((rotation * Vector3.right).y) * size.x
                + Mathf.Abs((rotation * Vector3.up).y) * size.y + Mathf.Abs((rotation * Vector3.forward).y) * size.z);
        }

        public Vector3 RootNormal(float z)
        {
            if (IsUneven)
            {
                float delta = .001f * Leg;
                return new Vector3(0, 1, -(BumpHeight(z + delta) - BumpHeight(z - delta)) / (2f * delta)).normalized;
            }
            if (IsGaps) return Vector3.up;
            if (HasLanding)
            {
                float rise = z > -Tread && z < FirstFlightEnd - Tread ? Rise
                    : z > SecondFlightStart - Tread && z < Run - Tread ? SecondRise : 0f;
                return new Vector3(0, 1, -rise / Tread).normalized;
            }
            if (IsCross) return new Vector3(-Mathf.Tan(CrossRadians), 1, 0).normalized;
            if (IsStairs)
                return z > -Tread && z < (Steps - 1) * Tread ? new Vector3(0, 1, -Rise / Tread).normalized : Vector3.up;
            return z > 0 && z < Run ? new Vector3(0, 1, -Mathf.Tan(SlopeRadians)).normalized : Vector3.up;
        }
    }
}
