using Unity.Mathematics;
using UHPA.Baked;

namespace UHPA.Animation
{
    /// <summary>End-bone target in the root rotation frame, in metres (no root scale).
    /// Position optionally starts at the evaluated upper joint; rotation optionally uses the solved lower segment.</summary>
    public struct UHPALimbTarget
    {
        public float3 Position;
        // Root-axis displacement from the evaluated upper joint (default remains absolute root space).
        public byte PositionRelativeToUpper;
        // Keep both mode bytes together so each limb pays for alignment padding only once.
        // Opt-in forearm/shin frame; zero preserves existing absolute root-frame targets.
        public byte RotationRelativeToLower;
        public quaternion Rotation;
        public float3 BendHint;
        public float Weight;
        // Reference-mantle forearms carry the incoming lower frame with the solved upper before alignment.
        public float LowerBaseFollowWeight;
        // Separate knee target keeps ankle IK continuous throughout the stand/crawl blend.
        public float MiddleTargetWeight;
        public float3 MiddlePosition;
        public float3 TrailingDirection;
        // Zero depth disables contact correction for existing pose producers.
        public float3 ContactNormal;
        public float ContactDepth;

        public bool IsFinite => BurstTwoSegmentSolver.Finite(Position)
            && BurstTwoSegmentSolver.Finite(Rotation) && BurstTwoSegmentSolver.Finite(BendHint)
            && math.isfinite(Weight) && math.isfinite(LowerBaseFollowWeight) && math.isfinite(MiddleTargetWeight)
            && BurstTwoSegmentSolver.Finite(MiddlePosition) && BurstTwoSegmentSolver.Finite(TrailingDirection)
            && BurstTwoSegmentSolver.Finite(ContactNormal) && math.isfinite(ContactDepth);
    }

    /// <summary>Replaced as a whole each frame. Rotation offsets use root axes.</summary>
    public struct UHPAPoseInput
    {
        public float3 RootPosition;
        public quaternion RootRotation;
        public float3 PelvisOffset;
        public quaternion PelvisRotation;
        // Zero-initialized optional offsets are interpreted as identity for existing packet producers.
        public quaternion SpineRotation, ChestRotation, NeckRotation, HeadRotation;
        public static quaternion RotationOffset(quaternion value) => math.lengthsq(value.value) == 0f
            ? quaternion.identity : math.normalize(value);
        private static bool ValidOffset(quaternion value) => math.all(math.isfinite(value.value))
            && math.isfinite(math.lengthsq(value.value))
            && (math.lengthsq(value.value) == 0f || BurstTwoSegmentSolver.Finite(value));
        // Stable LimbId order; explicit fields avoid managed arrays in the job packet.
        public UHPALimbTarget LeftLeg, RightLeg, LeftArm, RightArm;
        public float ProceduralWeight;

        public UHPALimbTarget GetLimb(LimbId id)
        {
            switch (id)
            {
                case LimbId.LeftLeg: return LeftLeg;
                case LimbId.RightLeg: return RightLeg;
                case LimbId.LeftArm: return LeftArm;
                default: return RightArm;
            }
        }

        public bool IsFinite => BurstTwoSegmentSolver.Finite(RootPosition)
            && BurstTwoSegmentSolver.Finite(RootRotation) && BurstTwoSegmentSolver.Finite(PelvisOffset)
            && BurstTwoSegmentSolver.Finite(PelvisRotation) && math.isfinite(ProceduralWeight)
            && ValidOffset(SpineRotation) && ValidOffset(ChestRotation)
            && ValidOffset(NeckRotation) && ValidOffset(HeadRotation)
            && LeftLeg.IsFinite && RightLeg.IsFinite && LeftArm.IsFinite && RightArm.IsFinite;
    }

    public struct UHPAJobDiagnostics
    {
        /// <summary>Cumulative ProcessAnimation calls; proves the graph actually evaluates the job.</summary>
        public int EvaluationCount;
        /// <summary>Cumulative rejected input/solve count for this graph's lifetime.</summary>
        public int NonFiniteInputCount;
        /// <summary>Unreachable limbs in the most recent ProcessAnimation evaluation.</summary>
        public int UnreachableCount;
        /// <summary>Maximum solver error in metres in the most recent evaluation; zero with no solves.</summary>
        public float MaxLimbError;
        /// <summary>Arm-only telemetry excludes expected leg reach constraints during gait.</summary>
        public int ArmUnreachableCount;
        public float MaxArmError;
        public int LeftLegUnreachableCount, RightLegUnreachableCount;
        public float MaxLeftLegError, MaxRightLegError;
    }
}
