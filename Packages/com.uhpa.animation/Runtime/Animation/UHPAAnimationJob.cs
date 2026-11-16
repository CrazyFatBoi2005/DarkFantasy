using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Gait;
using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Animations;

namespace UHPA.Animation
{
    [BurstCompile(FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.High)]
    public struct UHPAAnimationJob : IAnimationJob
    {
        [ReadOnly] public NativeArray<TransformStreamHandle> Handles;
        [ReadOnly] public NativeArray<byte> Present;
        [ReadOnly] public UHPABodyData Body;
        [ReadOnly] public NativeArray<UHPABoneData> Bones;
        public UHPAPoseInput Input;
        public NativeArray<UHPAJobDiagnostics> Diagnostics;
        [ReadOnly] public NativeArray<UHPALocalPose> BindPose;
        public NativeArray<UHPALocalPose> LastPose;
        // The parent can be an unmapped import helper; its scale is captured at bind, not inferred from roles.
        public float3 HipsParentScale;

        public void ProcessRootMotion(AnimationStream stream) { }

        public void ProcessAnimation(AnimationStream stream)
        {
            var diagnostic = Diagnostics[0];
            diagnostic.EvaluationCount++;
            // Limb telemetry describes this evaluation, including disabled or rejected input.
            // Rejected-packet counts survive evaluations and SetJobData replacements.
            diagnostic.UnreachableCount = 0;
            diagnostic.MaxLimbError = 0;
            diagnostic.ArmUnreachableCount = 0;
            diagnostic.MaxArmError = 0;
            diagnostic.LeftLegUnreachableCount = diagnostic.RightLegUnreachableCount = 0;
            diagnostic.MaxLeftLegError = diagnostic.MaxRightLegError = 0;
            Diagnostics[0] = diagnostic;
            if (Input.ProceduralWeight <= 0)
            {
                // Unwritten bound handles can use Avatar defaults rather than the last scene pose.
                // Keep the same ownership baseline at zero and at epsilon.
                WriteBindPose(stream);
                return;
            }
            if (!Input.IsFinite)
            {
                diagnostic.NonFiniteInputCount++;
                Diagnostics[0] = diagnostic;
                WriteLastPose(stream);
                return;
            }
            float weight = math.saturate(Input.ProceduralWeight);
            for (int i = 0; i < Handles.Length; i++)
            {
                if (Present[i] == 0)
                    continue;
                var handle = Handles[i];
                // Solve a full pose independent of the ownership weight. Blend once at the end,
                // so neither Avatar defaults nor last frame's partially blended output become input.
                handle.SetLocalPosition(stream, Bones[i].RestLocalPosition);
                handle.SetLocalRotation(stream, Bones[i].RestLocalRotation);
            }

            var hips = Handles[(int)BoneRole.Hips];
            quaternion hipsWorld = hips.GetRotation(stream);
            quaternion hipsLocal = hips.GetLocalRotation(stream);
            quaternion parentWorld = math.mul(hipsWorld, math.inverse(hipsLocal));
            // Input offsets are in the root's rotation frame; local translation additionally needs parent scale.
            float3 offsetWorld = math.rotate(Input.RootRotation, Input.PelvisOffset);
            float3 offsetLocal = math.rotate(math.inverse(parentWorld), offsetWorld) / HipsParentScale;
            hips.SetLocalPosition(stream, (float3)hips.GetLocalPosition(stream) + offsetLocal);
            quaternion deltaWorld = math.mul(math.mul(Input.RootRotation, Input.PelvisRotation), math.inverse(Input.RootRotation));
            quaternion desiredLocal = math.mul(math.inverse(parentWorld), math.mul(deltaWorld, hipsWorld));
            hips.SetLocalRotation(stream, desiredLocal);

            ApplyRotationOffset(stream, BoneRole.Spine, Input.SpineRotation);
            ApplyRotationOffset(stream, BoneRole.Chest, Input.ChestRotation);
            ApplyRotationOffset(stream, BoneRole.Neck, Input.NeckRotation);
            ApplyRotationOffset(stream, BoneRole.Head, Input.HeadRotation);

            for (int i = 0; i < 4; i++)
            {
                var target = Input.GetLimb((LimbId)i);
                if (target.Weight <= 0)
                    continue;
                // Avoid the throwing GetLimb fallback in the baked main-thread API inside Burst.
                UHPALimbData limb = i == 0 ? Body.LeftLeg : i == 1 ? Body.RightLeg : i == 2 ? Body.LeftArm : Body.RightArm;
                if (i >= 2 && target.UsesShoulderTarget)
                    ApplyShoulderTarget(stream, i == 2 ? BoneRole.LeftShoulder : BoneRole.RightShoulder,
                        limb.UpperRole, target);
                var upper = Handles[limb.UpperRole];
                var middle = Handles[limb.MiddleRole];
                var end = Handles[limb.EndRole];
                var geometry = new BurstLimbGeometry
                {
                    Root = upper.GetPosition(stream),
                    UpperLength = limb.UpperLength, LowerLength = limb.LowerLength,
                    UpperAxis = limb.UpperAxisLocal, LowerAxis = limb.LowerAxisLocal,
                    UpperRotation = upper.GetRotation(stream), LowerRotation = middle.GetRotation(stream),
                    FlexionLimitsRadians = limb.FlexionLimitsRadians,
                    BendAxisLocal = math.rotate(math.inverse(limb.UpperRotationInRoot), limb.BendDirectionInRoot)
                };
                var worldTarget = new BurstLimbTarget
                {
                    Position = (target.PositionRelativeToUpper != 0 ? geometry.Root : Input.RootPosition)
                        + math.rotate(Input.RootRotation, target.Position),
                    Rotation = target.RotationRelativeToLower != 0
                        ? quaternion.identity : math.mul(Input.RootRotation, target.Rotation),
                    BendDirection = math.rotate(Input.RootRotation, target.BendHint),
                    LowerBaseFollowWeight = target.LowerBaseFollowWeight
                };
                if (i >= 2 && target.ContactDepth <= 0f)
                {
                    // A non-contact hand target (swing, carry, airborne palm) cannot sit beyond the
                    // anatomical reach of the evaluated shoulder: keep it on the reach sphere, so
                    // Unreachable keeps meaning a contact the planner could not reach.
                    float3 fromRoot = worldTarget.Position - geometry.Root;
                    float limit = BurstTwoSegmentSolver.MaximumReach(geometry);
                    float span = math.length(fromRoot);
                    if (span > limit && span > 1e-6f) worldTarget.Position = geometry.Root + fromRoot * (limit / span);
                }
                var solution = BurstTwoSegmentSolver.Solve(geometry, worldTarget);
                if (i < 2 && !target.UsesShoulderTarget && target.MiddleTargetWeight > 0f)
                {
                    var kneeTarget = worldTarget;
                    kneeTarget.Position = Input.RootPosition + math.rotate(Input.RootRotation, target.MiddlePosition);
                    var crawl = BurstTwoSegmentSolver.SolveRollingKnee(geometry, kneeTarget,
                        math.rotate(Input.RootRotation, target.TrailingDirection),
                        math.rotate(Input.RootRotation,target.ContactNormal), target.ContactDepth);
                    float blend = math.saturate(target.MiddleTargetWeight);
                    if (crawl.Valid && solution.Valid)
                    {
                        solution.UpperRotation = math.slerp(solution.UpperRotation, crawl.UpperRotation, blend);
                        solution.LowerRotation = math.slerp(solution.LowerRotation, crawl.LowerRotation, blend);
                        solution.EndRotation = math.slerp(solution.EndRotation, crawl.EndRotation, blend);
                        solution.Error = math.lerp(solution.Error, crawl.Error, blend);
                        solution.Unreachable = blend >= 1f ? crawl.Unreachable : solution.Unreachable || crawl.Unreachable;
                    }
                    else solution.Valid = false;
                }
                if (!solution.Valid)
                {
                    diagnostic.NonFiniteInputCount++;
                    continue;
                }
                float limbWeight = math.saturate(target.Weight);
                // Capture all incoming world rotations before writing the ancestor; otherwise middle gets blended twice.
                quaternion incomingUpper = upper.GetRotation(stream);
                quaternion incomingMiddle = middle.GetRotation(stream);
                quaternion incomingEnd = end.GetRotation(stream);
                upper.SetRotation(stream, math.slerp(incomingUpper, solution.UpperRotation, limbWeight));
                middle.SetRotation(stream, math.slerp(incomingMiddle, solution.LowerRotation, limbWeight));
                quaternion endRotation = target.RotationRelativeToLower != 0
                    ? math.mul(solution.LowerRotation, target.Rotation) : solution.EndRotation;
                end.SetRotation(stream, math.slerp(incomingEnd, endRotation, limbWeight));
                // Knees roll on the shin (exact by construction); only palms need the floor pass.
                if (target.ContactDepth > 0f && i >= 2)
                {
                    // Use evaluated stream geometry: imported helper transforms and reach clamps
                    // can put the solved material point below an otherwise valid planner anchor.
                    float3 normal = math.normalizesafe(math.rotate(Input.RootRotation,target.ContactNormal),new float3(0,1,0));
                    float3 plane = i < 2 ? Input.RootPosition+math.rotate(Input.RootRotation,target.MiddlePosition)
                        : worldTarget.Position+CrawlContact.PalmOffset(worldTarget.Rotation,limb.PalmNormalLocal,target.ContactDepth);
                    for (int correction = 0; correction < 1; correction++)
                    {
                        float3 actualMiddle = middle.GetPosition(stream), actualEnd = end.GetPosition(stream);
                        quaternion actualEndRotation = end.GetRotation(stream);
                        float3 contact = i < 2 ? actualMiddle+CrawlContact.KneeOffset(actualEnd-actualMiddle,normal,target.ContactDepth)
                            : actualEnd+CrawlContact.PalmOffset(actualEndRotation,limb.PalmNormalLocal,target.ContactDepth);
                        float penetration = -math.dot(contact-plane,normal);
                        if (penetration <= 0f) break;
                        geometry.Root = upper.GetPosition(stream);
                        geometry.UpperRotation = upper.GetRotation(stream);
                        geometry.LowerRotation = middle.GetRotation(stream);
                        geometry.UpperLength = math.distance(geometry.Root,actualMiddle);
                        geometry.LowerLength = math.distance(actualMiddle,actualEnd);
                        geometry.UpperAxis = math.rotate(math.inverse(geometry.UpperRotation),math.normalizesafe(actualMiddle-geometry.Root));
                        geometry.LowerAxis = math.rotate(math.inverse(geometry.LowerRotation),math.normalizesafe(actualEnd-actualMiddle));
                        var corrected = worldTarget;
                        if (i < 2)
                        {
                            corrected.Position = plane;
                            solution = BurstTwoSegmentSolver.SolveMiddleContact(geometry,corrected,
                                math.rotate(Input.RootRotation,target.TrailingDirection),normal,target.ContactDepth);
                        }
                        else
                        {
                            corrected.Position = CrawlContact.Lift(actualEnd,contact,plane,normal);
                            solution = BurstTwoSegmentSolver.Solve(geometry,corrected);
                        }
                        if (!solution.Valid) break;
                        upper.SetRotation(stream,solution.UpperRotation);
                        middle.SetRotation(stream,solution.LowerRotation);
                        end.SetRotation(stream,solution.EndRotation);
                    }
                }
                if (solution.Unreachable)
                    diagnostic.UnreachableCount++;
                diagnostic.MaxLimbError = math.max(diagnostic.MaxLimbError, solution.Error);
                if (i == 0)
                {
                    if (solution.Unreachable) diagnostic.LeftLegUnreachableCount++;
                    diagnostic.MaxLeftLegError = solution.Error;
                }
                else if (i == 1)
                {
                    if (solution.Unreachable) diagnostic.RightLegUnreachableCount++;
                    diagnostic.MaxRightLegError = solution.Error;
                }
                else
                {
                    if (solution.Unreachable) diagnostic.ArmUnreachableCount++;
                    diagnostic.MaxArmError = math.max(diagnostic.MaxArmError, solution.Error);
                }
            }
            BlendAndCachePose(stream, weight);
            Diagnostics[0] = diagnostic;
        }

        private void ApplyShoulderTarget(AnimationStream stream, BoneRole role, int upperRole, in UHPALimbTarget target)
        {
            int index = (int)role;
            if (index >= Present.Length || Present[index] == 0 || target.ShoulderTargetWeight <= 0f)
                return;
            var shoulder = Handles[index];
            float3 pivot = shoulder.GetPosition(stream);
            float3 from = (float3)Handles[upperRole].GetPosition(stream) - pivot;
            float3 desired = Input.RootPosition + math.rotate(Input.RootRotation, target.ShoulderPosition) - pivot;
            quaternion incoming = shoulder.GetRotation(stream);
            // Only swing is specified by an origin target. Retain the incoming twist and the actual
            // clavicle length; no translations or measured limb lengths change. Global ownership is
            // blended once by BlendAndCachePose, just like the existing arm solve.
            quaternion rotation = math.mul(BurstTwoSegmentSolver.FromToRotation(from, desired), incoming);
            shoulder.SetRotation(stream, math.slerp(incoming, rotation, math.saturate(target.ShoulderTargetWeight)));
        }

        private void ApplyRotationOffset(AnimationStream stream, BoneRole role, quaternion offset)
        {
            int index = (int)role;
            if (index >= Present.Length || Present[index] == 0)
                return;
            var handle = Handles[index];
            quaternion worldOffset = math.mul(math.mul(Input.RootRotation,
                UHPAPoseInput.RotationOffset(offset)), math.inverse(Input.RootRotation));
            handle.SetRotation(stream, math.mul(worldOffset, (quaternion)handle.GetRotation(stream)));
        }

        private void BlendAndCachePose(AnimationStream stream, float weight)
        {
            for (int i = 0; i < Handles.Length; i++)
            {
                if (Present[i] == 0)
                    continue;
                var handle = Handles[i];
                var baseline = BindPose[i];
                var pose = new UHPALocalPose
                {
                    Position = math.lerp(baseline.Position, (float3)handle.GetLocalPosition(stream), weight),
                    Rotation = math.slerp(baseline.Rotation, (quaternion)handle.GetLocalRotation(stream), weight)
                };
                handle.SetLocalPosition(stream, pose.Position);
                handle.SetLocalRotation(stream, pose.Rotation);
                LastPose[i] = pose;
            }
        }

        private void WriteBindPose(AnimationStream stream)
        {
            for (int i = 0; i < Handles.Length; i++)
            {
                if (Present[i] == 0)
                    continue;
                var pose = BindPose[i];
                var handle = Handles[i];
                handle.SetLocalPosition(stream, pose.Position);
                handle.SetLocalRotation(stream, pose.Rotation);
                LastPose[i] = pose;
            }
        }

        private void WriteLastPose(AnimationStream stream)
        {
            for (int i = 0; i < Handles.Length; i++)
            {
                if (Present[i] == 0)
                    continue;
                var pose = LastPose[i];
                var handle = Handles[i];
                handle.SetLocalPosition(stream, pose.Position);
                handle.SetLocalRotation(stream, pose.Rotation);
            }
        }
    }
}
