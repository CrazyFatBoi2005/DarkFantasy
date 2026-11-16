using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Closed-form support-leg reach geometry. Each ankle bounds the common pelvis
    /// to a sphere after subtracting that leg's pelvis-relative hip offset.</summary>
    public static class ObstaclePairGeometry
    {
        /// <summary>Highest world-Y pelvis inside both reach spheres, including contained spheres.
        /// No candidate search, allocations, physics reads, or mutable state.</summary>
        public static bool TryHighestPelvis(float3 ankleA, float3 ankleB, float3 hipOffsetA,
            float3 hipOffsetB, float reachA, float reachB, out float3 pelvis)
        {
            pelvis = float3.zero;
            if (!math.all(math.isfinite(ankleA)) || !math.all(math.isfinite(ankleB))
                || !math.all(math.isfinite(hipOffsetA)) || !math.all(math.isfinite(hipOffsetB))
                || !math.isfinite(reachA) || !math.isfinite(reachB) || reachA < 0f || reachB < 0f)
                return false;
            float3 a = ankleA - hipOffsetA, b = ankleB - hipOffsetB;
            float3 delta = b - a;
            if (!math.all(math.isfinite(a)) || !math.all(math.isfinite(b)) || !math.all(math.isfinite(delta)))
                return false;
            // Normalize lengths before squaring so finite large/small inputs do not overflow
            // reach tests. The scale cancels from every sphere-intersection equation.
            float scale = math.max(math.cmax(math.abs(delta)), math.max(reachA, reachB));
            if (scale == 0f) { pelvis = a; return true; }
            float3 v = delta / scale;
            float ra = reachA / scale, rb = reachB / scale;
            float3 up = new float3(0f, 1f, 0f);
            float3 offset;
            if (math.lengthsq(up * ra - v) <= rb * rb) offset = up * ra;
            else if (math.lengthsq(v + up * rb) <= ra * ra) offset = v + up * rb;
            else
            {
                float distance = math.length(v);
                if (distance == 0f || distance > ra + rb || distance < math.abs(ra - rb)) return false;
                float3 axis = v / distance;
                float along = (ra * ra - rb * rb + distance * distance) / (2f * distance);
                float radius = math.sqrt(math.max(0f, ra * ra - along * along));
                float3 rise = up - axis * axis.y;
                // A vertical circle has constant world Y. Any perpendicular direction is a
                // maximizer; use world X deterministically in the degenerate case.
                rise = math.normalizesafe(rise, new float3(1f, 0f, 0f));
                offset = axis * along + rise * radius;
            }
            float3 result = a + offset * scale;
            if (!math.all(math.isfinite(result))) return false;
            pelvis = result;
            return true;
        }
    }
}
