using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using DarkFantasy.Dialogue;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class LowerBunkerReviewBridge
    {
        private const string Output = "output/franks-lower-bunker";
        private const string CaptureState = "DarkFantasy.LowerBunker.Capture";
        private const string SaveHash = "DarkFantasy.LowerBunker.SceneHash";
        private const string AuditFile = Output + "/capture-state.txt";
        private static readonly string[] Commands = { "apply", "route-repair", "repair", "import", "preview", "place", "audit", "capture" };
        private static WorkerDialogueInteractor player;
        private static ConveyorLevel level;
        private static PlayerBodyMover mover;
        private static Camera camera;
        private static Vector3 originalPosition, origin;
        private static Quaternion originalRotation, originalGaze;
        private static CursorLockMode originalCursor;
        private static bool originalCursorVisible, originalRecoveryLook;
        private static int index, earliestFrame;
        private static double deadline;
        private static string awaiting;
        private static bool posed;

        static LowerBunkerReviewBridge()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += PlayModeChanged;
        }

        private static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string active = "capture";
            try
            {
                int state = SessionState.GetInt(CaptureState, 0);
                if (state == 1 && EditorApplication.isPlaying) { CaptureTick(); return; }
                if (state != 0 || EditorApplication.isPlayingOrWillChangePlaymode) return;
                foreach (string command in Commands)
                {
                    string request = Output + "/" + command + ".request";
                    if (!File.Exists(request)) continue;
                    active = command;
                    File.Delete(request);
                    Remove(Output + "/" + command + "-done.txt");
                    Remove(Output + "/" + command + "-error.txt");
                    switch (command)
                    {
                        case "apply": RequireScene(true); LowerBunkerPass.Apply(); SaveIfDirty(); break;
                        case "route-repair": RequireScene(true); LowerBunkerRouteRepairPass.Apply(); break;
                        case "repair": LowerBunkerCageInteriorRepairPass.Apply(); break;
                        case "import": LowerBunkerAccentImportPass.ImportAll(); break;
                        case "preview": LowerBunkerAccentImportPass.PreviewAll(); break;
                        case "place": RequireScene(true); LowerBunkerAccentImportPass.Place(); SaveIfDirty(); break;
                        case "audit": RequireScene(false); LowerBunkerPass.Audit(); break;
                        case "capture": BeginCapture(); return;
                    }
                    File.WriteAllText(Output + "/" + command + "-done.txt", DateTime.UtcNow.ToString("O"));
                    return;
                }
            }
            catch (Exception error)
            {
                ReportError(active, error);
                if (active == "capture" && SessionState.GetInt(CaptureState, 0) == 1) StopCapture(false);
            }
        }

        private static Scene RequireScene(bool clean)
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || (clean && scene.isDirty))
                throw new InvalidOperationException("The active scene must be saved FranksConveyor.");
            return scene;
        }

        private static void SaveIfDirty()
        {
            var scene = RequireScene(false);
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene))
                throw new IOException("Unable to save the active FranksConveyor.");
        }

        private static void BeginCapture()
        {
            var scene = RequireScene(true);
            if (!scene.GetRootGameObjects().Any(root => root.name == LowerBunkerPass.RootName))
                throw new InvalidOperationException("Install the lower bunker before taking Game View captures.");
            SessionState.SetString(SaveHash, HashScene());
            SessionState.SetInt(CaptureState, 1);
            ResetCapture();
            File.WriteAllText(AuditFile, "Actual Game View ScreenCapture, existing gameplay camera/renderer; temporary Play-only player poses.\n");
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            EditorApplication.isPlaying = true;
        }

        private static void CaptureTick()
        {
            if (!player) BindRuntime();
            var views = LowerBunkerPass.Viewpoints();
            if (awaiting != null)
            {
                if (!File.Exists(awaiting) || new FileInfo(awaiting).Length < 32)
                {
                    if (EditorApplication.timeSinceStartup > deadline)
                        throw new IOException("Game View did not write " + awaiting);
                    return;
                }
                awaiting = null;
                index++;
                posed = false;
            }

            if (index >= views.Length) { StopCapture(true); return; }
            var view = views[index];
            if (!posed)
            {
                Pose(view);
                return;
            }
            if (Time.frameCount < earliestFrame)
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Gameplay camera did not advance.");
                return;
            }

            if (!camera || !camera.isActiveAndEnabled || !DarkFantasy.Rendering.GameplayView.IsGameplayView(camera))
                throw new InvalidOperationException("The authored player Game View is no longer available.");
            string path = Output + "/" + view.name + ".png";
            Remove(path);
            string target = camera.targetTexture ? camera.targetTexture.width + "x" + camera.targetTexture.height : "screen";
            File.AppendAllText(AuditFile, $"{view.name}: feet={player.transform.position:F3} camera={camera.transform.position:F3} " +
                $"forward={camera.transform.forward:F3} goal={origin+view.look:F3} fov={camera.fieldOfView:F1} renderTarget={target}\n");
            ScreenCapture.CaptureScreenshot(path);
            awaiting = path;
            deadline = EditorApplication.timeSinceStartup + 8;
        }

        private static void BindRuntime()
        {
            var scene = RequireScene(false);
            var root = scene.GetRootGameObjects().Single(go => go.name == LowerBunkerPass.RootName);
            var interactor = UnityEngine.Object.FindObjectsByType<WorkerDialogueInteractor>(FindObjectsSortMode.None)
                .Single(candidate => candidate.gameObject.scene == scene && candidate.ViewCamera && candidate.ViewCamera.isActiveAndEnabled);
            var liveLevel = UnityEngine.Object.FindObjectsByType<ConveyorLevel>(FindObjectsSortMode.None)
                .Single(candidate => candidate.gameObject.scene == scene);
            var liveMover = interactor.GetComponent<PlayerBodyMover>();
            if (!liveMover || !liveMover.enabled || liveMover.Autopilot || interactor.IsTalking ||
                DarkFantasy.EventFocus.PlayerActionLocks.Blocks(interactor))
                throw new InvalidOperationException("Proof requires a free, locally controlled player with no active dialogue or action lock.");
            player = interactor;
            level = liveLevel;
            mover = liveMover;
            camera = interactor.ViewCamera;
            origin = root.transform.position;
            originalPosition = player.transform.position;
            originalRotation = player.transform.rotation;
            originalGaze = mover.RecoveryViewRotation;
            originalRecoveryLook = mover.RecoveryLookActive;
            originalCursor = Cursor.lockState;
            originalCursorVisible = Cursor.visible;
            var gameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (gameView != null) EditorWindow.GetWindow(gameView).Focus();
        }

        private static void Pose(LowerBunkerPass.View view)
        {
            Vector3 planned = origin + view.feet;
            var ground = Physics.RaycastAll(planned + Vector3.up*.30f, Vector3.down, .64f, ~0, QueryTriggerInteraction.Ignore)
                .Where(hit => hit.normal.y >= .55f && !hit.collider.transform.IsChildOf(player.transform))
                .OrderBy(hit => Mathf.Abs(hit.point.y - planned.y)).FirstOrDefault();
            if (!ground.collider) throw new InvalidOperationException("No nearby walkable support at " + view.name + ": " + planned);
            var feet = new Vector3(planned.x, ground.point.y + .055f, planned.z);
            level.Teleport(feet);
            var look = Quaternion.LookRotation(origin + view.look - (feet + Vector3.up*1.45f));
            player.transform.rotation = Quaternion.Euler(0,look.eulerAngles.y,0);
            mover.BeginRecoveryLook(look);
            Physics.SyncTransforms();
            earliestFrame = Time.frameCount + 12;
            deadline = EditorApplication.timeSinceStartup + 8;
            posed = true;
        }

        private static void RestoreRuntimePose()
        {
            if (!player || !level || !mover) return;
            level.Teleport(originalPosition);
            player.transform.rotation = originalRotation;
            if (originalRecoveryLook) mover.BeginRecoveryLook(originalGaze);
            else { mover.EndRecoveryLook(); mover.SetEventFocusLook(originalGaze); }
            Cursor.lockState = originalCursor;
            Cursor.visible = originalCursorVisible;
            Physics.SyncTransforms();
        }

        private static void StopCapture(bool success)
        {
            try { RestoreRuntimePose(); }
            catch (Exception error) { ReportError("capture", error); success = false; }
            finally
            {
                bool ownsActivePlay = EditorApplication.isPlayingOrWillChangePlaymode;
                SessionState.SetInt(CaptureState, ownsActivePlay ? (success ? 2 : 3) : 0);
                ResetCapture();
                if (ownsActivePlay) EditorApplication.isPlaying = false;
            }
        }

        private static void PlayModeChanged(PlayModeStateChange change)
        {
            int state = SessionState.GetInt(CaptureState, 0);
            if (change == PlayModeStateChange.ExitingPlayMode && state == 1)
            {
                try { RestoreRuntimePose(); }
                catch (Exception error) { ReportError("capture", error); }
                SessionState.SetInt(CaptureState, 3);
                ResetCapture();
                ReportError("capture", new InvalidOperationException("Capture interrupted before the ten Game View frames were written."));
            }
            if (change != PlayModeStateChange.EnteredEditMode || state == 0) return;
            SessionState.SetInt(CaptureState, 0);
            try
            {
                if (HashScene() != SessionState.GetString(SaveHash, ""))
                    throw new IOException("The saved FranksConveyor scene changed during capture. It was not overwritten.");
                File.AppendAllText(AuditFile, "Saved scene bytes unchanged during capture.\n");
                if (state == 2) File.WriteAllText(Output + "/capture-done.txt", DateTime.UtcNow.ToString("O"));
            }
            catch (Exception error) { ReportError("capture", error); }
        }

        private static string HashScene()
        {
            using var sha = SHA256.Create();
            using var stream = File.OpenRead(FranksConveyorBuilder.ScenePath);
            return Convert.ToBase64String(sha.ComputeHash(stream));
        }

        private static void ResetCapture()
        {
            player = null; level = null; mover = null; camera = null;
            index = 0; earliestFrame = 0; deadline = 0; awaiting = null; posed = false;
        }

        private static void ReportError(string command, Exception error)
        {
            Directory.CreateDirectory(Output);
            File.AppendAllText(Output + "/" + command + "-error.txt", DateTime.UtcNow.ToString("O") + "\n" + error + "\n");
            Debug.LogException(error);
        }

        private static void Remove(string path) { if (File.Exists(path)) File.Delete(path); }
    }
}
