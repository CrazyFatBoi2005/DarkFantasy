using System;
using System.Linq;
using DarkFantasy.Equipment;
using DarkFantasy.Locomotion;
using DarkFantasy.Wardrobe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Uses already fitted project art; never generates replacement body or accessory meshes.</summary>
    public static class ItemMechanicsLabVisuals
    {
        private const string Art = "Assets/Game/Art/ClassAccessories/Items/";
        private static readonly string[] Slots = { "head", "torso", "left-hand", "right-hand", "left-foot", "right-foot", "waist" };
        private static readonly HumanBodyBones[] Bones = { HumanBodyBones.Head, HumanBodyBones.Spine,
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.Hips };

        public static string SourceFor(string itemId)
        {
            switch (itemId)
            {
                case "ScholarHat": case "FoolsHat": return "MageHat";
                case "HeavyBoot": return "StrongmanBootLeft";
                case "QuietBoot": return "StrongmanBoot";
                case "CursedBelt": case "ScribeBelt": return "RogueBelt";
                default: throw new ArgumentException("No real art is assigned to " + itemId);
            }
        }

        public static void CopyAppearance(WardrobeItem item, string sourceId)
        {
            var source = AssetDatabase.LoadAssetAtPath<WardrobeItem>(Art + sourceId + ".asset");
            if (source == null || source.Prefab == null) throw new InvalidOperationException("Missing fitted item: " + sourceId);
            if (item.SlotId != source.SlotId) throw new InvalidOperationException("Fitted item slot mismatch: " + item.name);
            // Gameplay modifiers and effect references belong to the lab item, not the art template.
            item.Prefab = source.Prefab; item.AttachmentMode = source.AttachmentMode;
            item.LocalPosition = source.LocalPosition; item.LocalEulerAngles = source.LocalEulerAngles;
            item.LocalScale = source.LocalScale;
            EditorUtility.SetDirty(item);
        }

        public static Transform AttachModel(GameObject actor)
        {
            var existing = actor.transform.Find("GloomSprout");
            if (existing != null) return existing;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GloomSproutSetup.BasePath);
            if (prefab == null) throw new InvalidOperationException("Gloom Sprout base prefab is missing.");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, actor.transform);
            model.name = "GloomSprout";
            var animator = model.GetComponent<Animator>();
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (animator == null || skin == null) throw new InvalidOperationException("Gloom Sprout rig is incomplete.");
            var metrics = RigMetrics.Measure(animator, skin);
            for (int i = 0; i < Slots.Length; i++)
            {
                if (model.GetComponentsInChildren<WardrobeSocket>(true).Any(s => s.SlotId == Slots[i])) continue;
                var bone = animator.GetBoneTransform(Bones[i]);
                if (bone == null) throw new InvalidOperationException("Missing attachment bone: " + Bones[i]);
                var socket = new GameObject("Wardrobe_" + Slots[i]).transform;
                socket.SetParent(bone, false);
                var scale = bone.lossyScale;
                socket.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
                if (Slots[i] == "head") socket.position = bone.position + Vector3.up * metrics.HeadSize;
                socket.gameObject.AddComponent<WardrobeSocket>().SlotId = Slots[i];
            }
            return model.transform;
        }

        [MenuItem("Dark Fantasy/Item Mechanics Lab/Use Existing Game Models")]
        public static void Upgrade()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = SceneManager.GetSceneByPath(ItemMechanicsLabSetup.ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ItemMechanicsLabSetup.ScenePath, OpenSceneMode.Additive);
            if (scene.isDirty) throw new InvalidOperationException("Save the lab's current edits before upgrading its visuals.");
            try
            {
                SceneManager.SetActiveScene(scene);
                var items = ItemMechanicsLabSetup.BuildItems();
                var players = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerCharacteristics>(true)).ToArray();
                foreach (var player in players)
                {
                    var model = AttachModel(player.gameObject);
                    var wardrobe = player.GetComponent<CharacterWardrobe>();
                    foreach (var old in wardrobe.GetEquippedItems().ToArray())
                        if (!items.Contains(old)) wardrobe.Unequip(old.SlotId);
                    if (!wardrobe.Rebind(model)) throw new InvalidOperationException(wardrobe.LastError);
                    // Delete only the known greybox children; preserve classes and other authored components.
                    foreach (string name in new[] { "Body", "Head" }.Concat(Slots))
                    {
                        var child = player.transform.Find(name);
                        if (child != null) Object.DestroyImmediate(child.gameObject);
                    }
                }
                var panel = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ItemMechanicsLab>(true)).Single();
                var so = new SerializedObject(panel);
                var array = so.FindProperty("items"); array.arraySize = items.Length;
                for (int i = 0; i < items.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                var camera = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true)).Single(c => c.CompareTag("MainCamera"));
                Frame(camera, players);
                var light = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Light>(true)).First();
                light.transform.rotation = Quaternion.Euler(35, 155, 0);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Cannot save lab scene.");
                AssetDatabase.SaveAssets();
                Debug.Log("[DarkFantasy] ItemMechanicsLab: 2 Gloom Sprout bodies and 6 real-art item variants; glove/garment placeholders excluded.");
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        public static void Frame(Camera camera, PlayerCharacteristics[] players)
        {
            var renderers = players.SelectMany(p => p.GetComponentsInChildren<SkinnedMeshRenderer>()).ToArray();
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            var target = bounds.center + Vector3.up * .12f;
            camera.transform.position = target + new Vector3(0, .1f, 5);
            camera.transform.LookAt(target);
            // Leave headroom for the fitted pointed hat and account for the narrow right-hand viewport.
            camera.orthographicSize = Mathf.Max(bounds.size.y * .85f, bounds.size.x / (2f * camera.aspect) * 1.15f);
        }
    }
}
