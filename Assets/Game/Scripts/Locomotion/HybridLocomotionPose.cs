using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DarkFantasy.Locomotion
{
    /// <summary>Samples authored rotations on the rig's pose clock. Never moves the controller.</summary>
    public sealed class HybridLocomotionPose : IDisposable
    {
        private readonly Animator animator;
        private readonly Transform[] hierarchy;
        private readonly Vector3[] restPositions, savedPositions, savedScales;
        private readonly Quaternion[] restRotations, savedRotations, sampledRotations;
        private readonly bool[] humanBones;
        private readonly PlayableGraph graph;
        private readonly AnimationMixerPlayable mixer;
        private readonly AnimationClipPlayable walk, run;
        private readonly float walkLength, runLength, walkPeak, runPeak;
        private readonly bool previousRootMotion;
        private readonly AnimatorCullingMode previousCulling;
        private bool sampled;
        public float Weight { get; private set; }
        public float RunBlend { get; private set; }

        public HybridLocomotionPose(Animator animator, AnimationClip walking, AnimationClip running,
            Transform[] bones, Vector3[] positions, Quaternion[] rotations,
            SpringChain.BoneSpring[] additiveSprings = null)
        {
            this.animator = animator;
            hierarchy = bones;
            restPositions = positions;
            restRotations = rotations;
            int count = bones.Length;
            savedPositions = new Vector3[count];
            savedScales = new Vector3[count];
            savedRotations = new Quaternion[count];
            sampledRotations = new Quaternion[count];
            humanBones = new bool[count];
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                Transform bone = animator.GetBoneTransform((HumanBodyBones)i);
                int index = Array.IndexOf(bones, bone);
                if (bone != null && index >= 0) humanBones[index] = true;
            }
            // Springs can drive real skeleton bones omitted from the humanoid avatar (legacy Chest).
            // They also need a clean base, including at idle, before additive composition each frame.
            if (additiveSprings != null)
                foreach (var spring in additiveSprings)
                {
                    int index = Array.IndexOf(bones, spring.Bone);
                    if (spring.Bone != null && index >= 0) humanBones[index] = true;
                }
            previousRootMotion = animator.applyRootMotion;
            previousCulling = animator.cullingMode;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("Meshy hybrid locomotion");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, 2);
            walk = AnimationClipPlayable.Create(graph, walking);
            run = AnimationClipPlayable.Create(graph, running);
            walk.SetSpeed(0d);
            run.SetSpeed(0d);
            graph.Connect(walk, 0, mixer, 0);
            graph.Connect(run, 0, mixer, 1);
            AnimationPlayableOutput.Create(graph, "Base rotations", animator).SetSourcePlayable(mixer);
            walkLength = walking.length;
            runLength = running.length;
            SavePose();
            walkPeak = FindLeftSwingPeak(0, walkLength);
            runPeak = FindLeftSwingPeak(1, runLength);
            RestorePose();
        }

        // Align the two different source cycles by their left-foot lift, once per graph lifetime.
        private float FindLeftSwingPeak(int input, float length)
        {
            var left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            float best = float.MinValue, phase = 0f;
            mixer.SetInputWeight(0, input == 0 ? 1f : 0f);
            mixer.SetInputWeight(1, input == 1 ? 1f : 0f);
            for (int i = 0; i < 24; i++)
            {
                float t = i / 24f;
                walk.SetTime(t * length);
                run.SetTime(t * length);
                graph.Evaluate(0f);
                float lift = left.position.y - right.position.y;
                if (lift > best) { best = lift; phase = t; }
            }
            return phase;
        }

        public void Apply(float deltaTime, bool poseTick, float phase, float swingDuty,
            float speed, float walkSpeed, float runSpeed, bool grounded, float forwardAmount)
        {
            // Forward clips have no authored side/back steps; retain the proven procedural gait there.
            float desired = grounded ? Mathf.InverseLerp(.03f, .25f, speed)
                * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.15f, .8f, forwardAmount)) : 0f;
            Weight = Mathf.MoveTowards(Weight, desired, Mathf.Max(deltaTime, 0f) / .15f);
            float desiredRun = Mathf.InverseLerp(walkSpeed, Mathf.Max(walkSpeed + .01f, runSpeed), speed);
            RunBlend = Mathf.MoveTowards(RunBlend, desiredRun, Mathf.Max(deltaTime, 0f) / .18f);
            if (desired > 0f && (poseTick || !sampled))
            {
                SavePose();
                for (int i = 0; i < hierarchy.Length; i++)
                {
                    hierarchy[i].localPosition = restPositions[i];
                    hierarchy[i].localRotation = restRotations[i];
                }
                // First left step increments the planner to phase .5; the apex follows half a swing later.
                float plannerPeak = .5f + Mathf.Clamp(swingDuty, 0f, 1.9f) * .25f;
                walk.SetTime(Mathf.Repeat(phase + walkPeak - plannerPeak, 1f) * walkLength);
                run.SetTime(Mathf.Repeat(phase + runPeak - plannerPeak, 1f) * runLength);
                mixer.SetInputWeight(0, 1f - RunBlend);
                mixer.SetInputWeight(1, RunBlend);
                graph.Evaluate(0f);
                for (int i = 0; i < hierarchy.Length; i++) sampledRotations[i] = hierarchy[i].localRotation;
                RestorePose();
                sampled = true;
            }
            // Reapply a clean cached base EVERY frame; springs and IK never feed back into it.
            for (int i = 0; i < hierarchy.Length; i++)
                if (humanBones[i])
                {
                    hierarchy[i].localRotation = Quaternion.Slerp(restRotations[i], sampled ? sampledRotations[i] : restRotations[i], Weight);
                    // IK/hips wrote positions last frame; never accumulate their lateral sway.
                    hierarchy[i].localPosition = restPositions[i];
                }
        }

        private void SavePose()
        {
            for (int i = 0; i < hierarchy.Length; i++)
            {
                savedPositions[i] = hierarchy[i].localPosition;
                savedRotations[i] = hierarchy[i].localRotation;
                savedScales[i] = hierarchy[i].localScale;
            }
        }

        private void RestorePose()
        {
            for (int i = 0; i < hierarchy.Length; i++)
            {
                hierarchy[i].localPosition = savedPositions[i];
                hierarchy[i].localRotation = savedRotations[i];
                hierarchy[i].localScale = savedScales[i];
            }
        }

        public void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
            if (animator != null)
            {
                animator.applyRootMotion = previousRootMotion;
                animator.cullingMode = previousCulling;
            }
        }
    }
}
