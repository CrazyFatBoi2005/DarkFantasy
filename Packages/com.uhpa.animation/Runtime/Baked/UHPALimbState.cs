using Unity.Mathematics;

namespace UHPA.Baked
{
    /// <summary>Mutable contact state for one instance; indexed by LimbId.</summary>
    public struct UHPALimbState
    {
        /// <summary>Nonzero while the contact is anchored to its support.</summary>
        public byte Planted;
        /// <summary>World-space anchor used to preserve planted contacts.</summary>
        public float3 AnchorWorld;
        /// <summary>World-space support normal for orienting the contact.</summary>
        public float3 NormalWorld;
        /// <summary>Local limb phase for future stance and swing transitions.</summary>
        public float Phase;
        /// <summary>Support identity used to track moving platforms; interpreted by the planner.</summary>
        public int SupportId;
    }
}
