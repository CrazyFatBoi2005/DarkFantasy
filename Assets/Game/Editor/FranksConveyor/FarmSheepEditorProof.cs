using System;
using System.Linq;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class FarmSheepEditorProof
    {
        static FarmSheepEditorProof()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-farm-sheep-proof") < 0) return;
            Application.logMessageReceived += OnProofLog;
        }

        public static void Run()
        {
            const string path = "Assets/Game/Scenes/FranksConveyor.unity";
            if (!EditorBuildSettings.scenes.Any(s => s.path == path && s.enabled))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(s => s.path != path)
                    .Append(new EditorBuildSettingsScene(path, true)).ToArray();
            EditorSceneManager.OpenScene(path);
            EditorApplication.isPlaying = true;
        }

        private static void OnProofLog(string line, string trace, LogType type)
        {
            if (line.StartsWith("[FarmSheepProof] FAIL:")) EditorApplication.delayCall += () => EditorApplication.Exit(1);
            if (line.StartsWith("[FarmSheepProof] PASS: whole flock delivered"))
            {
                // Give the final NetworkList update time to arrive at the peer before shutting down the host.
                double deadline = EditorApplication.timeSinceStartup + 3;
                void ExitAfterFlush()
                {
                    if (EditorApplication.timeSinceStartup < deadline) return;
                    EditorApplication.update -= ExitAfterFlush;
                    EditorApplication.Exit(0);
                }
                EditorApplication.update += ExitAfterFlush;
            }
        }
    }
}
