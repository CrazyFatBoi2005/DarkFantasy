using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>World-space vertical planes observed by the shared query batch. Invalid hits do nothing.</summary>
    public struct UHPAWallPlanes
    {
        public UHPAGroundHit Front, Back, Left, Right;
        public UHPAGroundHit Get(int i) => i == 0 ? Front : i == 1 ? Back : i == 2 ? Left : Right;
    }

    public struct UHPAWallSample
    {
        public UHPAWallPlanes Feet, Chest, Hands;
        public byte Valid;
    }

    public struct UHPAWallBraceState
    {
        public float Seconds, Weight;
        public float3 Palm, Normal;
        public byte Active, Left, Armed;
    }
}
