using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Wardrobe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Fits gameplay wiring to the supplied native rig, without rewriting its skin weights.</summary>
    public static class GloomSproutSetup
    {
        public const string Folder = "Assets/Game/Art/Models/GloomSprout";
        public const string BasePath = Folder + "/GloomSprout.prefab";
        public const string MaterialPath = Folder + "/GloomSprout.mat";
        public const string TexturePath = Folder + "/GloomSprout_Albedo.png";
        public const string PlayerPath = "Assets/Game/Prefabs/NetPlayer.prefab";
        public static bool Available => AssetDatabase.LoadAssetAtPath<GameObject>(BasePath) != null;

        [MenuItem("Dark Fantasy/Gloom Sprout/Build Base And Integrate")]
        public static void BuildAndIntegrate()
        {
            RequireEditMode();
            GloomSproutMotionSetup.ConfigureImports();
            BuildBase();
            ToothSetup.BuildAssets();
            var prefab = PrefabUtility.LoadPrefabContents(PlayerPath);
            try { ApplyToHost(prefab); PrefabUtility.SaveAsPrefabAsset(prefab, PlayerPath); }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            // Open a separate additive scene. Never save/replace the user's active dirty scene.
            const string testPath = "Assets/Game/Scenes/Tests/DarkFantasy_Test.unity";
            var existing = SceneManager.GetSceneByPath(testPath);
            bool opened = !existing.IsValid() || !existing.isLoaded;
            var scene = opened ? EditorSceneManager.OpenScene(testPath, OpenSceneMode.Additive) : existing;
            try
            {
                if (!opened && scene.isDirty)
                    Debug.LogWarning("DarkFantasy_Test has unsaved edits; apply manually with the loaded-scene command.");
                else
                {
                    foreach (var host in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ProceduralRig>(true)).Select(r => r.gameObject).Distinct().ToArray())
                        ApplyToHost(host);
                    EditorSceneManager.SaveScene(scene);
                }
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
            AssetDatabase.SaveAssets();
            Debug.Log("GLOOM_SPROUT_INTEGRATED: native base, walk/run and get-up clips.");
        }

        [MenuItem("Dark Fantasy/Gloom Sprout/Apply To Loaded Scene")]
        public static void ApplyToLoadedScene()
        {
            RequireEditMode();
            if (!Available) throw new InvalidOperationException("Build the Gloom Sprout base first.");
            var scene = SceneManager.GetActiveScene();
            foreach (var host in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ProceduralRig>(true)).Select(r => r.gameObject).Distinct().ToArray())
                ApplyToHost(host);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        public static void BuildBase()
        {
            RequireEditMode();
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(GloomSproutMotionSetup.BaseModelPath);
            if (source == null) throw new InvalidDataException("Gloom Sprout Walking FBX is missing.");
            var textureImporter = AssetImporter.GetAtPath(TexturePath) as TextureImporter;
            if (textureImporter == null) throw new InvalidDataException("Gloom Sprout texture is missing.");
            textureImporter.textureType = TextureImporterType.Default;
            textureImporter.sRGBTexture = true;
            textureImporter.filterMode = FilterMode.Point;
            textureImporter.mipmapEnabled = true;
            textureImporter.maxTextureSize = 512;
            textureImporter.textureCompression = TextureImporterCompression.Uncompressed;
            textureImporter.wrapMode = TextureWrapMode.Clamp;
            textureImporter.SaveAndReimport();
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", 0f); material.SetFloat("_Smoothness", 0f);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            try
            {
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                instance.name = "GloomSprout";
                var rest = GloomSproutMotionSetup.BuildBindSkeleton(instance).ToDictionary(b => b.name);
                foreach (var bone in instance.GetComponentsInChildren<Transform>(true))
                    if (rest.TryGetValue(bone.name, out var bind))
                    {
                        bone.localPosition = bind.position;
                        bone.localRotation = bind.rotation;
                        bone.localScale = bind.scale;
                    }
                var animator = instance.GetComponent<Animator>();
                if (animator == null || animator.avatar == null || !animator.avatar.isHuman || !animator.avatar.isValid)
                    throw new InvalidDataException("Gloom Sprout needs a valid native Humanoid avatar.");
                animator.runtimeAnimatorController = null;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    skin.name = "ZombieBody";
                    skin.sharedMaterials = new[] { material };
                    skin.updateWhenOffscreen = true;
                }
                PrefabUtility.SaveAsPrefabAsset(instance, BasePath);
            }
            finally { Object.DestroyImmediate(instance); }
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
        }

        public static void ApplyToHost(GameObject host)
        {
            RequireEditMode();
            if (host == null) throw new ArgumentNullException(nameof(host));
            var rig = host.GetComponent<ProceduralRig>();
            if (rig == null) throw new InvalidOperationException("Host has no ProceduralRig.");
            var oldAnimator = host.GetComponentInChildren<Animator>(true);
            var oldSkin = oldAnimator != null ? oldAnimator.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            if (oldAnimator == null || oldSkin == null) throw new InvalidOperationException("Host needs a current skinned humanoid.");
            Animator animator;
            SkinnedMeshRenderer skin;
            bool replacing = oldAnimator.gameObject.name != "GloomSprout";
            if (replacing)
            {
                var replacement = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BasePath), host.transform);
                replacement.name = "GloomSprout";
                replacement.transform.localPosition = Vector3.zero;
                replacement.transform.localRotation = oldAnimator.transform.localRotation;
                animator = replacement.GetComponent<Animator>();
                skin = replacement.GetComponentInChildren<SkinnedMeshRenderer>(true);
                var map = MapHumanoid(oldAnimator, animator, oldSkin, skin);
                // Sockets keep their object identity (and any carried items) across replacement.
                if (PrefabUtility.IsPartOfPrefabInstance(oldAnimator.gameObject))
                    PrefabUtility.UnpackPrefabInstance(oldAnimator.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var sockets = oldAnimator.GetComponentsInChildren<WardrobeSocket>(true).Select(s => s.transform)
                    .Concat(oldAnimator.GetComponentsInChildren<Transform>(true).Where(t => t.name == "ItemSocket_R"))
                    .Distinct().ToArray();
                foreach (var socket in sockets) TransferSocket(socket, map);
                RemapReferences(host, map);
                Object.DestroyImmediate(oldAnimator.gameObject);
            }
            else { animator = oldAnimator; skin = oldSkin; }
            var metrics = RigMetrics.Measure(animator, skin);
            if (!metrics.IsValid) throw new InvalidDataException("Gloom Sprout rig metrics are invalid.");
            // Source origin is at the soles; measure rather than inheriting the old waist-pivot offset.
            animator.transform.localPosition += Vector3.up * metrics.RootToSole;
            ConfigureLocomotion(rig, animator, skin);
            EnsureGrip(host, animator, metrics);
            EnsureWardrobe(host, animator, metrics);
            ToothSetup.ConfigurePlayer(host);
            var controller = host.GetComponent<CharacterController>();
            if (controller != null)
            {
                float oldBottom = host.transform.position.y + controller.center.y - controller.height * .5f;
                controller.height = metrics.Height;
                controller.radius = Mathf.Max(metrics.StanceWidth * .5f, metrics.HeadSize * .5f);
                controller.skinWidth = Mathf.Min(controller.radius * .1f, .02f);
                controller.center = new Vector3(0f, metrics.Height * .5f - controller.skinWidth, 0f);
                controller.stepOffset = Mathf.Min(controller.stepOffset, metrics.Scaled(.35f));
                var position = host.transform.position; position.y = oldBottom + controller.skinWidth;
                host.transform.position = position;
            }
            if (host.GetComponent<PlayerRagdoll>() != null) RagdollBuilder.Build(host, animator, metrics);
            var recovery = host.GetComponent<PlayerRecovery>();
            if (recovery != null)
            {
                var so = new SerializedObject(recovery); var clips = so.FindProperty("clips"); clips.arraySize = 2;
                clips.GetArrayElementAtIndex(0).objectReferenceValue = GloomSproutMotionSetup.LoadClip("Stand_Up2");
                clips.GetArrayElementAtIndex(1).objectReferenceValue = GloomSproutMotionSetup.LoadClip("Stand_Up4");
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(host);
            if (PrefabUtility.IsPartOfPrefabInstance(host)) PrefabUtility.RecordPrefabInstancePropertyModifications(host);
        }

        internal static Dictionary<Object, Object> MapHumanoid(Animator oldAnimator, Animator animator, SkinnedMeshRenderer oldSkin, SkinnedMeshRenderer skin)
        {
            var map = new Dictionary<Object, Object> { [oldAnimator] = animator, [oldSkin] = skin,
                [oldAnimator.gameObject] = animator.gameObject, [oldAnimator.transform] = animator.transform };
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                // The original avatar omits Chest even though its hierarchy has that bone.
                // Preserve references to it (including scene-tuned springs) before deleting the old rig.
                var oldBone = ProceduralBenchSetup.FindBone(oldAnimator, (HumanBodyBones)i);
                var newBone = animator.GetBoneTransform((HumanBodyBones)i);
                if (oldBone == null || newBone == null) continue;
                map[oldBone] = newBone; map[oldBone.gameObject] = newBone.gameObject;
            }
            return map;
        }

        internal static void TransferSocket(Transform socket, Dictionary<Object, Object> map)
        {
            var anchor = socket.parent;
            while (anchor != null && !map.ContainsKey(anchor)) anchor = anchor.parent;
            if (anchor == null || !(map[anchor] is Transform target)) return;
            Vector3 local = anchor.InverseTransformPoint(socket.position);
            Quaternion rotation = Quaternion.Inverse(anchor.rotation) * socket.rotation;
            Vector3 worldScale = socket.lossyScale;
            Vector3 offsetMetres = Vector3.Scale(local, anchor.lossyScale);
            socket.SetParent(target, false);
            socket.localPosition = Divide(offsetMetres, target.lossyScale);
            socket.localRotation = rotation;
            socket.localScale = Divide(worldScale, target.lossyScale);
        }

        internal static void RemapReferences(GameObject host, Dictionary<Object, Object> map)
        {
            foreach (var component in host.GetComponentsInChildren<Component>(true))
            {
                if (component == null || map.ContainsValue(component) || component is Transform || component is Animator || component is SkinnedMeshRenderer) continue;
                var serialized = new SerializedObject(component);
                var property = serialized.GetIterator();
                while (property.Next(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue != null
                        && map.TryGetValue(property.objectReferenceValue, out Object value)) property.objectReferenceValue = value;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ConfigureLocomotion(ProceduralRig rig, Animator animator, SkinnedMeshRenderer skin)
        {
            var so = new SerializedObject(rig);
            so.FindProperty("animator").objectReferenceValue = animator;
            so.FindProperty("skin").objectReferenceValue = skin;
            so.FindProperty("walkingClip").objectReferenceValue = GloomSproutMotionSetup.LoadClip("Walking");
            so.FindProperty("runningClip").objectReferenceValue = GloomSproutMotionSetup.LoadClip("Running");
            ProceduralBenchSetup.MergeMissingSprings(so, animator);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void EnsureGrip(GameObject host, Animator animator, RigMetrics metrics)
        {
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var socket = hand.Find("ItemSocket_R");
            if (socket == null)
            {
                socket = new GameObject("ItemSocket_R").transform; socket.SetParent(hand, false);
                socket.localScale = Divide(Vector3.one, hand.lossyScale);
                socket.localPosition = Divide(Vector3.down * metrics.Scaled(.06f), hand.lossyScale);
            }
            var hands = host.GetComponent<ItemHands>();
            if (hands == null) return;
            var so = new SerializedObject(hands); so.FindProperty("rightSocket").objectReferenceValue = socket;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void EnsureWardrobe(GameObject host, Animator animator, RigMetrics metrics)
        {
            var slots = new[] { ("head", HumanBodyBones.Head), ("left-hand", HumanBodyBones.LeftHand),
                ("right-hand", HumanBodyBones.RightHand), ("left-foot", HumanBodyBones.LeftFoot),
                ("right-foot", HumanBodyBones.RightFoot), ("waist", HumanBodyBones.Hips),
                ("shoulders", HumanBodyBones.Chest), ("neck", HumanBodyBones.Neck),
                ("left-forearm", HumanBodyBones.LeftLowerArm), ("right-forearm", HumanBodyBones.RightLowerArm) };
            foreach (var (id, boneId) in slots)
            {
                if (animator.GetComponentsInChildren<WardrobeSocket>(true).Any(s => s.SlotId == id)) continue;
                var bone = animator.GetBoneTransform(boneId);
                var node = new GameObject("Wardrobe_" + id); node.transform.SetParent(bone, false);
                node.transform.localScale = Divide(Vector3.one, bone.lossyScale);
                if (id == "head") node.transform.position = bone.position + Vector3.up * metrics.HeadSize;
                node.AddComponent<WardrobeSocket>().SlotId = id;
            }
            var wardrobe = host.GetComponent<CharacterWardrobe>();
            if (wardrobe == null) wardrobe = host.AddComponent<CharacterWardrobe>();
            if (!wardrobe.Rebind(animator.transform)) throw new InvalidOperationException(wardrobe.LastError);
        }

        private static Vector3 Divide(Vector3 a, Vector3 b) => new Vector3(a.x / Safe(b.x), a.y / Safe(b.y), a.z / Safe(b.z));
        private static float Safe(float value) => Mathf.Abs(value) < .000001f ? 1f : value;
        private static void RequireEditMode() { if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before rebuilding the character."); }
    }
}
