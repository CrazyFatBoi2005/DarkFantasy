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
        private readonly Quaternion[] restRotations, savedRotations, sampledRotations, shownRotations;
        private readonly bool[] humanBones, smoothBones, armBones;
        private readonly Quaternion[] restModelRotations, sampledModelRotations, shownModelRotations, idleModelRotations;
        private readonly float idleElbowDegrees;
        private readonly int[] armSlots;
        private readonly int armCount, walkArmFrames, runArmFrames;
        private readonly Quaternion[] walkArmRotations, runArmRotations;
        private readonly PlayableGraph graph;
        private readonly AnimationMixerPlayable mixer;
        private readonly AnimationClipPlayable walk, run;
        private readonly float walkLength, runLength, walkPeak, runPeak;
        private readonly bool previousRootMotion;
        private readonly AnimatorCullingMode previousCulling;
        private bool sampled;
        private float runProgress;
        public float Weight { get; private set; }
        public float ArmWeight { get; private set; }
        public float RunBlend { get; private set; }
        public float ArmRunBlend { get; private set; }

        public HybridLocomotionPose(Animator animator, AnimationClip walking, AnimationClip running,
            Transform[] bones, Vector3[] positions, Quaternion[] rotations,
            SpringChain.BoneSpring[] additiveSprings = null, float idleElbowDegrees = 18f)
        {
            this.animator = animator;
            this.idleElbowDegrees = Mathf.Clamp(idleElbowDegrees, 0f, 60f);
            hierarchy = bones;
            restPositions = positions;
            restRotations = rotations;
            int count = bones.Length;
            savedPositions = new Vector3[count];
            savedScales = new Vector3[count];
            savedRotations = new Quaternion[count];
            sampledRotations = new Quaternion[count];
            humanBones = new bool[count];
            smoothBones = new bool[count];
            armBones = new bool[count];
            armSlots = new int[count];
            restModelRotations = new Quaternion[count];
            idleModelRotations = new Quaternion[count];
            sampledModelRotations = new Quaternion[count];
            shownModelRotations = new Quaternion[count];
            shownRotations = (Quaternion[])rotations.Clone();
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                Transform bone = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, (HumanBodyBones)i);
                int index = Array.IndexOf(bones, bone);
                if (bone != null && index >= 0)
                {
                    humanBones[index] = true;
                    var slot = (HumanBodyBones)i;
                    armBones[index] = slot == HumanBodyBones.LeftUpperArm || slot == HumanBodyBones.RightUpperArm
                        || slot == HumanBodyBones.LeftLowerArm || slot == HumanBodyBones.RightLowerArm
                        || slot == HumanBodyBones.LeftHand || slot == HumanBodyBones.RightHand;
                    smoothBones[index] = slot != HumanBodyBones.LeftUpperLeg && slot != HumanBodyBones.RightUpperLeg
                        && slot != HumanBodyBones.LeftLowerLeg && slot != HumanBodyBones.RightLowerLeg
                        && slot != HumanBodyBones.LeftFoot && slot != HumanBodyBones.RightFoot
                        && slot != HumanBodyBones.LeftToes && slot != HumanBodyBones.RightToes;
                }
            }
            // Springs can drive real skeleton bones omitted from the humanoid avatar (legacy Chest).
            // They also need a clean base, including at idle, before additive composition each frame.
            if (additiveSprings != null)
                foreach (var spring in additiveSprings)
                {
                    int index = Array.IndexOf(bones, spring.Bone);
                    if (spring.Bone != null && index >= 0)
                    {
                        if (!humanBones[index]) smoothBones[index] = true;
                        humanBones[index] = true;
                    }
                }
            int nextArmSlot = 0;
            for (int i = 0; i < count; i++)
                armSlots[i] = armBones[i] ? nextArmSlot++ : -1;
            armCount = nextArmSlot;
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
            for (int i = 0; i < count; i++)
            {
                hierarchy[i].localPosition = restPositions[i];
                hierarchy[i].localRotation = restRotations[i];
            }
            Quaternion inverseModel = Quaternion.Inverse(animator.transform.rotation);
            for (int i = 0; i < count; i++)
                restModelRotations[i] = idleModelRotations[i] = shownModelRotations[i] = inverseModel * hierarchy[i].rotation;
            RestorePose();
            walkPeak = FindLeftSwingPeak(0, walkLength);
            runPeak = FindLeftSwingPeak(1, runLength);
            walkArmFrames = Mathf.Max(2, Mathf.CeilToInt(walkLength * 60f));
            runArmFrames = Mathf.Max(2, Mathf.CeilToInt(runLength * 60f));
            walkArmRotations = BakeArmRotations(0, walkLength, walkArmFrames);
            runArmRotations = BakeArmRotations(1, runLength, runArmFrames);
            RestorePose();
        }

        // Align the two different source cycles by their left-foot lift, once per graph lifetime.
        private float FindLeftSwingPeak(int input, float length)
        {
            var left = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftFoot);
            var right = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightFoot);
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

        // Humanoid muscle retargeting may redistribute a half-turn between adjacent arm
        // joints. Blend the resulting model-space poses, not those unstable local factors.
        // A small 60 Hz table avoids two extra pure-clip graph evaluations every frame.
        private Quaternion[] BakeArmRotations(int input, float length, int frames)
        {
            var result = new Quaternion[frames * armCount];
            mixer.SetInputWeight(0, input == 0 ? 1f : 0f);
            mixer.SetInputWeight(1, input == 1 ? 1f : 0f);
            float leftScore = float.PositiveInfinity, rightScore = float.PositiveInfinity;
            var leftUpper = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftUpperArm);
            var leftLower = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftLowerArm);
            var leftHand = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftHand);
            var rightUpper = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightUpperArm);
            var rightLower = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightLowerArm);
            var rightHand = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightHand);
            for (int frame = 0; frame < frames; frame++)
            {
                double time = (double)frame / frames * length;
                walk.SetTime(time);
                run.SetTime(time);
                graph.Evaluate(0f);
                Quaternion inverseModel = Quaternion.Inverse(animator.transform.rotation);
                for (int i = 0; i < hierarchy.Length; i++)
                    if (armBones[i])
                        result[frame * armCount + armSlots[i]] = inverseModel * hierarchy[i].rotation;
                if (input == 0)
                {
                    CaptureRelaxedArm(result, frame, inverseModel, leftUpper, leftLower, leftHand, ref leftScore);
                    CaptureRelaxedArm(result, frame, inverseModel, rightUpper, rightLower, rightHand, ref rightScore);
                }
            }
            return result;
        }

        private void CaptureRelaxedArm(Quaternion[] table, int frame, Quaternion inverseModel,
            Transform upper, Transform lower, Transform hand, ref float bestScore)
        {
            if (upper == null || lower == null || hand == null) return;
            Vector3 reach = inverseModel * (hand.position - upper.position);
            float length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            Vector3 normalized = reach / Mathf.Max(length, .001f);
            float bend = Vector3.Angle(lower.position - upper.position, hand.position - lower.position);
            // Select an existing native pose near a hanging hand with a soft elbow. Taking the
            // whole arm chain from the same frame preserves the source's natural palm twist.
            bool left = upper == DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftUpperArm);
            var index = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            var little = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
            float palmForward = index != null && little != null
                ? (inverseModel * Vector3.Cross(index.position - hand.position, little.position - hand.position).normalized).z : 0f;
            // Hand position alone cannot distinguish a relaxed elbow from one bent backward.
            // Score the complete chain in character space, keeping its native joint rotations.
            Vector3 upperDirection = inverseModel * (lower.position - upper.position).normalized;
            Vector3 forearmDirection = inverseModel * (hand.position - lower.position).normalized;
            Vector3 armAxis = (hand.position - upper.position).normalized;
            Vector3 elbowOffset = inverseModel * Vector3.ProjectOnPlane(
                lower.position - upper.position, armAxis).normalized;
            // With a hanging arm and a soft forward bend, the elbow lies behind the
            // shoulder-to-hand chord. The opposite sign selects a reversed elbow.
            float reversedElbow = Mathf.Max(0f, elbowOffset.z);
            float backwardForearm = Mathf.Max(0f, upperDirection.z - forearmDirection.z);
            float score = normalized.x * normalized.x + normalized.z * normalized.z
                + reversedElbow * reversedElbow * 4f
                + backwardForearm * backwardForearm * 4f
                + palmForward * palmForward * .25f
                + Mathf.Pow((bend - idleElbowDegrees) / 45f, 2f) * .08f
                + Mathf.Max(normalized.y, 0f);
            if (score >= bestScore) return;
            bestScore = score;
            for (int i = 0; i < hierarchy.Length; i++)
                if (hierarchy[i] == upper || hierarchy[i] == lower || hierarchy[i] == hand)
                    idleModelRotations[i] = table[frame * armCount + armSlots[i]];
        }

        private Quaternion ArmRotation(Quaternion[] table, int frames, float phase, int slot)
        {
            float sample = Mathf.Repeat(phase, 1f) * frames;
            int first = Mathf.FloorToInt(sample);
            int second = (first + 1) % frames;
            return Quaternion.Slerp(table[first * armCount + slot], table[second * armCount + slot], sample - first);
        }

        public void Apply(float deltaTime, bool poseTick, float phase, float swingDuty,
            float speed, float walkSpeed, float runSpeed, bool grounded, float forwardAmount, float bodySmoothTime = .09f, float lateralWeight = 0f, bool immediateIdle = false)
        {
            if (immediateIdle) { Weight = ArmWeight = runProgress = 0f; }
            // Forward clips have no authored side/back steps; retain the proven procedural gait there.
            float desiredArms = grounded ? Mathf.InverseLerp(.03f, .25f, speed) : 0f;
            float desired = desiredArms
                * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.15f, .8f, forwardAmount));
            // Direction gates the forward leg/torso clip, not the relaxed elbows and palms.
            ArmWeight = Mathf.MoveTowards(ArmWeight, desiredArms, Mathf.Max(deltaTime, 0f) / .15f);
            Weight = Mathf.MoveTowards(Weight, desired, Mathf.Max(deltaTime, 0f) / .15f);
            float desiredRun = Mathf.InverseLerp(walkSpeed, Mathf.Max(walkSpeed + .01f, runSpeed), speed);
            // Ease both ends of the 0.3-second walk/run transition without restarting gait phase.
            runProgress = Mathf.MoveTowards(runProgress, desiredRun, Mathf.Max(deltaTime, 0f) / .3f);
            RunBlend = Mathf.SmoothStep(0f, 1f, runProgress);
            // Side-steps balance with relaxed arms rather than the full forward sprint pose.
            ArmRunBlend = RunBlend * Mathf.Lerp(1f, .15f, Mathf.Clamp01(lateralWeight));
            if (desiredArms > 0f && (poseTick || !sampled))
            {
                SavePose();
                for (int i = 0; i < hierarchy.Length; i++)
                {
                    hierarchy[i].localPosition = restPositions[i];
                    hierarchy[i].localRotation = restRotations[i];
                }
                // First left step increments the planner to phase .5; the apex follows half a swing later.
                float plannerPeak = .5f + Mathf.Clamp(swingDuty, 0f, 1.9f) * .25f;
                float walkPhase = Mathf.Repeat(phase + walkPeak - plannerPeak, 1f);
                float runPhase = Mathf.Repeat(phase + runPeak - plannerPeak, 1f);
                walk.SetTime(walkPhase * walkLength);
                run.SetTime(runPhase * runLength);
                mixer.SetInputWeight(0, 1f - RunBlend);
                mixer.SetInputWeight(1, RunBlend);
                graph.Evaluate(0f);
                for (int i = 0; i < hierarchy.Length; i++)
                {
                    sampledRotations[i] = hierarchy[i].localRotation;
                    if (armBones[i])
                        sampledModelRotations[i] = Quaternion.Slerp(
                            ArmRotation(walkArmRotations, walkArmFrames, walkPhase, armSlots[i]),
                            ArmRotation(runArmRotations, runArmFrames, runPhase, armSlots[i]), ArmRunBlend);
                }
                RestorePose();
                sampled = true;
            }
            float bodyBlend = bodySmoothTime > 0f
                ? 1f - Mathf.Exp(-Mathf.Max(deltaTime, 0f) / bodySmoothTime) : 1f;
            // Reapply a clean cached base EVERY frame; springs and IK never feed back into it.
            for (int i = 0; i < hierarchy.Length; i++)
                if (humanBones[i])
                {
                    Quaternion target = Quaternion.Slerp(restRotations[i], sampled ? sampledRotations[i] : restRotations[i], Weight);
                    float blend = smoothBones[i] ? bodyBlend : 1f;
                    // Filter our OWN clean base, never yesterday's spring/IK/carry result.
                    shownRotations[i] = Quaternion.Slerp(shownRotations[i], target, blend);
                    hierarchy[i].localRotation = shownRotations[i];
                    // IK/hips wrote positions last frame; never accumulate their lateral sway.
                    hierarchy[i].localPosition = restPositions[i];
                }
            // Native humanoid retargeting can move an almost-180-degree twist from one arm
            // joint to its child while preserving the actual hand pose. Filtering those LOCAL
            // rotations separately breaks the cancellation and swings the limb through space.
            // Filter clean model-space orientations instead, then apply in hierarchy order so
            // the parent never overwrites the child's final orientation. Controller yaw remains
            // outside this filter; the additive inertia pass still owns world-motion lag.
            Quaternion modelWorld = animator.transform.rotation;
            for (int i = 0; i < hierarchy.Length; i++)
                if (armBones[i])
                {
                    Quaternion idle = grounded ? idleModelRotations[i] : restModelRotations[i];
                    Quaternion target = Quaternion.Slerp(idle,
                        sampled ? sampledModelRotations[i] : idle, ArmWeight);
                    shownModelRotations[i] = Quaternion.Slerp(shownModelRotations[i], target, bodyBlend);
                    hierarchy[i].rotation = modelWorld * shownModelRotations[i];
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
