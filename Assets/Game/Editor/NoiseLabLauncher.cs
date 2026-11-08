using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using DarkFantasy.Noise;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class NoiseLabLauncher
    {
        const string ScenePath = "Assets/Game/Scenes/Tests/NoiseLab.unity";
        const string RequestPath = "Temp/OpenNoiseLab.request";
        static NoiseLabLauncher()
        {
            if (File.Exists(RequestPath)) EditorApplication.delayCall += OpenRequested;
        }
        static void OpenRequested()
        {
            File.Delete(RequestPath);
            Open();
        }
        [MenuItem("Dark Fantasy/Labs/Open Noise Lab")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[NoiseLab] Stop Play Mode before opening the laboratory.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath);
            int missing = 0, sources = 0, listeners = 0, channels = 0, microphones = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var node in root.GetComponentsInChildren<Transform>(true))
                    missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject);
                sources += root.GetComponentsInChildren<NoiseEmitter>(true).Length;
                listeners += root.GetComponentsInChildren<NoiseListener>(true).Length;
                channels += root.GetComponentsInChildren<NoiseChannel>(true).Length;
                microphones += root.GetComponentsInChildren<NoiseLab>(true).Length;
            }
            Debug.Log($"[NoiseLab] Opened {scene.path}; missing scripts={missing}; sources={sources}; listeners={listeners}; channels={channels}; microphones={microphones}");
        }
    }
}
