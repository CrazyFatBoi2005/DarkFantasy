using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace DarkFantasy.EditorTools
{
    public static class AsciiCanvasValidation
    {
        public static void Build()
        {
            AsciiRendererPrefab.Rebuild();
            var previousMicrophoneDescription = PlayerSettings.iOS.microphoneUsageDescription;
            try
            {
            // Unity's macOS builder checks this shared usage string for the existing voice module.
            if (string.IsNullOrWhiteSpace(previousMicrophoneDescription))
                PlayerSettings.iOS.microphoneUsageDescription = "Optional in-game voice chat.";
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes=new[]{"Assets/Game/Scenes/Game/PortalFloor.unity"},
                locationPathName="output/ascii-runtime/AsciiSmoke.app",
                target=BuildTarget.StandaloneOSX,
                options=BuildOptions.Development
            });
            if(report.summary.result!=BuildResult.Succeeded) throw new Exception("Smoke build failed: "+report.summary.result);
            Debug.Log("ASCII_SMOKE_BUILD_OK");
            }
            finally { PlayerSettings.iOS.microphoneUsageDescription = previousMicrophoneDescription; }
        }
    }
}
