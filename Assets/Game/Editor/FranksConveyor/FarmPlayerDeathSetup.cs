using System;
using System.Linq;
using DarkFantasy.Skeleton;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class FarmPlayerDeathSetup
    {
        [MenuItem("Dark Fantasy/Franks Conveyor/Connect player death and revival")]
        public static void Apply()
        {
            const string prefabPath = FarmWatcherHeadBindingPass.PrefabPath;
            const string meshFolder = "Assets/Game/Art/Watcher/FarmSkeletonParts";
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var prefab = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                SkeletonAssemblyLabSetup.ConfigureSkeletonRig(prefab, 1, meshFolder);
                if (!prefab.GetComponent<NetworkObject>()) prefab.AddComponent<NetworkObject>();
                if (!PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath))
                    throw new InvalidOperationException("Could not save the farm player prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }

            var scene = EditorSceneManager.OpenScene(FranksConveyorBuilder.ScenePath);
            var player = scene.GetRootGameObjects().Single(go =>
                go.name == "Player" && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go) == prefabPath);
            if (!player.GetComponent<SkeletonBody>()) throw new InvalidOperationException("Farm player did not inherit SkeletonBody.");
            var networkObjects = player.GetComponents<NetworkObject>();
            foreach (var extra in networkObjects.Where(PrefabUtility.IsAddedComponentOverride))
                if (networkObjects.Length > 1) Object.DestroyImmediate(extra);
            if (!Object.FindAnyObjectByType<SkeletonWorld>())
            {
                var authority = new GameObject("Farm skeleton authority");
                authority.AddComponent<NetworkObject>();
                authority.AddComponent<SkeletonWorld>();
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save FranksConveyor.");
            AssetDatabase.SaveAssets();
            Debug.Log("FARM_DEATH_SETUP_PASS: prefab skeleton rig and farm authority configured.");
        }
    }
}
