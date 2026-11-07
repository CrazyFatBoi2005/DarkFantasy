using UHPA.Animation;
using UHPA.Anatomy;
using UHPA.Baked;
using Unity.Mathematics;
using Unity.Profiling;

namespace UHPA.Gait
{
    /// <summary>Instance-owned bridge from controller samples to the animation job. No delegates or frame allocations.</summary>
    public sealed class UHPAGaitMotionSource : IUHPAMotionSource
    {
        private static readonly ProfilerMarker FillMarker = new ProfilerMarker("UHPA.Gait.Fill");
        private readonly UHPABodyData body;
        private UHPAGaitSettings settings;
        private readonly bool hasChest, hasNeck;
        private UHPAGaitInput input;
        private UHPAGaitState state;
        private UHPAGaitOutput output;

        public UHPAGaitState State => state;
        public UHPAGaitOutput Output => output;
        public UHPAFootPivotOverride LeftPivots { get; }
        public UHPAFootPivotOverride RightPivots { get; }

        public UHPAGaitMotionSource(UHPARigData rig, in UHPAGaitSettings settings)
        {
            body = rig.Body;
            var validated = settings;
            UHPAGaitValidation.Validate(ref validated);
            this.settings = validated;
            hasChest = rig.Bones[(int)BoneRole.Chest].Present != 0;
            hasNeck = rig.Bones[(int)BoneRole.Neck].Present != 0;
            LeftPivots = Pivots(rig.Bones[body.LeftLeg.EndRole]);
            RightPivots = Pivots(rig.Bones[body.RightLeg.EndRole]);
            input.RootRotation = quaternion.identity;
            input.GroundNormal = new float3(0, 1, 0);
            input.SupportRotation = input.SupportDeltaRotation = quaternion.identity;
        }

        /// <summary>Change authoring controls without losing phase or planted-foot state.</summary>
        public void SetSettings(in UHPAGaitSettings value)
        {
            var validated = value;
            UHPAGaitValidation.Validate(ref validated);
            settings = validated;
        }

        public void SetInput(in UHPAGaitInput sample)
        {
            input = sample;
            input.LeftPivots = LeftPivots;
            input.RightPivots = RightPivots;
        }

        public void Fill(ref UHPAPoseInput pose, float deltaTime)
        {
            using (FillMarker.Auto())
            {
                input.DeltaTime = deltaTime;
                GaitCycle.Step(ref state, body, settings, input, out output);
                // Rejected samples preserve the gait's last accepted world pose and controller frame.
                var accepted = state.PreviousInput;
                quaternion inverseRoot = math.inverse(accepted.RootRotation);
                quaternion torso = math.mul(quaternion.RotateY(output.TorsoCounterYawRadians),
                    quaternion.RotateX(output.TorsoLeanRadians));
                quaternion halfTorso = math.slerp(quaternion.identity, torso, .5f);
                quaternion halfHead = math.slerp(quaternion.identity, output.HeadRotation, .5f);
                pose = new UHPAPoseInput
                {
                    RootPosition = accepted.RootPosition,
                    RootRotation = accepted.RootRotation,
                    PelvisOffset = output.PelvisOffsetInRoot,
                    PelvisRotation = output.PelvisRotation,
                    SpineRotation = hasChest ? halfTorso : torso,
                    ChestRotation = hasChest ? halfTorso : quaternion.identity,
                    NeckRotation = hasNeck ? halfHead : quaternion.identity,
                    HeadRotation = hasNeck ? halfHead : output.HeadRotation,
                    LeftLeg = Foot(output.LeftFoot, accepted.RootPosition, inverseRoot),
                    RightLeg = Foot(output.RightFoot, accepted.RootPosition, inverseRoot),
                    LeftArm = Hand(output.LeftHand, body.LeftArm, torso,-1f),
                    RightArm = Hand(output.RightHand, body.RightArm, torso,1f),
                    ProceduralWeight = 1f
                };
            }
        }

        private static UHPAFootPivotOverride Pivots(in UHPABoneData bone) => new UHPAFootPivotOverride
        {
            HasValue = bone.HasSole,
            HeelOffsetInRoot = bone.SoleHeelOffsetInRoot,
            ToeOffsetInRoot = bone.SoleToeOffsetInRoot
        };

        private static UHPALimbTarget Foot(in UHPAFootGaitOutput foot, float3 root, quaternion inverseRoot)
            => new UHPALimbTarget
            {
                Position = math.mul(inverseRoot, foot.Position - root),
                Rotation = math.mul(inverseRoot, foot.Rotation),
                BendHint = new float3(0, 0, 1),
                Weight = foot.Weight
            };

        private UHPALimbTarget Hand(in UHPAHandGaitOutput hand, in UHPALimbData arm, quaternion torso,float side)
        {
            quaternion carried = math.mul(torso, output.PelvisRotation);
            return new UHPALimbTarget
            {
                // Spine/chest rotate around their own joints. Anchor to the actual shoulder in the job,
                // rather than orbiting the hand around the hips and consuming its reach margin.
                Position = math.mul(carried, hand.TargetInRoot - arm.UpperReference),
                PositionRelativeToUpper = 1,
                Rotation = PalmOrientation.ToLowerRelative(arm,hand.ElbowInRoot-arm.UpperReference,
                    hand.TargetInRoot-arm.UpperReference,carried,side),
                RotationRelativeToLower = 1,
                BendHint = math.mul(carried, hand.ElbowInRoot - arm.UpperReference),
                Weight = hand.Weight
            };
        }
    }
}
