using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DarkFantasy.Dialogue;
using DarkFantasy.EventFocus;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class FreightAndGreetingProof
    {
        private const string Output = "output/freight-and-greeting";
        private static readonly StringBuilder Report = new StringBuilder();
        private static IEnumerator<object> run;

        static FreightAndGreetingProof() => EditorApplication.update += Poll;

        private static void Poll()
        {
            string request = Output + "/proof.request";
            if (run == null && File.Exists(request))
            {
                File.Delete(request);
                Report.Clear();
                if (!EditorApplication.isPlaying) { Report.AppendLine("REFUSED: stable Play Mode required."); Save(); return; }
                run = Checks().GetEnumerator();
            }
            if (run == null) return;
            try
            {
                if (!EditorApplication.isPlaying) throw new InvalidOperationException("Play Mode ended during proof.");
                if (!run.MoveNext()) Finish();
            }
            catch (Exception error)
            {
                Report.AppendLine("FAIL: " + error);
                Finish();
                Debug.LogException(error);
            }
        }

        private static void Finish() { run.Dispose(); run = null; Save(); }
        private static void Save() { Directory.CreateDirectory(Output); File.WriteAllText(Output + "/result.txt", Report.ToString()); }
        private static void Check(bool value, string label)
        {
            if (!value) throw new InvalidOperationException(label);
            Report.AppendLine("PASS: " + label);
        }

        private static void Capture(string name)
        {
            string path = Output + "/" + name + ".png";
            Directory.CreateDirectory(Output);
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
        }

        private static IEnumerable<object> Checks()
        {
            var lift = UnityEngine.Object.FindFirstObjectByType<RuneFreightLift>();
            var level = UnityEngine.Object.FindFirstObjectByType<ConveyorLevel>();
            var input = UnityEngine.Object.FindFirstObjectByType<WorkerDialogueInteractor>();
            Check(lift && lift.AtUpper && !lift.IsMoving && level && level.Phase == ConveyorPhase.Arrival && input && input.ViewCamera,
                "fresh daytime FranksConveyor with lift at upper landing");
            var frank = UnityEngine.Object.FindObjectsByType<WorkerDialogueNpc>(FindObjectsSortMode.None).Single(npc => npc.name == FrankSurfaceDialoguePass.FrankName);
            var mover = input.GetComponent<PlayerBodyMover>();
            var body = input.GetComponent<CharacterController>();
            var gate = input.GetComponent<PlayerActionLocks>();
            var camera = input.ViewCamera;
            Check(mover && mover.enabled && !mover.Autopilot && body && body.enabled && gate && !gate.IsBlocked, "local controls available before proof");
            var initialPosition = input.transform.position;
            var initialRotation = input.transform.rotation;
            var initialView = camera.transform.rotation;
            var cursor = Cursor.lockState;
            bool cursorVisible = Cursor.visible;
            var gameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (gameView != null) EditorWindow.GetWindow(gameView).Focus();

            try
            {
                level.Teleport(lift.Cabin.position + Vector3.up * .1f);
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                foreach (var frame in Frames(5)) yield return frame;
                foreach (bool up in new[] { false, true })
                {
                    Vector3 relativeBefore = input.transform.position - lift.Cabin.position;
                    Vector3 cabinBefore = lift.Cabin.position;
                    Quaternion gazeBefore = camera.transform.rotation;
                    Check(lift.Request(up), up ? "return trip requested" : "down trip requested");
                    mover.Autopilot = true;
                    mover.AutoMove = new Vector2(up ? -.5f : .5f, 0);
                    mover.AutoTurn = up ? -.4f : .4f;
                    float motionEnd = Time.time + .6f;
                    double deadline = EditorApplication.timeSinceStartup + 5;
                    while (Time.time < motionEnd)
                    {
                        if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Lift motion proof did not advance.");
                        CheckLiveControls(lift, mover, body, gate);
                        yield return null;
                    }
                    mover.AutoMove = Vector2.zero;
                    mover.AutoTurn = 0;
                    Vector3 displacement = (input.transform.position - lift.Cabin.position) - relativeBefore;
                    float relativeXZ = new Vector2(displacement.x, displacement.z).magnitude;
                    float gaze = Quaternion.Angle(gazeBefore, camera.transform.rotation);
                    Report.AppendLine($"MOTION up={up} cabinDelta={lift.Cabin.position - cabinBefore:F2} relativeXZ={relativeXZ:F2} gazeDegrees={gaze:F1}");
                    Check(relativeXZ > .15f && gaze > 8f, "player walked relative to the moving cabin and camera turned");
                    Capture(up ? "lift-travel-up" : "lift-travel-down");
                    deadline = EditorApplication.timeSinceStartup + 15;
                    while (lift.IsMoving)
                    {
                        if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Lift did not arrive.");
                        CheckLiveControls(lift, mover, body, gate);
                        yield return null;
                    }
                    Check(lift.AtUpper == up && Mathf.Abs(input.transform.position.y - lift.Cabin.position.y) < 1f,
                        "player stayed aboard and arrived at the expected landing");
                }
                mover.Autopilot = false;

                bool seen = false;
                foreach (var offset in new[] { new Vector3(0, 0, -2.3f), new Vector3(-1.4f, 0, -1.9f), new Vector3(1.4f, 0, -1.9f) })
                {
                    var stand = frank.transform.position + offset;
                    if (!Physics.Raycast(stand + Vector3.up * 1.2f, Vector3.down, out var floor, 3.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    level.Teleport(floor.point + Vector3.up * .06f);
                    Vector3 turn = frank.transform.position - stand;
                    turn.y = 0;
                    input.transform.rotation = Quaternion.LookRotation(turn);
                    foreach (var frame in Frames(5)) yield return frame;
                    var look = Quaternion.LookRotation(frank.transform.position + Vector3.up * 1.1f - camera.transform.position);
                    mover.BeginRecoveryLook(look);
                    foreach (var frame in Frames(5)) yield return frame;
                    mover.EndRecoveryLook();
                    if (input.AimedNpc == frank) { seen = true; break; }
                }
                Check(seen, "Frank is visible and targetable from the front approach");
                Report.AppendLine($"FRANK position={frank.transform.position:F2} player={input.transform.position:F2}");
                Capture("frank-approach");
                foreach (var frame in Frames(5)) yield return frame;
                Check(input.Open(frank), "surface conversation opens using the actual player raycast");
                foreach (var frame in Frames(10)) yield return frame;
                Capture("frank-greeting");
                foreach (var frame in Frames(5)) yield return frame;
                Check(input.ChooseIndex(0) && input.IsTalking, "asking for the lift opens the existing dialogue branch");
                foreach (var frame in Frames(5)) yield return frame;
                Capture("frank-lift-answer");
                foreach (var frame in Frames(5)) yield return frame;
                Check(input.ChooseIndex(0) && !input.IsTalking && !gate.IsBlocked, "reply closes the surface conversation and restores input");
                Report.AppendLine("Physical F/WASD/mouse input remains manual; movement proof uses the normal mover autopilot.");
            }
            finally
            {
                input.Close();
                mover.EndRecoveryLook();
                mover.AutoMove = Vector2.zero;
                mover.AutoTurn = 0;
                mover.Autopilot = false;
                if (lift.IsMoving) lift.CancelTrip();
                level.Teleport(initialPosition);
                input.transform.rotation = initialRotation;
                mover.SetEventFocusLook(initialView);
                Cursor.lockState = cursor;
                Cursor.visible = cursorVisible;
            }
        }

        private static void CheckLiveControls(RuneFreightLift lift, PlayerBodyMover mover, CharacterController body, PlayerActionLocks gate)
        {
            if (lift.IsMoving && (!body.enabled || !mover.enabled || gate.IsBlocked))
                throw new InvalidOperationException("Lift disabled a live controller or acquired an action lock.");
        }

        private static IEnumerable<object> Frames(int frames)
        {
            int until = Time.frameCount + frames;
            double deadline = EditorApplication.timeSinceStartup + 5;
            while (Time.frameCount < until)
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Game View did not advance.");
                yield return null;
            }
        }
    }
}
