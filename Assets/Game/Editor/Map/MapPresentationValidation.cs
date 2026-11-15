using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static class MapPresentationValidation
    {
        public const string ScenePath = "Assets/Game/MapLab/PlayerMapPresentationLab.unity";
        [InitializeOnLoadMethod]
        private static void SuppressUnrelatedRelayDuringValidation()
        {
            if (!Application.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(), "--map-validation") < 0) return;
            // The package explicitly provides this test-bootstrap API to avoid unrelated relay
            // connection errors poisoning strict LogAssert checks. Normal editor use is unchanged.
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var relay = assembly.GetType("Unity.Relay.Editor.RelayService");
                if (relay == null) continue;
                relay.GetMethod("SuppressAutoStart", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.Invoke(null, null);
                break;
            }
        }

        [MenuItem("Dark Fantasy/Map/Prepare Presentation Lab")]
        public static void Prepare()
        {
            string rollback = "output/player-map/polish/rollback";
            Directory.CreateDirectory(rollback);
            foreach (string suffix in new[] { "", ".meta" })
            {
                string source = PlayerMapSetup.ScenePath + suffix;
                string backup = Path.Combine(rollback, Path.GetFileName(source));
                if (File.Exists(source) && !File.Exists(backup)) File.Copy(source, backup);
            }
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.OpenScene(PlayerMapSetup.ScenePath);
                if (!EditorSceneManager.SaveScene(scene, ScenePath, true)) throw new InvalidOperationException("Could not duplicate map lab");
                AssetDatabase.Refresh();
            }
            string original = AssetDatabase.AssetPathToGUID(PlayerMapSetup.ScenePath);
            string duplicate = AssetDatabase.AssetPathToGUID(ScenePath);
            if (string.IsNullOrEmpty(duplicate) || original == duplicate) throw new InvalidOperationException("Presentation lab must have a new GUID");
            var buildScenes = EditorBuildSettings.scenes.ToList();
            if (!buildScenes.Any(candidate => candidate.path == ScenePath && candidate.enabled))
            {
                buildScenes.RemoveAll(candidate => candidate.path == ScenePath);
                buildScenes.Add(new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = buildScenes.ToArray();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Map presentation: 1 lab copy, 1 original scene backup, B screen / A sheet.");
        }
        [MenuItem("Dark Fantasy/Map/Open Presentation Lab and Play")]
        public static void OpenAndPlay()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Prepare(); EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.ExecuteMenuItem("Window/General/Game"); EditorApplication.isPlaying = true;
        }
        public static void BuildWindows()
        {
            Prepare(); Directory.CreateDirectory("output/player-map/polish/build");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath }, locationPathName = "output/player-map/polish/build/MapPresentation.exe",
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Map presentation build failed");
            Debug.Log("[DarkFantasy] Map presentation: Windows Development build succeeded, 1 isolated scene.");
        }
    }
}
