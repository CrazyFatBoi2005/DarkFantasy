using System;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace DarkFantasy.EditorTools
{
    public static class FarmSheepBuild
    {
        [MenuItem("Dark Fantasy/Franks Conveyor/Build local sheep playtest (Mac)")]
        public static void Build()
        {
            string previous = PlayerSettings.iOS.microphoneUsageDescription;
            try { PlayerSettings.iOS.microphoneUsageDescription = "Voice chat with your party."; BuildApp(); }
            finally { PlayerSettings.iOS.microphoneUsageDescription = previous; }
        }

        private static void BuildApp()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Game/Scenes/FranksConveyor.unity" },
                locationPathName = "output/farm-coop-fixes/FranksFarm.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Farm playtest build: " + report.summary.result);
        }
    }
}
