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
        // The mantle plan lives here, not in the state (see GaitCycle.Step with a hold).
        private UHPAMantlePlan mantleHold;
        private UHPAGaitOutput output;
        private float leftWallSwingScale = 1f, rightWallSwingScale = 1f;
        private float3 lastLeftWrist,lastRightWrist,previousLeftWrist,previousRightWrist;
        private float3 entryLeftVelocity,entryRightVelocity;
        private float previousWristSeconds;
        private byte wristHistory;


        /// <summary>Live readonly view, valid until the next Fill/Reset. Use a value local only when a snapshot is needed.</summary>
        public ref readonly UHPAGaitState State => ref state;
        /// <summary>The plan of the current or last mantle (what State.Mantle.Plan used to hold). Pass it to
        /// UHPATerrainProbes.Collect so the jump-flight preview can replay a mantle command.</summary>
        public ref readonly UHPAMantlePlan MantlePlan => ref mantleHold;
        public UHPATerrainFeedback TerrainFeedback => state.TerrainFeedback;
        public ref readonly UHPAGaitOutput Output => ref output;
        public UHPAFootPivotOverride LeftPivots { get; }
        public UHPAFootPivotOverride RightPivots { get; }

        public UHPAGaitMotionSource(UHPARigData rig, in UHPAGaitSettings settings) : this(rig, settings, false) { }

        public UHPAGaitMotionSource(UHPARigData rig, in UHPAGaitSettings settings, bool nativeTraversal)
        {
            UHPAObstaclePlanner.Warmup();
            UHPAObstacleRollPlanner.Warmup();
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
            mantleHold = default;
            leftWallSwingScale = rightWallSwingScale = 1f;
            output = default;
            wristHistory=0;previousWristSeconds=0f;
            entryLeftVelocity=entryRightVelocity=float3.zero;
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
            state.LeftObstacleCurve.PairPlan.Valid = state.RightObstacleCurve.PairPlan.Valid = 0;
            state.LeftObstacleCurve.RollCurve.Invalidate(); state.RightObstacleCurve.RollCurve.Invalidate();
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
                bool wasMantling=state.Mantle.Active!=0;
                using (StepMarker.Auto())
                    GaitCycle.Step(ref state, body, settings, input, ref mantleHold, out output, nativeTraversal);
                if(!wasMantling&&state.Mantle.Active!=0)
                {
                    entryLeftVelocity=wristHistory>=2&&previousWristSeconds>0f?(lastLeftWrist-previousLeftWrist)/previousWristSeconds:float3.zero;
                    entryRightVelocity=wristHistory>=2&&previousWristSeconds>0f?(lastRightWrist-previousRightWrist)/previousWristSeconds:float3.zero;
                }
                // Rejected samples preserve the gait's last accepted world pose and controller frame.
                var accepted = state.PreviousInput;
                quaternion inverseRoot = math.inverse(accepted.RootRotation);
                quaternion torso = math.mul(quaternion.RotateY(output.TorsoCounterYawRadians),
                    quaternion.RotateX(output.TorsoLeanRadians));
                quaternion halfTorso = math.slerp(quaternion.identity, torso, .5f);
                quaternion halfHead = math.slerp(quaternion.identity, output.HeadRotation, .5f);
                quaternion spineRotation = hasChest ? halfTorso : torso;
                quaternion chestRotation = hasChest ? halfTorso : quaternion.identity;
                if (output.Mantle.ReferenceBendWeight > 0f && mantleHold.ReferenceDriven != 0)
                {
                    MantleReference.TorsoOffsets(mantleHold, state.Mantle.Time, hasChest,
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
                ApplyLiveEntryHinge(ref pose,accepted);
                if(deltaTime>0f)
                {
                    previousLeftWrist=lastLeftWrist;previousRightWrist=lastRightWrist;
                    lastLeftWrist=WorldWrist(pose,pose.LeftArm,body.LeftArm);
                    lastRightWrist=WorldWrist(pose,pose.RightArm,body.RightArm);
                    previousWristSeconds=deltaTime;wristHistory=(byte)math.min(2,wristHistory+1);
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
            if (output.Mantle.ReferenceLegBendWeight > 0f)
            {
                float3 recorded = math.rotate(inverseRoot, left ? output.Mantle.LeftKneeHint : output.Mantle.RightKneeHint);
                bend = math.normalizesafe(math.lerp(bend, recorded, output.Mantle.ReferenceLegBendWeight), bend);
                float3 joint = body.HipsReference + output.PelvisOffsetInRoot
                    + math.mul(output.PelvisRotation, leg.UpperReference - body.HipsReference);
                bend = MantleCycle.LimitHipPole(leg, position - joint, bend, output.PelvisRotation,
                    settings.MantleHipFlexionDegrees);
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
            float lowerFollow = mantleHold.ReferenceDriven != 0
                ? (state.Mantle.Active != 0 ? 1f : MantleCycle.S(state.Mantle.BlendOut)) : 0f;
            baseline.LowerBaseFollowWeight = lowerFollow;
            if (weight <= 0f || baseline.Weight <= 0f)
            {
                // Hand goal driving may finish before the reference torso/clavicle fade. Keep its
                // evaluated shoulder origin so returning a walking hand cannot reset the clavicle.
                bool has=side<0f?body.HasLeftClavicle:body.HasRightClavicle;
                if(has&&output.Mantle.ReferenceBendWeight>0f&&mantleHold.ReferenceDriven!=0)
                    baseline.SetShoulderTarget(PosedShoulder(arm,spineRotation,chestRotation),1f);
                return baseline;
            }
            float3 normal = math.rotate(inverseRoot, output.Mantle.PalmNormal);
            float depth = CrawlContact.PalmDepth(arm, body, settings);
            float3 wrist = math.rotate(inverseRoot, palm - accepted.RootPosition) + normal * depth;
            float3 shoulder = mantleHold.ReferenceDriven != 0 && (state.Mantle.Active != 0 || state.Mantle.BlendOut > 0f)
                ? PosedShoulder(arm, spineRotation, chestRotation)
                : MantleCycle.ShoulderInRoot(body, arm, body.HipsReference + output.PelvisOffsetInRoot,
                    output.PelvisRotation, torso);
            quaternion carried = math.mul(torso, output.PelvisRotation);
            quaternion walking = PalmOrientation.MedialInRoot(arm, hand.ElbowInRoot - arm.UpperReference,
                hand.TargetInRoot - arm.UpperReference, carried, side);
            float3 position = math.lerp(shoulder + baseline.Position, wrist, weight);
            if (state.Mantle.Active != 0 && mantleHold.ReferenceDriven != 0
                && state.Mantle.Time < mantleHold.Times.HandPlant)
                position = ReferenceEntryWrist(arm, side < 0f, shoulder, accepted.RootPosition, inverseRoot);
            float3 contactBend = new float3(side * .4f, 0, -1);
            float3 bend = output.Vault.Blend > 0f
                ? VaultCycle.ArmBend(baseline.BendHint, contactBend, position - shoulder, weight, side,
                    state.Vault.Seconds <= state.Vault.HandRelease ? state.Vault.ApproachArmBendAngle : state.Vault.ReturnArmBendAngle)
                : math.lerp(baseline.BendHint, contactBend, weight);
            quaternion palmDown = PalmOrientation.PalmDownInRoot(arm, normal);
            float orientationWeight = weight;
            if ((state.Mantle.Active != 0 || state.Mantle.BlendOut > 0f) && mantleHold.ReferenceDriven != 0)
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
                float3 recorded = MantleReference.ArmBend(mantleHold, state.Mantle.Time, arm, side < 0f, worldReach);
                // Taller boxes flatten the hand earlier: the recorded reach still hangs the fingers ~45 degrees
                // down 0.15 s before the plant, which drives them into the corner of the box.
                float entry = MantleReference.EntryBlend(mantleHold,state.Mantle.Time);
                orientationWeight *= math.saturate(entry * (1f + 3f * MantleReference.ReferenceBlend(mantleHold)));
                float bendWeight = weight * MantleCycle.S(state.Mantle.Time / MantleReference.HandReachApex(mantleHold));
                bend = math.normalizesafe(math.lerp(baseline.BendHint, math.rotate(inverseRoot, recorded), bendWeight), baseline.BendHint);
            }
            var target = new UHPALimbTarget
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
            bool hasShoulder = side < 0f ? body.HasLeftClavicle : body.HasRightClavicle;
            if (hasShoulder && output.Mantle.ReferenceBendWeight > 0f && mantleHold.ReferenceDriven != 0)
                target.SetShoulderTarget(shoulder, 1f);
            return target;
        }

        private float3 PosedShoulder(in UHPALimbData arm, quaternion spineOffset, quaternion chestOffset)
        {
            // These are the same final offsets passed to the job, including the entry/exit torso blend.
            // The unblended reference shoulder is different before the hands plant.
            quaternion pelvis = output.PelvisRotation;
            quaternion spine = math.mul(spineOffset, pelvis);
            quaternion chest = math.mul(chestOffset, spine);
            return MantleReference.PosedShoulderInRoot(mantleHold, state.Mantle.Time, body, arm,
                body.HipsReference + output.PelvisOffsetInRoot, pelvis, spine, chest, output.Mantle.ReferenceBendWeight);
        }

        private float3 ReferenceEntryWrist(in UHPALimbData arm, bool left, float3 shoulder, float3 rootPosition,
            quaternion inverseRoot)
        {
            ref readonly var m=ref state.Mantle;ref readonly var p=ref mantleHold;
            float t=m.Time,depth=CrawlContact.PalmDepth(arm,body,settings);
            float3 current=MantleReference.Palm(p,t,left)+p.TopNormal*depth;
            if(t>=p.HandApexTime) return math.rotate(inverseRoot,current-rootPosition);
            float3 start=MantleReference.Palm(p,0f,left)+p.TopNormal*depth;
            float3 apex=MantleReference.Palm(p,p.HandApexTime,left)+p.TopNormal*depth;
            float3 captured=(left?m.StartLeftPalm:m.StartRightPalm)+p.TopNormal*depth;
            if(t<=0f) return math.rotate(inverseRoot,captured-rootPosition);
            float3 from=apex-start,to=apex-captured;
            float length=math.length(from),targetLength=math.length(to);
            quaternion rotation=BurstTwoSegmentSolver.FromToRotation(from,to);
            float scale=length>0f?targetLength/length:1f;
            float u=MantleReference.EntryPhase(p,t),u2=u*u,u3=u2*u;
            float3 point=captured+math.rotate(rotation,current-start)*scale;
            float3 incoming=MantleReference.EntryPalmTangent(p,p.HandApexTime,left,false);
            float3 outgoing=MantleReference.EntryPalmTangent(p,p.HandApexTime,left,true);
            point+=(u3-u2)*(outgoing-math.rotate(rotation,incoming)*scale);
            float phaseRate=MantleReference.EntryPhaseRateAtStart(p);
            float3 capturedRate=phaseRate>0f?(left?entryLeftVelocity:entryRightVelocity)/phaseRate:float3.zero;
            float3 sourceRate=MantleReference.EntryPalmTangent(p,0f,left,true);
            point+=(u3-2f*u2+u)*(capturedRate-math.rotate(rotation,sourceRate)*scale);
            return math.rotate(inverseRoot,point-rootPosition);
        }

        private float3 WorldWrist(in UHPAPoseInput pose,in UHPALimbTarget armTarget,in UHPALimbData arm)
        {
            float3 point=armTarget.Position;
            if(armTarget.PositionRelativeToUpper!=0) point+=PosedShoulder(arm,
                UHPAPoseInput.RotationOffset(pose.SpineRotation),UHPAPoseInput.RotationOffset(pose.ChestRotation));
            return pose.RootPosition+math.rotate(pose.RootRotation,point);
        }

        private void ApplyLiveEntryHinge(ref UHPAPoseInput pose,in UHPAGaitInput accepted)
        {
            ref readonly var p=ref mantleHold;
            if(p.ReferenceDriven==0||state.Mantle.Active==0) return;
            bool left=output.Mantle.LeftPalmWeight>0f&&pose.LeftArm.Weight>0f&&p.LeftPalmUsed!=0;
            bool right=output.Mantle.RightPalmWeight>0f&&pose.RightArm.Weight>0f&&p.RightPalmUsed!=0;
            if(!left&&!right) return;
            quaternion pelvis=pose.PelvisRotation;
            quaternion spineRotation=UHPAPoseInput.RotationOffset(pose.SpineRotation);
            quaternion chestRotation=UHPAPoseInput.RotationOffset(pose.ChestRotation);
            quaternion spineGlobal=math.mul(spineRotation,pelvis),chestGlobal=math.mul(chestRotation,spineGlobal);
            float3 hips=body.HipsReference+pose.PelvisOffset;
            float3 spine=hips+math.rotate(pelvis,body.SpineReference-body.HipsReference);
            float3 neck=spine+math.rotate(spineGlobal,body.ChestReference-body.SpineReference)
                +math.rotate(chestGlobal,body.NeckReference-body.ChestReference);
            float3 leftShoulder=PosedShoulder(body.LeftArm,spineRotation,chestRotation);
            float3 rightShoulder=PosedShoulder(body.RightArm,spineRotation,chestRotation);
            float3 worldHips=accepted.RootPosition+math.rotate(accepted.RootRotation,hips);
            float3 worldSpine=accepted.RootPosition+math.rotate(accepted.RootRotation,spine);
            float3 worldNeck=accepted.RootPosition+math.rotate(accepted.RootRotation,neck);
            float3 leftWrist=WorldWrist(pose,pose.LeftArm,body.LeftArm),rightWrist=WorldWrist(pose,pose.RightArm,body.RightArm);
            if(!MantleReference.TryLiveTrunkHinge(p,worldHips,worldSpine,worldNeck,
                accepted.RootPosition+math.rotate(accepted.RootRotation,leftShoulder),
                accepted.RootPosition+math.rotate(accepted.RootRotation,rightShoulder),leftWrist,rightWrist,left,right,out float angle)
                ||angle==0f) return;
            quaternion worldExtra=math.mul(p.Rotation,math.mul(quaternion.RotateX(angle),math.inverse(p.Rotation)));
            quaternion extra=math.mul(math.inverse(accepted.RootRotation),math.mul(worldExtra,accepted.RootRotation));
            output.Mantle.LiveTorsoHinge=angle;
            float3 finalNeckHip=(worldSpine-worldHips)+math.rotate(worldExtra,worldNeck-worldSpine);
            output.Mantle.Pitch=math.atan2(math.dot(finalNeckHip,p.Into),finalNeckHip.y);
            pose.SpineRotation=math.mul(extra,spineRotation);
            pose.ChestRotation=math.mul(extra,math.mul(chestRotation,math.inverse(extra)));
            pose.NeckRotation=math.mul(extra,math.mul(UHPAPoseInput.RotationOffset(pose.NeckRotation),math.inverse(extra)));
            pose.HeadRotation=math.mul(extra,math.mul(UHPAPoseInput.RotationOffset(pose.HeadRotation),math.inverse(extra)));
            if(pose.LeftArm.UsesShoulderTarget) pose.LeftArm.ShoulderPosition=spine+math.rotate(extra,leftShoulder-spine);
            if(pose.RightArm.UsesShoulderTarget) pose.RightArm.ShoulderPosition=spine+math.rotate(extra,rightShoulder-spine);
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
