using System;
using System.Linq;
using DarkFantasy.Skeleton;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DarkFantasy.EditorTools
{
    public static class WatcherGrabReactionSetup
    {
        public const string ClipPath = WatcherClipAnimationBuilder.OutputFolder + "/WatcherGrabReaction.anim";

        private static readonly HumanBodyBones[] Joints =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest,
            HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot
        };

        [MenuItem("Dark Fantasy/Watcher/Bake Grab Reaction")]
        public static void Bake()
        {
            var player = PrefabUtility.LoadPrefabContents(SharedPlayer.Path);
            var graph = PlayableGraph.Create("Watcher grab reaction bake");
            try
            {
                var model = player.GetComponent<SkeletonBody>().Model;
                var sampler = UnityEngine.Object.Instantiate(model.gameObject, player.transform);
                var retarget = sampler.GetComponent<Animator>();
                retarget.avatar = AssetDatabase.LoadAssetAtPath<Avatar>(WatcherClipAnimationBuilder.AvatarPath);
                retarget.applyRootMotion = false;
                retarget.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                retarget.Rebind();
                if (!retarget.isHuman) throw new InvalidOperationException("The Watcher clip avatar is required.");
                var joints = Joints.Select(retarget.GetBoneTransform).Where(joint => joint).ToArray();
                var paths = joints.Select(joint => AnimationUtility.CalculateTransformPath(joint, retarget.transform)).ToArray();
                var onPlayer = paths.Select(model.transform.Find).ToArray();
                if (onPlayer.Any(bone => !bone)) throw new InvalidOperationException("The Watcher motion avatar and the shared player have different rigs.");

                var flinch = ReadClip("Assets/Game/Art/Animations/Mixamo/zombie reaction hit.fbx");
                var hang = ReadClip(WatcherClipAnimationBuilder.MotionFolder + "/Falling Idle.fbx");
                var mixer = AnimationMixerPlayable.Create(graph, 2);
                var hitMotion = AnimationClipPlayable.Create(graph, flinch);
                var fallMotion = AnimationClipPlayable.Create(graph, hang);
                hitMotion.SetSpeed(0d);
                fallMotion.SetSpeed(0d);
                graph.Connect(hitMotion, 0, mixer, 0);
                graph.Connect(fallMotion, 0, mixer, 1);
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                AnimationPlayableOutput.Create(graph, "Sources", retarget).SetSourcePlayable(mixer);

                const int samples = 24;
                var curves = paths.Select(_ => new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve(), new AnimationCurve() }).ToArray();
                var previous = new Quaternion[joints.Length];
                for (int frame = 0; frame <= samples; frame++)
                {
                    float t = frame / (float)samples;
                    // A quick upper-body recoil gives way to the loose limbs of the air pose.
                    float hit = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.19f, .53f, t));
                    mixer.SetInputWeight(0, hit);
                    mixer.SetInputWeight(1, 1f - hit);
                    hitMotion.SetTime(flinch.length * Mathf.Lerp(.08f, .52f, Mathf.Clamp01(t / .38f)));
                    fallMotion.SetTime(hang.length * Mathf.Lerp(.06f, .55f, t));
                    graph.Evaluate(0f);
                    for (int i = 0; i < joints.Length; i++)
                    {
                        Quaternion rotation = joints[i].localRotation;
                        if (frame > 0 && Quaternion.Dot(previous[i], rotation) < 0f)
                            rotation = new Quaternion(-rotation.x, -rotation.y, -rotation.z, -rotation.w);
                        previous[i] = rotation;
                        for (int axis = 0; axis < 4; axis++) curves[i][axis].AddKey(t, rotation[axis]);
                    }
                }

                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
                if (!clip)
                {
                    clip = new AnimationClip { frameRate = samples };
                    AssetDatabase.CreateAsset(clip, ClipPath);
                }
                for (int i = 0; i < paths.Length; i++)
                    for (int axis = 0; axis < 4; axis++)
                        AnimationUtility.SetEditorCurve(clip,
                            EditorCurveBinding.FloatCurve(paths[i], typeof(Transform), "m_LocalRotation." + "xyzw"[axis]), curves[i][axis]);
                clip.EnsureQuaternionContinuity();
                graph.Destroy();
                UnityEngine.Object.DestroyImmediate(sampler);
                var pose = player.GetComponent<WatcherGrabReaction>() ?? player.AddComponent<WatcherGrabReaction>();
                var settings = new SerializedObject(pose);
                settings.FindProperty("reaction").objectReferenceValue = clip;
                var bones = settings.FindProperty("bones");
                bones.arraySize = onPlayer.Length;
                for (int i = 0; i < onPlayer.Length; i++) bones.GetArrayElementAtIndex(i).objectReferenceValue = onPlayer[i];
                settings.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(player, SharedPlayer.Path);
                EditorUtility.SetDirty(clip);
                AssetDatabase.SaveAssetIfDirty(clip);
                Debug.Log($"[DarkFantasy] Baked Watcher's grab reaction and bound {onPlayer.Length} joints on the shared player.");
            }
            finally
            {
                if (graph.IsValid()) graph.Destroy();
                PrefabUtility.UnloadPrefabContents(player);
            }
        }

        private static AnimationClip ReadClip(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(clip => !clip.name.StartsWith("__preview__", StringComparison.Ordinal));
    }
}
