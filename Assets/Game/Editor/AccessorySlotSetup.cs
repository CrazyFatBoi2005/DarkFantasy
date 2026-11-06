using System;
using System.Linq;
using DarkFantasy.Wardrobe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static class AccessorySlotSetup
    {
        public static int Ensure(GameObject root)
        {
            int added = 0;
            foreach (var wardrobe in root.GetComponentsInChildren<CharacterWardrobe>(true))
            {
                if (wardrobe.ModelRoot == null) continue;
                var animator = wardrobe.ModelRoot.GetComponentInChildren<Animator>(true);
                if (animator == null) animator = wardrobe.ModelRoot.GetComponentInParent<Animator>();
                if (animator == null || !animator.isHuman) continue;
                var specs = new[] {
                    ("shoulders", HumanBodyBones.Chest, HumanBodyBones.Spine),
                    ("neck", HumanBodyBones.Neck, HumanBodyBones.Head),
                    ("left-forearm", HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftLowerArm),
                    ("right-forearm", HumanBodyBones.RightLowerArm, HumanBodyBones.RightLowerArm) };
                foreach (var (id, boneId, fallback) in specs)
                {
                    if (wardrobe.ModelRoot.GetComponentsInChildren<WardrobeSocket>(true).Any(s => s.SlotId == id)) continue;
                    var bone = animator.GetBoneTransform(boneId) ?? animator.GetBoneTransform(fallback);
                    if (bone == null) throw new InvalidOperationException("Missing bone for " + id);
                    var node = new GameObject("Wardrobe_" + id);
                    node.transform.SetParent(bone, false);
                    var scale = bone.lossyScale;
                    node.transform.localScale = new Vector3(Inverse(scale.x), Inverse(scale.y), Inverse(scale.z));
                    node.AddComponent<WardrobeSocket>().SlotId = id;
                    added++;
                }
            }
            return added;
        }

        private static float Inverse(float value) => Mathf.Abs(value) < .000001f ? 1 : 1 / value;

        [MenuItem("Dark Fantasy/Wardrobe/Add Approved Accessory Slots")]
        public static void Upgrade()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before updating slots.");
            int count = 0;
            const string prefabPath = "Assets/Game/Prefabs/NetPlayer.prefab";
            var prefab = PrefabUtility.LoadPrefabContents(prefabPath);
            try { int changed = Ensure(prefab); count += changed; if (changed > 0) PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath); }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            foreach (string name in new[] { "ItemMechanicsLab", "ClassAccessoriesDemo", "StrongmanBeltDemo", "SkinnedWardrobeDemo" })
            {
                string path = "Assets/Game/Scenes/Tests/" + name + ".unity";
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
                bool alreadyOpen = scene.IsValid() && scene.isLoaded;
                if (alreadyOpen && scene.isDirty) { Debug.LogWarning("[DarkFantasy] Unsaved scene skipped: " + path); continue; }
                if (!alreadyOpen) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    int changed = 0;
                    foreach (var root in scene.GetRootGameObjects()) changed += Ensure(root);
                    count += changed;
                    if (changed > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
                }
                finally { if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true); }
            }
            Debug.Log("[DarkFantasy] Added accessory sockets: " + count);
        }
    }
}
