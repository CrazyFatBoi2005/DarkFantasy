using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Dialogue;
using DarkFantasy.Equipment;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Inspection;
using DarkFantasy.Interaction;
using DarkFantasy.Items;
using DarkFantasy.Skeleton;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

internal static class InteractionVolumeAuthoring
{
    private static readonly Type[] Targets =
    {
        typeof(HeldItem), typeof(ConveyorInteraction), typeof(FarmSheepActor),
        typeof(WorkerDialogueNpc), typeof(EquipmentPickup), typeof(NetworkCheckTarget),
        typeof(InspectableItem), typeof(QuestItemDoor), typeof(DarkFantasy.ArtifactTarget), typeof(DialogueSource), typeof(SkeletonBody)
    };

    [MenuItem("DarkFantasy/Interaction/Add Missing Aim Volumes to Selected Roots")]
    private static void AddToSelection()
    {
        foreach (var root in Selection.gameObjects)
        {
            AddUnder(root, true);
            if (root.scene.IsValid()) EditorSceneManager.MarkSceneDirty(root.scene);
        }
    }

    // Invoked for the one-time migration; can also be rerun after adding legacy content.
    public static void Migrate()
    {
        var targetNames = new HashSet<string>(Targets.Select(t => t.Name)) { nameof(FarmSheepRound) };
        var scriptGuids = AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets/Game/Scripts" })
            .Where(guid => targetNames.Contains(Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid))))
            .ToArray();
        var paths = new[] { "Assets/Game" };
        var prefabPaths = AssetDatabase.FindAssets("t:Prefab", paths).Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => ContainsTargetScript(path, scriptGuids)).ToArray();
        // Child source prefabs first, so containing prefabs inherit the new volume.
        Array.Sort(prefabPaths, (a, b) => AssetDatabase.GetDependencies(a).Length.CompareTo(AssetDatabase.GetDependencies(b).Length));
        foreach (var path in prefabPaths)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var changed = AddUnder(root, false);
                if (changed != 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    Debug.Log($"Interaction volumes: {changed} added to {path}");
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        var setup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            foreach (var path in AssetDatabase.FindAssets("t:Scene", paths).Select(AssetDatabase.GUIDToAssetPath)
                         .Where(path => ContainsTargetScript(path, scriptGuids)))
            {
                var scene = EditorSceneManager.OpenScene(path);
                int changed = scene.GetRootGameObjects().Sum(root => AddUnder(root, false));
                if (changed == 0) continue;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"Interaction volumes: {changed} added to {path}");
            }
        }
        finally
        {
            if (setup.Length > 0 && setup.All(scene => !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(setup);
        }
    }

    private static bool ContainsTargetScript(string path, IEnumerable<string> guids)
    {
        var yaml = File.ReadAllText(path);
        return guids.Any(guid => yaml.Contains(guid));
    }

    private static int AddUnder(GameObject root, bool undo)
    {
        int added = 0;
        var owners = new HashSet<Collider>();
        foreach (var type in Targets)
        foreach (var component in root.GetComponentsInChildren(type, true))
        {
            var physical = component is InspectableItem sheet ? sheet.InteractionSurface : InteractionVolume.FindPhysical(component);
            if (!physical || !owners.Add(physical)) continue;
            added += Add(component, physical, false, undo);
        }
        foreach (var round in root.GetComponentsInChildren<FarmSheepRound>(true))
        {
            var posts = new SerializedObject(round).FindProperty("healthyTiePosts");
            for (int i = 0; i < posts.arraySize; i++)
            {
                if (posts.GetArrayElementAtIndex(i).objectReferenceValue is BoxCollider post)
                    added += Add(post, post, true, undo);
            }
        }
        return added;
    }

    private static int Add(Component target, Collider physical, bool post, bool undo)
    {
        if (InteractionVolume.ForPhysical(physical)) return 0;
        var volume = target is HeldItem item ? item.EnsureInteractionVolume() : InteractionVolume.Ensure(target, physical);
        if (!volume) return 0;
        if (undo) Undo.RegisterCreatedObjectUndo(volume.gameObject, "Add Interaction Volume");
        if (post) volume.AddWorldPadding(new Vector3(.35f, .10f, .35f));
        return 1;
    }
}
