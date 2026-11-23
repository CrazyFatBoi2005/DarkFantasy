using System.Linq;
using DarkFantasy.Frank;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DarkFantasy.EditorTools
{
    public static class FrankGrabClipBuilder
    {
        internal const string ClipPath = "Assets/Game/Art/Frank/FrankGrab.anim";

        [MenuItem("Dark Fantasy/Frank/Bake Grab Animation")]
        public static void Bake()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var graph = PlayableGraph.Create("Frank grab animation bake");
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FrankCharacterBuilder.PrefabPath);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var animator = instance.GetComponentInChildren<Animator>();
                var root = animator.transform;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var source = AssetDatabase.LoadAllAssetsAtPath("Assets/Game/Art/Animations/Mixamo/zombie punching.fbx")
                    .OfType<AnimationClip>().First(clip => !clip.name.StartsWith("__preview__"));
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph, "Humanoid source", animator);
                var motion = AnimationClipPlayable.Create(graph, source);
                motion.SetSpeed(0d);
                output.SetSourcePlayable(motion);
                graph.Evaluate(0f);

                var left = new Arm(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
                var right = new Arm(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
                Vector3 forward = root.forward;
                Vector3 outLeft = Vector3.ProjectOnPlane(left.Shoulder.position - right.Shoulder.position, Vector3.up).normalized;
                Vector3 restingPalm = left.Hand.position;
                Vector3 palmAtShoulder = left.Shoulder.position + forward * (.77f * left.Length) - Vector3.up * (.33f * left.Length);
                Vector3 raisedPalm = palmAtShoulder + Vector3.up * (.59f * left.Length);
                var torso = animator.GetBoneTransform(HumanBodyBones.Chest);
                using var handler = new HumanPoseHandler(animator.avatar, root);
                var pose = new HumanPose();
                handler.GetHumanPose(ref pose);
                Vector3 restBody = pose.bodyPosition;
                Quaternion restBodyRotation = pose.bodyRotation;
                const int frames = 48;
                var muscles = new Keyframe[HumanTrait.MuscleCount][];
                for (int i = 0; i < muscles.Length; i++) muscles[i] = new Keyframe[frames + 1];
                for (int frame = 0; frame <= frames; frame++)
                {
                    float t = (float)frame / frames;
                    float recoil = Ease(t, .62f, FrankCharacter.FaceHitFrame) * (1f - Ease(t, .79f, .96f));
                    motion.SetTime(source.length * Mathf.Lerp(.06f, .59f, recoil));
                    graph.Evaluate(0f);
                    if (torso) torso.rotation = Quaternion.AngleAxis(-13f * recoil, outLeft) * torso.rotation;

                    Vector3 palm = Vector3.Lerp(restingPalm, palmAtShoulder, Ease(t, .03f, FrankCharacter.GrabFrame));
                    palm = Vector3.Lerp(palm, raisedPalm, Ease(t, FrankCharacter.GrabFrame, .60f));
                    palm = Vector3.Lerp(palm, restingPalm, Ease(t, .82f, .99f));
                    left.Place(palm, outLeft - Vector3.up, Ease(t, .015f, .16f) * (1f - Ease(t, .92f, 1f)));

                    float cock = Ease(t, .49f, .67f) * (1f - Ease(t, .68f, FrankCharacter.FaceHitFrame));
                    Vector3 fist = right.Shoulder.position - outLeft * (.44f * right.Length) +
                        forward * (.27f * right.Length) - Vector3.up * (.13f * right.Length);
                    Vector3 face = left.Hand.position - outLeft * (.31f * left.Length) + Vector3.up * (.24f * left.Length) -
                        forward * (.12f * right.Length);
                    fist = Vector3.Lerp(fist, face, Ease(t, .68f, FrankCharacter.FaceHitFrame));
                    right.Place(fist, -outLeft - Vector3.up, Mathf.Max(cock, recoil));

                    handler.GetHumanPose(ref pose);
                    for (int i = 0; i < muscles.Length; i++) muscles[i][frame] = new Keyframe(t, pose.muscles[i]);
                }

                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
                if (!clip)
                {
                    clip = new AnimationClip { frameRate = frames };
                    AssetDatabase.CreateAsset(clip, ClipPath);
                }
                for (int i = 0; i < muscles.Length; i++) SetCurve(clip, HumanTrait.MuscleName[i], new AnimationCurve(muscles[i]));
                for (int i = 0; i < 3; i++) SetCurve(clip, "RootT." + "xyz"[i], AnimationCurve.Constant(0f, 1f, restBody[i]));
                for (int i = 0; i < 4; i++) SetCurve(clip, "RootQ." + "xyzw"[i], AnimationCurve.Constant(0f, 1f, restBodyRotation[i]));
                EditorUtility.SetDirty(clip);
                AssetDatabase.SaveAssets();
                FrankPresentationSetup.Bind();
                Debug.Log("[DarkFantasy] Baked Frank's shoulder reach, lift, strike and release into one humanoid clip.");
            }
            finally
            {
                graph.Destroy();
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void SetCurve(AnimationClip clip, string channel, AnimationCurve curve) =>
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), channel), curve);

        private static float Ease(float t, float start, float end) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, t));

        private readonly struct Arm
        {
            public readonly Transform Shoulder, Hand;
            public readonly float Length;
            private readonly Transform elbow;
            private readonly float upper, lower;

            public Arm(Animator animator, HumanBodyBones shoulder, HumanBodyBones forearm, HumanBodyBones hand)
            {
                Shoulder = animator.GetBoneTransform(shoulder);
                elbow = animator.GetBoneTransform(forearm);
                Hand = animator.GetBoneTransform(hand);
                upper = Vector3.Distance(Shoulder.position, elbow.position);
                lower = Vector3.Distance(elbow.position, Hand.position);
                Length = upper + lower;
            }

            public void Place(Vector3 goal, Vector3 bend, float weight)
            {
                if (weight <= 0f) return;
                Vector3 delta = Vector3.Lerp(Hand.position, goal, weight) - Shoulder.position;
                float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + .001f, Length - .001f);
                Vector3 axis = delta.normalized;
                Vector3 flex = Vector3.ProjectOnPlane(bend, axis).normalized;
                float along = (upper * upper + distance * distance - lower * lower) / (2f * distance);
                Vector3 joint = Shoulder.position + axis * along + flex * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
                Vector3 tip = Shoulder.position + axis * distance;
                Shoulder.rotation = Quaternion.FromToRotation(elbow.position - Shoulder.position, joint - Shoulder.position) * Shoulder.rotation;
                elbow.rotation = Quaternion.FromToRotation(Hand.position - elbow.position, tip - elbow.position) * elbow.rotation;
            }
        }
    }
}
