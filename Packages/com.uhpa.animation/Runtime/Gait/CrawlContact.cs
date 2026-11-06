using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Material support points in world metres, independent of imported bone axes.</summary>
    public static class CrawlContact
    {
        public static float3 KneeOffset(float3 shin, float3 normal, float depth)
        {
            float3 axis = math.normalizesafe(shin, new float3(0, 0, -1));
            float3 down = -normal + axis * math.dot(normal, axis);
            return math.normalizesafe(down, -normal) * depth;
        }

        public static float3 PalmOffset(quaternion rotation, float3 palmNormalLocal, float depth)
            => math.rotate(rotation, palmNormalLocal) * depth;

        public static float3 Lift(float3 target, float3 evaluatedContact, float3 planePoint, float3 normal)
            => target + normal * math.max(0f, -math.dot(evaluatedContact - planePoint, normal));
    }
}
