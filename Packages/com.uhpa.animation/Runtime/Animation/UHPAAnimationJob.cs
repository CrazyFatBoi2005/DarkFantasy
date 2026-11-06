using UHPA.Anatomy;
using UHPA.Baked;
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
                var upper = Handles[limb.UpperRole];
                var middle = Handles[limb.MiddleRole];
                var end = Handles[limb.EndRole];
                var geometry = new BurstLimbGeometry
                {
                    Root = upper.GetPosition(stream),
                    UpperLength = limb.UpperLength, LowerLength = limb.LowerLength,
                    UpperAxis = limb.UpperAxisLocal, LowerAxis = limb.LowerAxisLocal,
                    UpperRotation = upper.GetRotation(stream), LowerRotation = middle.GetRotation(stream),
                    FlexionLimitsRadians = limb.FlexionLimitsRadians
                };
                var worldTarget = new BurstLimbTarget
                {
                    Position = (target.PositionRelativeToUpper != 0 ? geometry.Root : Input.RootPosition)
                        + math.rotate(Input.RootRotation, target.Position),
                    Rotation = target.RotationRelativeToLower != 0
                        ? quaternion.identity : math.mul(Input.RootRotation, target.Rotation),
                    BendDirection = math.rotate(Input.RootRotation, target.BendHint)
                };
                var solution = BurstTwoSegmentSolver.Solve(geometry, worldTarget);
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
