using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace DarkFantasy.EditorTools
{
    public static class PortalProofBuild
    {
        public static void Build()
        {
            string previousMicrophone = PlayerSettings.iOS.microphoneUsageDescription;
            try
            {
                PlayerSettings.iOS.microphoneUsageDescription = "Voice chat with your party.";
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = "output/portal-proof/DarkFantasy.app",
                    target = BuildTarget.StandaloneOSX,
                    options = BuildOptions.Development
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new System.InvalidOperationException("Portal proof build failed: " + report.summary.result);
            }
            finally { PlayerSettings.iOS.microphoneUsageDescription = previousMicrophone; }
        }
    }
}
