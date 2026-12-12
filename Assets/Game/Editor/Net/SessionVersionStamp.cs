using System;
using System.Diagnostics;
using System.IO;
using DarkFantasy.Net;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using Debug = UnityEngine.Debug;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Supplies the Git commit for <see cref="SessionVersion"/>: directly in the editor, and as a
    /// temporary Resources text file during a player build. The file is removed again after the
    /// build and ignored by Git, so it never shows up as a change.
    /// </summary>
    sealed class SessionVersionStamp : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        const string StampPath = "Assets/Game/Resources/" + SessionVersion.StampResource + ".txt";

        public int callbackOrder => 0;

        [InitializeOnLoadMethod]
        static void StampEditor()
        {
            SessionVersion.EditorCommit = Commit();
            SessionVersion.ResetCache();
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            string commit = Commit();
            if (string.IsNullOrEmpty(commit))
            {
                Debug.LogWarning("[Sessions] No Git commit found; this build lists rooms by version " + UnityEngine.Application.version + " only.");
                return;
            }
            File.WriteAllText(StampPath, commit);
            AssetDatabase.ImportAsset(StampPath, ImportAssetOptions.ForceSynchronousImport);
            // A failed build never reaches OnPostprocessBuild; the build blocks the editor loop, so
            // this runs right after it ends either way.
            EditorApplication.delayCall += RemoveStamp;
        }

        public void OnPostprocessBuild(BuildReport report) => RemoveStamp();

        [InitializeOnLoadMethod]
        static void RemoveLeftoverStamp()
        {
            // A failed build skips the postprocess step; clear the file on the next domain load.
            EditorApplication.delayCall += RemoveStamp;
        }

        static void RemoveStamp()
        {
            if (File.Exists(StampPath)) AssetDatabase.DeleteAsset(StampPath);
        }

        static string Commit()
        {
            try
            {
                var start = new ProcessStartInfo("git", "rev-parse --short=12 HEAD")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Directory.GetCurrentDirectory()
                };
                using (var process = Process.Start(start))
                {
                    if (process == null) return "";
                    string output = process.StandardOutput.ReadToEnd().Trim();
                    if (!process.WaitForExit(3000) || process.ExitCode != 0) return "";
                    return output;
                }
            }
            catch (Exception)
            {
                return "";
            }
        }
    }
}
