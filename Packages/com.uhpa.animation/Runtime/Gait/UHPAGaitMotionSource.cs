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
        private static readonly ProfilerMarker StepMarker = new ProfilerMarker("UHPA.Gait.Step");
        private static readonly ProfilerMarker FillMarker = new ProfilerMarker("UHPA.Gait.Fill");
        private readonly UHPABodyData body;
        private readonly bool nativeTraversal;
        private UHPAGaitSettings settings;
        private readonly bool hasChest, hasNeck;
        private UHPAGaitInput input;
        private UHPAGaitState state;
        private UHPAGaitOutput output;
        private float leftWallSwingScale = 1f, rightWallSwingScale = 1f;

        /// <summary>Live readonly view, valid until the next Fill/Reset. Use a value local only when a snapshot is needed.</summary>
        public ref readonly UHPAGaitState State => ref state;
        public UHPATerrainFeedback TerrainFeedback => state.TerrainFeedback;
        public ref readonly UHPAGaitOutput Output => ref output;
        public UHPAFootPivotOverride LeftPivots { get; }
        public UHPAFootPivotOverride RightPivots { get; }

        public UHPAGaitMotionSource(UHPARigData rig, in UHPAGaitSettings settings) : this(rig, settings, false) { }

        public UHPAGaitMotionSource(UHPARigData rig, in UHPAGaitSettings settings, bool nativeTraversal)
        {
            UHPAObstaclePlanner.Warmup();
            this.nativeTraversal = nativeTraversal;
            if (nativeTraversal) UHPATraversalPlanner.Warmup();
            body = rig.Body;
            var validated = settings;
            UHPAGaitValidation.Validate(ref validated);
            this.settings = validated;
            hasChest = rig.Bones[(int)BoneRole.Chest].Present != 0;
            hasNeck = rig.Bones[(int)BoneRole.Neck].Present != 0;
            LeftPivots = Pivots(rig.Bones[body.LeftLeg.EndRole]);
            RightPivots = Pivots(rig.Bones[body.RightLeg.EndRole]);
            Reset();
        }

        /// <summary>Restart the same bound source without replacing its managed bridge.</summary>
        public void Reset()
        {
            state = default;
            leftWallSwingScale = rightWallSwingScale = 1f;
            output = default;
            input = default;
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
            state.LeftFoot.ObstacleLeading = state.RightFoot.ObstacleLeading = 0f;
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
                using (StepMarker.Auto())
                    GaitCycle.Step(ref state, body, settings, input, out output, nativeTraversal);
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
                    LeftLeg = Foot(output.LeftFoot, output.LeftKnee, body.LeftLeg, accepted, inverseRoot),
                    RightLeg = Foot(output.RightFoot, output.RightKnee, body.RightLeg, accepted, inverseRoot),
                    LeftArm = MantleHand(CrawlHand(Hand(output.LeftHand, body.LeftArm, torso,-1f), output.LeftPalm, body.LeftArm, -1f, accepted, inverseRoot),
                        output.LeftHand, body.LeftArm, torso, -1f, output.Mantle.LeftPalm, output.Mantle.LeftPalmWeight, output.Mantle.LeftPalmPlanted, accepted, inverseRoot),
                    RightArm = MantleHand(CrawlHand(Hand(output.RightHand, body.RightArm, torso,1f), output.RightPalm, body.RightArm, 1f, accepted, inverseRoot),
                        output.RightHand, body.RightArm, torso, 1f, output.Mantle.RightPalm, output.Mantle.RightPalmWeight, output.Mantle.RightPalmPlanted, accepted, inverseRoot),
                    ProceduralWeight = 1f
                };
                // A lost leg is not driven: the host hides it or lets it trail (zero weight, no knee target).
                if (accepted.LeftLegMissing != 0) pose.LeftLeg = LostLeg(pose.LeftLeg);
                if (accepted.RightLegMissing != 0) pose.RightLeg = LostLeg(pose.RightLeg);
                if (output.CrawlBlend <= 0f && output.Mantle.Blend <= 0f && output.Vault.Blend <= 0f
                    && state.Jump.Phase == UHPAJumpPhase.None)
                {
                    pose.LeftArm = WallAvoidance.Hand(pose.LeftArm, output.LeftHand, body.LeftArm, body, settings,
                        accepted, output, state.WallBrace, -1f, ref leftWallSwingScale);
                    pose.RightArm = WallAvoidance.Hand(pose.RightArm, output.RightHand, body.RightArm, body, settings,
                        accepted, output, state.WallBrace, 1f, ref rightWallSwingScale);
                }
            }
        }

        private static UHPALimbTarget LostLeg(UHPALimbTarget leg)
        {
            leg.Weight = 0f;
            leg.MiddleTargetWeight = 0f;
            leg.ContactDepth = 0f;
            return leg;
        }

        private static float3 HitNormal(in UHPAGroundHit hit, float3 fallback)
            => hit.Valid != 0 ? math.normalizesafe(hit.Normal, fallback) : fallback;

        private static UHPAFootPivotOverride Pivots(in UHPABoneData bone) => new UHPAFootPivotOverride
        {
            HasValue = bone.HasSole,
            HeelOffsetInRoot = bone.SoleHeelOffsetInRoot,
            ToeOffsetInRoot = bone.SoleToeOffsetInRoot
        };

        private UHPALimbTarget Foot(in UHPAFootGaitOutput foot, in UHPAFootGaitOutput knee, in UHPALimbData leg, in UHPAGaitInput accepted, quaternion inverseRoot)
        {
            CrawlContact.KneelingFoot(leg, out quaternion kneelingRotation, out float3 trailing);
            // The gait carries the flat-floor kneeling shin and foot onto the terrain (CrawlContact.ShinFrame).
            quaternion shinFrame = math.mul(inverseRoot, math.mul(knee.Rotation, accepted.RootRotation));
            if (GaitMath.ValidRotation(knee.Rotation))
            {
                trailing = math.rotate(shinFrame, trailing);
                kneelingRotation = math.mul(shinFrame, kneelingRotation);
            }
            bool left = leg.UpperRole == body.LeftLeg.UpperRole;
            float3 position = math.mul(inverseRoot, foot.Position - accepted.RootPosition);
            // Traversal keeps its established hinge. An ordinary obstacle crossing may abduct the
            // hip, so its bend follows that reach axis without a lateral hinge singularity.
            float3 bend = new float3(0, 0, 1);
            bool obstacle = left ? state.LeftFoot.Obstacle.Valid != 0 : state.RightFoot.Obstacle.Valid != 0;
            if (output.Mantle.KneeHingeWeight > 0f || state.Jump.Phase != UHPAJumpPhase.None || obstacle)
            {
                float3 joint = body.HipsReference + output.PelvisOffsetInRoot
                    + math.mul(output.PelvisRotation, leg.UpperReference - body.HipsReference);
                quaternion legPlane = output.Vault.Blend > 0f
                    ? VaultCycle.HurdleLegRotation(state.Vault, body, leg, output.PelvisRotation, state.Vault.Seconds)
                    : output.PelvisRotation;
                if (output.Mantle.KneeHingeWeight > 0f || state.Jump.Phase != UHPAJumpPhase.None || output.Vault.Blend > 0f)
                    bend = math.normalizesafe(math.lerp(bend, MantleCycle.KneeBend(leg, position - joint, legPlane),
                        state.Jump.Phase != UHPAJumpPhase.None ? 1f : math.saturate(output.Mantle.KneeHingeWeight)), bend);
                else bend = GaitCycle.ObstacleKneeBend(leg, position - joint, output.PelvisRotation);
            }
            return new UHPALimbTarget
            {
                Position = position,
                MiddlePosition = math.mul(inverseRoot, knee.Position-accepted.RootPosition),
                MiddleTargetWeight = output.CrawlBlend,
                ContactNormal = math.rotate(inverseRoot, HitNormal(CrawlCycle.KneeHit(accepted, left), accepted.GroundNormal)),
                ContactDepth = output.CrawlBlend > 0f ? leg.MiddleContactDepth : 0f,
                TrailingDirection = trailing,
                Rotation = math.slerp(math.mul(inverseRoot, foot.Rotation),kneelingRotation,output.CrawlBlend),
                BendHint = bend,
                Weight = foot.Weight
            };
        }


        private const float CarryDropFraction = .5f, CarryOutFraction = .08f, CarryBackFraction = .2f,
            CarryFloorFraction = .2f, CarryReachFraction = .8f;

        private UHPALimbTarget CrawlHand(UHPALimbTarget baseline, in UHPAFootGaitOutput palm,
            in UHPALimbData arm, float side, in UHPAGaitInput accepted, quaternion inverseRoot)
        {
            float blend = output.CrawlBlend;
            if (blend <= 0f || baseline.Weight <= 0f) return baseline;
            var ground = side < 0 ? accepted.LeftPalmGroundHit : accepted.RightPalmGroundHit;
            float3 normal = math.rotate(inverseRoot, ground.Valid != 0
                ? math.normalizesafe(ground.Normal,accepted.GroundNormal) : accepted.GroundNormal);
            float3 bindPalm = math.rotate(arm.EndRotationInRoot,arm.PalmNormalLocal);
            quaternion rotation = math.mul(BurstTwoSegmentSolver.FromToRotation(bindPalm,-normal),arm.EndRotationInRoot);
            float depth = CrawlContact.PalmDepth(arm, body, settings);
            float3 palmOffset = CrawlContact.PalmOffset(rotation, arm.PalmNormalLocal, depth);
            float3 target = math.rotate(inverseRoot,palm.Position-accepted.RootPosition)-palmOffset;
            // Same shoulder model as the whole-body solve (spine/chest bend baked into the offset).
            float3 shoulder = body.HipsReference + output.PelvisOffsetInRoot
                + math.rotate(output.PelvisRotation, CrawlBodySolver.ShoulderLocal(body, side < 0));
            float3 walkTarget = shoulder+baseline.Position;
            // A swinging palm's path may pass beyond what the arm can physically reach from the
            // current shoulder; keep the wrist target on the reachable sphere (profile limit).
            float3 palmFromShoulder = target-shoulder;
            float reachLimit = CrawlBodySolver.MaximumArmDistance(arm);
            float span = math.length(palmFromShoulder);
            if (palm.Planted == 0 && span > reachLimit) target = shoulder+palmFromShoulder*(reachLimit/span);
            if (palm.Weight <= 0f)
            {
                // Held item: forearm forward under the chest, elbow back and out, hand clear of
                // the floor and inside the reach margin. Same shoulder estimate as the palm.
                float reach = arm.Reach;
                float3 carry = shoulder - normal*(CarryDropFraction*reach)
                    + new float3(side*CarryOutFraction*reach,0,-CarryBackFraction*reach);
                float3 groundInRoot = math.rotate(inverseRoot,(ground.Valid != 0 ? ground.Point : accepted.GroundPoint)
                    - accepted.RootPosition);
                float altitude = math.dot(carry-groundInRoot,normal);
                float minimum = CarryFloorFraction*reach;
                if (altitude < minimum) carry += normal*(minimum-altitude);
                float3 fromShoulder = carry-shoulder;
                float length = math.length(fromShoulder);
                float limit = CarryReachFraction*reach;
                if (length > limit) carry = shoulder+fromShoulder*(limit/length);
                float3 inward = new float3(-side,0,0);
                quaternion carryRotation = math.mul(BurstTwoSegmentSolver.FromToRotation(bindPalm,inward),arm.EndRotationInRoot);
                return new UHPALimbTarget
                {
                    Position = math.lerp(walkTarget,carry,blend),
                    Rotation = math.slerp(arm.EndRotationInRoot,carryRotation,blend),
                    BendHint = new float3(side*.8f,0,-.6f),
                    Weight = baseline.Weight
                };
            }
            return new UHPALimbTarget
            {
                Position = math.lerp(walkTarget,target,blend),
                ContactNormal = normal,
                // Only a planted palm is a floor contact; an airborne palm is a free hand target.
                ContactDepth = palm.Planted != 0 ? depth : 0f,
                Rotation = math.slerp(arm.EndRotationInRoot,rotation,blend),
                BendHint = new float3(side*.5f,0,-1),
                Weight = baseline.Weight
            };
        }

        /// <summary>Terrain §6b: a mantle palm on the top, palm down, fixed in the world (weight from the gait).
        /// The target is absolute in the root frame, so the spine bend does not move the palm; the walking
        /// arm it blends from is carried to the same frame through the posed shoulder (pelvis, spine, chest).
        /// A planted palm is a contact: the job keeps it on the surface.</summary>
        private UHPALimbTarget MantleHand(UHPALimbTarget baseline, in UHPAHandGaitOutput hand, in UHPALimbData arm,
            quaternion torso, float side, float3 palm, float weight, byte planted, in UHPAGaitInput accepted, quaternion inverseRoot)
        {
            if (weight <= 0f || baseline.Weight <= 0f) return baseline;
            float3 normal = math.rotate(inverseRoot, output.Mantle.PalmNormal);
            float depth = CrawlContact.PalmDepth(arm, body, settings);
            float3 wrist = math.rotate(inverseRoot, palm - accepted.RootPosition) + normal * depth;
            float3 shoulder = MantleCycle.ShoulderInRoot(body, arm, body.HipsReference + output.PelvisOffsetInRoot,
                output.PelvisRotation, torso);
            quaternion carried = math.mul(torso, output.PelvisRotation);
            quaternion walking = PalmOrientation.MedialInRoot(arm, hand.ElbowInRoot - arm.UpperReference,
                hand.TargetInRoot - arm.UpperReference, carried, side);
            float3 position = math.lerp(shoulder + baseline.Position, wrist, weight);
            float3 contactBend = new float3(side * .4f, 0, -1);
            float3 bend = output.Vault.Blend > 0f
                ? VaultCycle.ArmBend(baseline.BendHint, contactBend, position - shoulder, weight, side,
                    state.Vault.Seconds <= state.Vault.HandRelease ? state.Vault.ApproachArmBendAngle : state.Vault.ReturnArmBendAngle)
                : math.lerp(baseline.BendHint, contactBend, weight);
            return new UHPALimbTarget
            {
                Position = position,
                ContactNormal = normal,
                ContactDepth = planted != 0 ? depth : 0f,
                Rotation = math.slerp(walking, PalmOrientation.PalmDownInRoot(arm, normal), weight),
                // Elbows back and a little out while pressing on the ledge.
                BendHint = bend,
                Weight = baseline.Weight
            };
        }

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
