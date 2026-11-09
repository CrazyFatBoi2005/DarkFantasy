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

        public UHPAGaitState State => state;
        public UHPAGaitOutput Output => output;
        public UHPAFootPivotOverride LeftPivots { get; }
        public UHPAFootPivotOverride RightPivots { get; }

        public UHPAGaitMotionSource(UHPARigData rig, in UHPAGaitSettings settings) : this(rig, settings, false) { }

        public UHPAGaitMotionSource(UHPARigData rig, in UHPAGaitSettings settings, bool nativeTraversal)
        {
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
                quaternion spineRotation = hasChest ? halfTorso : torso;
                quaternion chestRotation = hasChest ? halfTorso : quaternion.identity;
                if (output.Mantle.ReferenceBendWeight > 0f && state.Mantle.Plan.ReferenceDriven != 0)
                {
                    MantleReference.TorsoOffsets(state.Mantle.Plan, state.Mantle.Time, hasChest,
                        out var referenceSpine, out var referenceChest);
                    spineRotation = math.slerp(spineRotation, referenceSpine, output.Mantle.ReferenceBendWeight);
                    chestRotation = math.slerp(chestRotation, referenceChest, output.Mantle.ReferenceBendWeight);
                }
                pose = new UHPAPoseInput
                {
                    RootPosition = accepted.RootPosition,
                    RootRotation = accepted.RootRotation,
                    PelvisOffset = output.PelvisOffsetInRoot,
                    PelvisRotation = output.PelvisRotation,
                    SpineRotation = spineRotation,
                    ChestRotation = chestRotation,
                    NeckRotation = hasNeck ? halfHead : quaternion.identity,
                    HeadRotation = hasNeck ? halfHead : output.HeadRotation,
                    LeftLeg = Foot(output.LeftFoot, output.LeftKnee, body.LeftLeg, accepted, inverseRoot),
                    RightLeg = Foot(output.RightFoot, output.RightKnee, body.RightLeg, accepted, inverseRoot),
                    LeftArm = MantleHand(CrawlHand(Hand(output.LeftHand, body.LeftArm, torso,-1f), output.LeftPalm, body.LeftArm, -1f, accepted, inverseRoot),
                        output.LeftHand, body.LeftArm, torso, spineRotation, chestRotation, -1f, output.Mantle.LeftPalm, output.Mantle.LeftPalmWeight, output.Mantle.LeftPalmPlanted, accepted, inverseRoot),
                    RightArm = MantleHand(CrawlHand(Hand(output.RightHand, body.RightArm, torso,1f), output.RightPalm, body.RightArm, 1f, accepted, inverseRoot),
                        output.RightHand, body.RightArm, torso, spineRotation, chestRotation, 1f, output.Mantle.RightPalm, output.Mantle.RightPalmWeight, output.Mantle.RightPalmPlanted, accepted, inverseRoot),
                    ProceduralWeight = 1f
                };
            }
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
            // Terrain §6b and jumps: the knee bends about its hinge axis
            // (MantleCycle.KneeBend), which is defined for every ankle in the leg plane: the feet go far behind
            // and in front of the hips, where the gait's forward hint would line up with the leg and flip the knee.
            float3 bend = new float3(0, 0, 1);
            if (output.Mantle.KneeHingeWeight > 0f || state.Jump.Phase != UHPAJumpPhase.None)
            {
                float3 joint = body.HipsReference + output.PelvisOffsetInRoot
                    + math.mul(output.PelvisRotation, leg.UpperReference - body.HipsReference);
                bend = math.normalizesafe(math.lerp(bend, MantleCycle.KneeBend(leg, position - joint, output.PelvisRotation),
                    state.Jump.Phase != UHPAJumpPhase.None ? 1f : math.saturate(output.Mantle.KneeHingeWeight)), bend);
            }
            if (output.Mantle.ReferenceBendWeight > 0f)
            {
                float3 recorded = math.rotate(inverseRoot, left ? output.Mantle.LeftKneeHint : output.Mantle.RightKneeHint);
                bend = math.normalizesafe(math.lerp(bend, recorded, output.Mantle.ReferenceBendWeight), bend);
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
            quaternion torso, quaternion spineRotation, quaternion chestRotation, float side, float3 palm, float weight,
            byte planted, in UHPAGaitInput accepted, quaternion inverseRoot)
        {
            float lowerFollow = state.Mantle.Plan.ReferenceDriven != 0
                ? (state.Mantle.Active != 0 ? 1f : MantleCycle.S(state.Mantle.BlendOut)) : 0f;
            baseline.LowerBaseFollowWeight = lowerFollow;
            if (weight <= 0f || baseline.Weight <= 0f) return baseline;
            float3 normal = math.rotate(inverseRoot, output.Mantle.PalmNormal);
            float depth = CrawlContact.PalmDepth(arm, body, settings);
            float3 wrist = math.rotate(inverseRoot, palm - accepted.RootPosition) + normal * depth;
            float3 shoulder = state.Mantle.Plan.ReferenceDriven != 0 && (state.Mantle.Active != 0 || state.Mantle.BlendOut > 0f)
                ? PosedShoulder(arm, spineRotation, chestRotation)
                : MantleCycle.ShoulderInRoot(body, arm, body.HipsReference + output.PelvisOffsetInRoot,
                    output.PelvisRotation, torso);
            quaternion carried = math.mul(torso, output.PelvisRotation);
            quaternion walking = PalmOrientation.MedialInRoot(arm, hand.ElbowInRoot - arm.UpperReference,
                hand.TargetInRoot - arm.UpperReference, carried, side);
            float3 position = math.lerp(shoulder + baseline.Position, wrist, weight);
            if (state.Mantle.Active != 0 && state.Mantle.Plan.ReferenceDriven != 0
                && state.Mantle.Time < state.Mantle.Plan.Times.HandPlant)
                position = ReferenceEntryWrist(arm, side < 0f, shoulder, accepted.RootPosition, inverseRoot);
            float3 contactBend = new float3(side * .4f, 0, -1);
            float3 bend = output.Vault.Blend > 0f
                ? VaultCycle.ArmBend(baseline.BendHint, contactBend, position - shoulder, weight, side,
                    state.Vault.Seconds <= state.Vault.HandRelease ? state.Vault.ApproachArmBendAngle : state.Vault.ReturnArmBendAngle)
                : math.lerp(baseline.BendHint, contactBend, weight);
            quaternion palmDown = PalmOrientation.PalmDownInRoot(arm, normal);
            float orientationWeight = weight;
            if ((state.Mantle.Active != 0 || state.Mantle.BlendOut > 0f) && state.Mantle.Plan.ReferenceDriven != 0)
            {
                // The reference fingers face into the box. Align both calibrated hand axes, rather than
                // preserving an imported T/A-pose's lateral finger direction after merely turning palm-down.
                float3 fingerLocal = side * math.cross(arm.PalmThumbAxisLocal, arm.PalmNormalLocal);
                float3 finger = math.rotate(palmDown, fingerLocal);
                finger = math.normalizesafe(finger - normal * math.dot(finger, normal), new float3(0,0,1));
                float3 desired = math.normalizesafe(new float3(0,0,1) - normal * normal.z, finger);
                float angle = math.atan2(math.dot(normal, math.cross(finger, desired)), math.dot(finger, desired));
                palmDown = math.mul(quaternion.AxisAngle(normal, angle), palmDown);
                float3 worldReach = math.rotate(accepted.RootRotation, position - shoulder);
                float3 recorded = MantleReference.ArmBend(state.Mantle.Plan, state.Mantle.Time, arm, side < 0f, worldReach);
                orientationWeight *= MantleCycle.S(state.Mantle.Time / state.Mantle.Plan.Times.HandPlant);
                float bendWeight = weight * MantleCycle.S(state.Mantle.Time / MantleReference.HandReachApex(state.Mantle.Plan));
                bend = math.normalizesafe(math.lerp(baseline.BendHint, math.rotate(inverseRoot, recorded), bendWeight), baseline.BendHint);
            }
            return new UHPALimbTarget
            {
                Position = position,
                ContactNormal = normal,
                ContactDepth = planted != 0 ? depth : 0f,
                Rotation = math.slerp(walking, palmDown, orientationWeight),
                LowerBaseFollowWeight = lowerFollow,
                // Elbows back and a little out while pressing on the ledge.
                BendHint = bend,
                Weight = baseline.Weight
            };
        }

        private float3 PosedShoulder(in UHPALimbData arm, quaternion spineOffset, quaternion chestOffset)
        {
            // These are the same final offsets passed to the job, including the entry/exit torso blend.
            // The unblended reference shoulder is different before the hands plant.
            quaternion pelvis = output.PelvisRotation;
            quaternion spine = math.mul(spineOffset, pelvis);
            quaternion chest = math.mul(chestOffset, spine);
            return body.HipsReference + output.PelvisOffsetInRoot
                + math.rotate(pelvis, body.SpineReference - body.HipsReference)
                + math.rotate(spine, body.ChestReference - body.SpineReference)
                + math.rotate(chest, arm.UpperReference - body.ChestReference);
        }

        private float3 ReferenceEntryWrist(in UHPALimbData arm, bool left, float3 shoulder, float3 rootPosition,
            quaternion inverseRoot)
        {
            ref readonly var mantle = ref state.Mantle;
            ref readonly var plan = ref mantle.Plan;
            float time = mantle.Time;
            float depth = CrawlContact.PalmDepth(arm, body, settings);
            quaternion startTorso = math.mul(quaternion.RotateY(mantle.StartCounterYaw), quaternion.RotateX(mantle.StartLean));
            float3 startShoulderOffset = MantleCycle.ShoulderInRoot(body, arm, float3.zero,
                mantle.StartPelvisRotation, startTorso);
            float3 startShoulder = MantleCycle.PelvisPoint(plan, 0f) + mantle.StartHipOffset
                + math.rotate(plan.StartRotation, startShoulderOffset);
            float3 startWrist = (left ? mantle.StartLeftPalm : mantle.StartRightPalm) + plan.TopNormal * depth;
            float3 captured = math.rotate(inverseRoot, startWrist - startShoulder);
            float3 reference = math.rotate(inverseRoot, MantleReference.ArmReferenceReach(plan, time, arm, left));
            float3 referenceStart = math.rotate(inverseRoot, MantleReference.ArmReferenceReach(plan, 0f, arm, left));
            float3 referenceEnd = math.rotate(inverseRoot, MantleReference.ArmReferenceReach(plan, plan.Times.HandPlant, arm, left));
            // The offset belongs to the flat planted palm endpoint. The free hand follows the recorded
            // wrist curve while its orientation turns from the captured walking pose.
            float3 plantWrist = (left ? plan.LeftPalm : plan.RightPalm) + plan.TopNormal * depth;
            float3 destination = math.rotate(inverseRoot, plantWrist - rootPosition) - shoulder;
            float a = arm.UpperLength, b = arm.LowerLength;
            float margin = MantleReference.ContactMargin * plan.ReferenceLegLength;
            float near = math.sqrt(math.max(0f, a*a + b*b + 2f*a*b*math.cos(arm.FlexionLimitsRadians.y))) + margin;
            float far = math.sqrt(math.max(0f, a*a + b*b + 2f*a*b*math.cos(arm.FlexionLimitsRadians.x))) - margin;
            // Carry the measured FK waveform between captured and planted endpoints over the entire
            // approach. Restricting a large retarget rotation to apex→plant produced a short late sweep.
            float weight = MantleCycle.S(time / plan.Times.HandPlant);
            quaternion capturedCorrection = BurstTwoSegmentSolver.FromToRotation(referenceStart, captured);
            quaternion plantedCorrection = BurstTwoSegmentSolver.FromToRotation(referenceEnd, destination);
            quaternion warp = math.mul(math.slerp(quaternion.identity, plantedCorrection, weight),
                math.slerp(quaternion.identity, capturedCorrection, 1f - weight));
            float3 direction = math.rotate(warp, math.normalizesafe(reference, math.normalizesafe(captured, new float3(0, -1, 0))));
            float radius = math.length(reference)
                + (math.length(captured) - math.length(referenceStart)) * (1f - weight)
                + (math.length(destination) - math.length(referenceEnd)) * weight;
            return shoulder + direction * math.clamp(radius, near, far);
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
