using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace UHPA.Playground.Editor
{
    /// <summary>Deterministic PNG capture; explicitly exits batch Unity only after all fifteen clips finish.</summary>
    [InitializeOnLoad]
    public static class LabHealthyCapture
    {
        private const string PendingKey = "UHPA.HealthyCapture.Pending";
        private const string FolderKey = "UHPA.HealthyCapture.Folder";
        private const float StepSeconds = 1f / 60f;
        private static readonly int[] Routes = { 1, 3, 6, 2, 1 };
        private static readonly string[] RouteNames = { "walk", "run", "turn", "stop", "walk" };
        private static LabHealthyDemo demo;
        private static DamageRiskMatrix matrix;
        private static string rootFolder, clipFolder;
        private static int body, clip, frame, simulationFrame;
        private static bool capturing;

        static LabHealthyCapture()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("UHPA/Playground/Capture New Gait Matrix")]
        public static void CaptureNewGait()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Start capture from Edit Mode.");
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Capture requires a graphics device. Use -batchmode without -nographics.");
            LabHealthySceneSetup.Open();
            string folder = Path.GetFullPath(Path.Combine("output/uhpa/captures", "new-gait-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")));
            Directory.CreateDirectory(folder);
            SessionState.SetString(FolderKey, folder);
            SessionState.SetBool(PendingKey, true);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
            {
                try
                {
                    rootFolder = SessionState.GetString(FolderKey, "");
                    matrix = AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>(LabFixtureBuilder.MatrixPath);
                    demo = UnityEngine.Object.FindFirstObjectByType<LabHealthyDemo>();
                    if (matrix == null || matrix.Fixtures.Count != 3 || demo == null)
                        throw new InvalidOperationException("Healthy lab requires its three fixtures and LabHealthyDemo.");
                    demo.ManualStepping = true;
                    body = clip = 0;
                    capturing = true;
                    BeginClip();
                    EditorApplication.update += Advance;
                }
                catch (Exception exception) { Finish(exception); }
            }
            else if (state == PlayModeStateChange.ExitingPlayMode && capturing)
                Finish(new InvalidOperationException("Capture interrupted before completion."));
        }

        private static void BeginClip()
        {
            bool newPipeline = clip != 4;
            demo.SelectPipeline(newPipeline);
            demo.Select(body, Routes[clip]);
            demo.StartRun();
            if (!demo.Running)
                throw new InvalidOperationException(demo.LastFailure ?? "Could not start lab actor.");
            clipFolder = Path.Combine(rootFolder, body + "-" + SafeName(matrix.Fixtures[body].Name), (newPipeline ? "new-" : "old-") + RouteNames[clip]);
            demo.BeginCapture(clipFolder);
            simulationFrame = frame = 0;
            demo.RefreshViews(0);
            demo.CaptureFrame(frame++, 0);
        }

        private static void Advance()
        {
            if (!capturing || !EditorApplication.isPlaying)
                return;
            try
            {
                // Each editor update emits one 10 Hz frame after six 60 Hz simulation steps.
                for (int i = 0; i < 6 && simulationFrame < 480; i++)
                {
                    UnityEngine.Physics.SyncTransforms();
                    demo.Tick(StepSeconds);
                    simulationFrame++;
                }
                if (demo.LastFailure != null)
                    throw new InvalidOperationException(demo.LastFailure);
                demo.RefreshViews(.1f);
                if (simulationFrame < 480)
                    demo.CaptureFrame(frame++, simulationFrame * StepSeconds);
                else
                {
                    demo.StopRun();
                    Encode(clipFolder);
                    Debug.Log("[UHPA capture] PNG: " + clipFolder);
                    if (++clip == Routes.Length) { clip = 0; body++; }
                    if (body == matrix.Fixtures.Count) { Finish(null); return; }
                    BeginClip();
                }
            }
            catch (Exception exception) { Finish(exception); }
        }

        private static void Finish(Exception failure)
        {
            capturing = false;
            EditorApplication.update -= Advance;
            SessionState.SetBool(PendingKey, false);
            if (demo != null) demo.StopRun();
            if (failure != null) Debug.LogException(failure);
            else Debug.Log("[UHPA capture] Complete: " + rootFolder);
            if (Application.isBatchMode)
                EditorApplication.Exit(failure == null ? 0 : 1);
            else if (EditorApplication.isPlaying)
                EditorApplication.ExitPlaymode();
        }

        private static string SafeName(string value)
        {
            foreach (char invalid in Path.GetInvalidFileNameChars()) value = value.Replace(invalid, '_');
            return value;
        }

        private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";

        private static void Encode(string folder)
        {
            string arguments = "-hide_banner -loglevel error -n -framerate 10 -i " + Quote(Path.Combine(folder, "observer-%05d.png"))
                + " -framerate 10 -i " + Quote(Path.Combine(folder, "first-%05d.png"))
                + " -filter_complex hstack=inputs=2 -c:v libx264 -pix_fmt yuv420p " + Quote(Path.Combine(folder, "comparison.mp4"));
            File.WriteAllText(Path.Combine(folder, "ffmpeg-command.txt"), "ffmpeg " + arguments + Environment.NewLine);
            string executable = File.Exists("/opt/homebrew/bin/ffmpeg") ? "/opt/homebrew/bin/ffmpeg"
                : File.Exists("/usr/local/bin/ffmpeg") ? "/usr/local/bin/ffmpeg" : "ffmpeg";
            try
            {
                using (var process = Process.Start(new ProcessStartInfo(executable, arguments) { UseShellExecute = false, CreateNoWindow = true }))
                {
                    if (process == null) throw new InvalidOperationException("ffmpeg did not start.");
                    if (!process.WaitForExit(60000)) { process.Kill(); throw new TimeoutException("ffmpeg exceeded 60 seconds."); }
                    if (process.ExitCode != 0) throw new InvalidOperationException("ffmpeg exit code " + process.ExitCode);
                }
                Debug.Log("[UHPA capture] MP4: " + Path.Combine(folder, "comparison.mp4"));
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[UHPA capture] PNG sequence retained; run ffmpeg-command.txt. " + exception.Message);
            }
        }
    }
}
