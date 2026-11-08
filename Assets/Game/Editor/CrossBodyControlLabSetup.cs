using System;
using System.Linq;
using DarkFantasy.Skeleton;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class CrossBodyControlLabSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/CrossBodyControlLab.unity";
        [MenuItem("Dark Fantasy/Skeleton/Open Cross-Body Control Lab")]
        public static void Open()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play yourself before opening another scene."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) EditorSceneManager.OpenScene(ScenePath);
            else Build();
        }
        private static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before generating the separate lab.");
            var source = EditorSceneManager.OpenPreviewScene(SkeletonAssemblyLabSetup.ScenePath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                foreach (var root in source.GetRootGameObjects())
                {
                    var clone = Object.Instantiate(root); clone.name = root.name;
                    SceneManager.MoveGameObjectToScene(clone, scene);
                }
                var roots = scene.GetRootGameObjects();
                var world = roots.Select(r => r.GetComponent<SkeletonWorld>()).First(w => w);
                var oldLab = world.GetComponent<SkeletonAssemblyLab>(); if (oldLab) Object.DestroyImmediate(oldLab);
                var probe = world.GetComponent<SkeletonNetworkProbe>(); if (probe) Object.DestroyImmediate(probe);
                world.gameObject.AddComponent<SkeletonControlRouter>();
                var lab = world.gameObject.AddComponent<CrossBodyControlLab>();
                var players = roots.Select(r => r.GetComponent<SkeletonBody>()).Where(b => b).OrderBy(b => b.name).ToArray();
                // Keep original A/B identities first, turn the old assembly target into participant C.
                players = players.OrderBy(b => b.name == "Skeleton A" ? 0 : b.name == "Skeleton B" ? 1 : 2).ToArray();
                var settings = new SerializedObject(lab); var list = settings.FindProperty("players"); list.arraySize = players.Length;
                for (int i = 0; i < players.Length; i++)
                {
                    players[i].name = "Skeleton " + (char)('A' + i);
                    list.GetArrayElementAtIndex(i).objectReferenceValue = players[i];
                }
                settings.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.SaveScene(scene, ScenePath);
                Debug.Log("[DarkFantasy] Cross-body lab: three fixed player identities; original-body actions and owned-skull cameras.");
            }
            finally { EditorSceneManager.ClosePreviewScene(source); EditorSceneManager.CloseScene(scene, true); }
            EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
