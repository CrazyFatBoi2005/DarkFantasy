using Unity.Mathematics;

namespace UHPA.Animation
{
    /// <summary>Local pose of a bound handle; excludes the controller-owned character root.</summary>
    public struct UHPALocalPose
    {
        public float3 Position;
        public quaternion Rotation;
    }
}
