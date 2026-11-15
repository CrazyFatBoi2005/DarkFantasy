using System;
using DarkFantasy.Items;
using DarkFantasy.Map;
using DarkFantasy.Skeleton;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class WatcherActionSetup
    {
        public const string Player = "Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab";
        const string Art = "Assets/Game/Art/Watcher/Map/";

        public static void Apply()
        {
            var grip = AssetDatabase.LoadAssetAtPath<WatcherMapGrip>(Art + "FieldMapGrip.asset");
            if (!grip)
            {
                grip = ScriptableObject.CreateInstance<WatcherMapGrip>();
                AssetDatabase.CreateAsset(grip, Art + "FieldMapGrip.asset");
            }
            var paper = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "FieldMapPaper.png");
            if (!paper) throw new InvalidOperationException("Missing field map paper.");
            var prefab = PrefabUtility.LoadPrefabContents(Player);
            try
            {
                SetupPose(prefab, grip, paper);
                if (!prefab.GetComponent<SkeletonRevivePose>()) prefab.AddComponent<SkeletonRevivePose>();
                PrefabUtility.SaveAsPrefabAsset(prefab, Player);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }

            var stage = EditorSceneManager.OpenScene(GripWorkshopSetup.ScenePath);
            var lab = Object.FindAnyObjectByType<GripWorkshop>();
            if (!lab) throw new InvalidOperationException("Grip Workshop scene has no controller.");
            var labData = new SerializedObject(lab);
            var actor = ((Component)labData.FindProperty("player").objectReferenceValue).gameObject;
            labData.FindProperty("mapPose").objectReferenceValue = SetupPose(actor, grip, paper);
            labData.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(stage);
            EditorSceneManager.SaveScene(stage);
            AssetDatabase.SaveAssets();
            Debug.Log("WATCHER_ACTION_SETUP_OK");
        }

        static WatcherMapPose SetupPose(GameObject actor, WatcherMapGrip grip, Texture2D paper)
        {
            var pose = actor.GetComponent<WatcherMapPose>();
            if (!pose) pose = actor.AddComponent<WatcherMapPose>();
            pose.Configure(grip, paper);
            EditorUtility.SetDirty(pose);
            return pose;
        }
    }
}
