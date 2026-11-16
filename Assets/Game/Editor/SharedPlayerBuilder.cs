using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Cadence;
using DarkFantasy.Equipment;
using DarkFantasy.Locomotion;
using DarkFantasy.Wardrobe;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// One player for every game and test scene (owner decision, 16 November 2026). The shared prefab is the farm's
    /// co-op Watcher (its item holding, network layer and 8 fps rig) plus everything that lived on other player
    /// prefabs: the clip animation, the map and revive poses, the network equipment of the old zombie player, and
    /// the project-wide pose hold. Then every scene and asset that pointed at an old player points at this one, and
    /// the old player prefabs are deleted so there is one place to add the next feature.
    ///
    /// Batch: Unity -batchmode -quit -projectPath . -executeMethod DarkFantasy.EditorTools.SharedPlayerBuilder.BuildAll
    /// </summary>
    public static class SharedPlayerBuilder
    {
        public const string NetPlayerPath = "Assets/Game/Prefabs/NetPlayer.prefab";
        public const string WatcherPlayerPath = "Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab";
        public const string CastleLabPlayerPath = "Assets/Game/Data/Castle/CastleLabPlayer.prefab";
        public const string MapPlayerPath = "Assets/Game/MapLab/MapPlayer.prefab";
        public const string NoiseLabPlayerPath = "Assets/Game/Scenes/Tests/NoiseLabPlayer.prefab";
        public static readonly string[] OldPlayers = { NetPlayerPath, WatcherPlayerPath, CastleLabPlayerPath, MapPlayerPath, NoiseLabPlayerPath };

        [MenuItem("Dark Fantasy/Player/Build Shared Player And Use It Everywhere")]
        public static void BuildAll()
        {
            BuildPrefab();
            int scenes = UseEverywhere();
            int npcs = AddPoseHoldToCharacters();
            DeleteOldPlayers();
            AssetDatabase.SaveAssets();
            Debug.Log($"[SharedPlayer] Done: {scenes} scenes changed, {npcs} character prefabs got the 8 fps pose hold.");
        }

        // ------------------------------------------------------------------ the prefab

        [MenuItem("Dark Fantasy/Player/Build Shared Player Prefab")]
        public static void BuildPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(SharedPlayer.Path);
            try
            {
                var watcher = AssetDatabase.LoadAssetAtPath<GameObject>(WatcherPlayerPath);
                if (watcher != null)
                    foreach (var type in new[] { typeof(DarkFantasy.Map.WatcherMapPose), typeof(DarkFantasy.Skeleton.SkeletonRevivePose) })
                        CopyRootComponent(watcher, root, type);

                var set = AssetDatabase.LoadAssetAtPath<WatcherMotionSet>(WatcherClipAnimationBuilder.MotionSetPath);
                if (set == null) throw new System.InvalidOperationException("Watcher motion set is missing: " + WatcherClipAnimationBuilder.MotionSetPath);
                WatcherClipAnimationBuilder.Install(root, set);

                var zombie = AssetDatabase.LoadAssetAtPath<GameObject>(NetPlayerPath);
                var catalog = AssetDatabase.LoadAssetAtPath<EquipmentCatalog>(NetworkEquipmentSetup.CatalogPath);
                if (zombie != null && zombie.TryGetComponent<NetworkEquipment>(out var net))
                    catalog = new SerializedObject(net).FindProperty("catalog").objectReferenceValue as EquipmentCatalog ?? catalog;
                NetworkEquipmentSetup.ConfigurePlayer(root, catalog, ReadVisuals(zombie), true);

                if (root.GetComponent<NetworkObject>() == null) root.AddComponent<NetworkObject>();
                if (root.GetComponent<PoseCadenceHold>() == null) root.AddComponent<PoseCadenceHold>();

                var rig = root.GetComponent<ProceduralRig>();
                if (rig != null)
                {
                    var so = new SerializedObject(rig);
                    // The rig builds a continuous pose so the head camera stays smooth; PoseCadenceHold shows it at 8 fps after
                    // the camera has read it.
                    so.FindProperty("poseFps").intValue = 0;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                root.name = Path.GetFileNameWithoutExtension(SharedPlayer.Path);
                PrefabUtility.SaveAsPrefabAsset(root, SharedPlayer.Path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static WardrobeItem[] ReadVisuals(GameObject prefab)
        {
            if (prefab == null || !prefab.TryGetComponent<EquipmentVisuals>(out var view)) return new WardrobeItem[0];
            var array = new SerializedObject(view).FindProperty("appearances");
            var list = new List<WardrobeItem>();
            for (int i = 0; i < array.arraySize; i++)
                if (array.GetArrayElementAtIndex(i).objectReferenceValue is WardrobeItem item) list.Add(item);
            return list.ToArray();
        }

        private static void CopyRootComponent(GameObject from, GameObject to, System.Type type)
        {
            var source = from.GetComponent(type);
            if (source == null) return;
            var target = to.GetComponent(type) ?? to.AddComponent(type);
            EditorUtility.CopySerialized(source, target);
        }

        // ------------------------------------------------------------------ scenes and assets

        /// <summary>Every scene of the project that is not generated test output.</summary>
        public static IEnumerable<string> ProjectScenes()
            => AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Game" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !p.Contains("/Generated/"))
                .Distinct();

        [MenuItem("Dark Fantasy/Player/Use Shared Player In Every Scene")]
        public static int UseEverywhere()
        {
            var shared = AssetDatabase.LoadAssetAtPath<GameObject>(SharedPlayer.Path);
            var olds = OldPlayers.Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(g => g != null).ToArray();

            // Assets (network prefab lists, data, other prefabs) that point at an old player.
            foreach (var path in AssetDatabase.FindAssets("t:Object", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct())
            {
                if (!(path.EndsWith(".asset") || path.EndsWith(".prefab")) || OldPlayers.Contains(path) || path == SharedPlayer.Path) continue;
                if (!References(path, olds)) continue;
                if (path.EndsWith(".prefab"))
                {
                    var contents = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        if (RemapAll(contents.GetComponentsInChildren<Component>(true), olds, shared))
                            PrefabUtility.SaveAsPrefabAsset(contents, path);
                    }
                    finally { PrefabUtility.UnloadPrefabContents(contents); }
                }
                else
                {
                    bool changed = false;
                    foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                        if (o != null && Remap(o, olds, shared)) { changed = true; EditorUtility.SetDirty(o); }
                    if (changed) AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadMainAssetAtPath(path));
                }
            }

            int count = 0;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            foreach (var path in ProjectScenes())
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                if (UseInScene(scene, olds, shared)) { EditorSceneManager.SaveScene(scene); count++; }
            }
            if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            return count;
        }

        private static bool References(string path, GameObject[] olds)
        {
            var deps = AssetDatabase.GetDependencies(path, false);
            return olds.Any(o => deps.Contains(AssetDatabase.GetAssetPath(o)));
        }

        public static bool UseInScene(Scene scene, GameObject[] olds, GameObject shared)
        {
            bool changed = false;
            var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToList();

            // 1. Instances of an old player prefab become instances of the shared one.
            var instances = all.Where(g => PrefabUtility.IsOutermostPrefabInstanceRoot(g)
                                           && olds.Contains(PrefabUtility.GetCorrespondingObjectFromOriginalSource(g))).ToList();
            // 2. Players built into the scene by hand (a copy of the rig that is no prefab instance).
            var inline = all.Where(g => g.GetComponent<WatcherUhpaLocomotion>() != null && !PrefabUtility.IsPartOfPrefabInstance(g)).ToList();

            foreach (var old in instances.Concat(inline))
            {
                Swap(scene, old, shared);
                changed = true;
            }

            // 3. Fields that name an old player prefab (NetworkManager.PlayerPrefab, spawners).
            var components = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Component>(true));
            if (RemapAll(components, olds, shared)) changed = true;
            if (changed) EditorSceneManager.MarkSceneDirty(scene);
            return changed;
        }

        private static void Swap(Scene scene, GameObject old, GameObject shared)
        {
            var replacement = (GameObject)PrefabUtility.InstantiatePrefab(shared, scene);
            replacement.transform.SetParent(old.transform.parent, false);
            replacement.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation);
            replacement.transform.SetSiblingIndex(old.transform.GetSiblingIndex());
            replacement.SetActive(old.activeSelf);
            replacement.name = old.name;
            // Scene objects that pointed into the old player point at the same part of the new one.
            foreach (var c in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Component>(true)))
            {
                if (c == null || c.transform.IsChildOf(old.transform)) continue;
                var so = new SerializedObject(c);
                bool dirty = false;
                var it = so.GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                    var mapped = MapInto(it.objectReferenceValue, old, replacement);
                    if (mapped == null) continue;
                    it.objectReferenceValue = mapped;
                    dirty = true;
                }
                if (dirty) so.ApplyModifiedPropertiesWithoutUndo();
            }
            Object.DestroyImmediate(old);
        }

        private static bool RemapAll(IEnumerable<Component> components, GameObject[] olds, GameObject shared)
        {
            bool changed = false;
            foreach (var c in components)
                if (c != null && Remap(c, olds, shared)) changed = true;
            return changed;
        }

        private static bool Remap(Object target, GameObject[] olds, GameObject shared)
        {
            var so = new SerializedObject(target);
            bool changed = false;
            var it = so.GetIterator();
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                foreach (var old in olds)
                {
                    var mapped = MapInto(it.objectReferenceValue, old, shared);
                    if (mapped == null) continue;
                    it.objectReferenceValue = mapped;
                    changed = true;
                    break;
                }
            }
            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        /// <summary>The object in <paramref name="to"/> at the same place as <paramref name="o"/> in <paramref name="from"/>.</summary>
        private static Object MapInto(Object o, GameObject from, GameObject to)
        {
            Transform t = o is GameObject g ? g.transform : o is Component c ? c.transform : null;
            if (t == null || !t.IsChildOf(from.transform)) return null;
            string path = AnimationUtility.CalculateTransformPath(t, from.transform);
            var match = path.Length == 0 ? to.transform : to.transform.Find(path);
            if (match == null) match = to.transform;
            if (o is GameObject) return match.gameObject;
            var type = o.GetType();
            var same = t.GetComponents(type);
            int index = System.Array.IndexOf(same, o);
            var candidates = match.GetComponents(type);
            if (candidates.Length == 0) candidates = to.GetComponentsInChildren(type, true);
            return candidates.Length == 0 ? null : candidates[Mathf.Clamp(index, 0, candidates.Length - 1)];
        }

        // ------------------------------------------------------------------ 8 fps on every character

        /// <summary>A prefab is a character when its root animates bones: an Animator or the procedural rig.</summary>
        public static bool IsCharacter(GameObject root)
            => root.GetComponent<Animator>() != null || root.GetComponent<ProceduralRig>() != null;

        [MenuItem("Dark Fantasy/Player/Add 8 FPS Pose Hold To Every Character")]
        public static int AddPoseHoldToCharacters()
        {
            int count = 0;
            foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Game" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                if (path.Contains("/Generated/") || OldPlayers.Contains(path)) continue;
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || !IsCharacter(asset) || asset.GetComponent<PoseCadenceHold>() != null) continue;
                // A variant gets the hold from its base prefab.
                if (PrefabUtility.GetPrefabAssetType(asset) == PrefabAssetType.Variant)
                {
                    var basePrefab = PrefabUtility.GetCorrespondingObjectFromSource(asset);
                    if (basePrefab != null && IsCharacter(basePrefab)) continue;
                }
                var contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    contents.AddComponent<PoseCadenceHold>();
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    count++;
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
            }
            return count;
        }

        private static void DeleteOldPlayers()
        {
            foreach (var path in OldPlayers)
                if (AssetDatabase.LoadMainAssetAtPath(path) != null) AssetDatabase.DeleteAsset(path);
        }
    }
}
