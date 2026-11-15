using UnityEditor;
using UnityEditor.Build.Reporting;

namespace DarkFantasy.EditorTools
{
    public static class PlayerMapBuild
    {
        public static void BuildProbe()
        {
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            PlayerMapSetup.Build();
            string previousMicrophone = PlayerSettings.iOS.microphoneUsageDescription;
            try
            {
            PlayerSettings.iOS.microphoneUsageDescription = "Optional party voice chat.";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { PlayerMapSetup.ScenePath },
                locationPathName = "output/player-map/MapProbe.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Map probe build failed");
            }
            finally { PlayerSettings.iOS.microphoneUsageDescription = previousMicrophone; }
        }
    }
}
