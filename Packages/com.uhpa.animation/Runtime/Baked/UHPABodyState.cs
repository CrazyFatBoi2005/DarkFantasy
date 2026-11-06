using Unity.Mathematics;

namespace UHPA.Baked
{
    /// <summary>Per-instance job state, separate from the read-only shared Body/Bones calibration.</summary>
    public struct UHPABodyState
    {
        /// <summary>Metric pelvis correction for support height and gait sway.</summary>
        public float3 PelvisOffset;
        /// <summary>Pelvis tilt and turn correction; initialized to identity by the runtime.</summary>
        public quaternion PelvisRotationOffset;
        /// <summary>Continuous gait phase to be advanced by the gait pipeline.</summary>
        public float GaitPhase;
        /// <summary>Frame sequence for state continuity and diagnostics.</summary>
        public uint FrameIndex;
        /// <summary>Counts rejected non-finite input while retaining the previous valid pose.</summary>
        public int NonFiniteInputCount;
    }
}
