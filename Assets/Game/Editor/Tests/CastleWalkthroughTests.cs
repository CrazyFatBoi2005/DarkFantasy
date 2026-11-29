using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DarkFantasy.Castle;
using DarkFantasy.EditorTools;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.Stealth;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    /// <summary>
    /// Plays the castle tutorial lab the way a person does: a host starts, the shared player walks its corridor, and every lesson is
    /// passed with real key presses on a virtual keyboard (W, Space, Ctrl, E, Q) and the real body physics. Each step must be paid by
    /// the server. Where a lesson cannot be passed, the assertion says which one and where the body was.
    /// </summary>
    public sealed class CastleWalkthroughTests
    {
        private Keyboard keyboard;
        private Mouse mouse;
        private CastleTutorialController controller;
        private NetPlayer player;
        private PlayerBodyMover mover;
        private ulong me;
        private readonly HashSet<Key> held = new HashSet<Key>();
        private InputSettings.EditorInputBehaviorInPlayMode savedEditorBehavior;
        private InputSettings.BackgroundBehavior savedBackground;

        // ------------------------------------------------------------------ input

        private void Push()
        {
            // Queued only: the game's own input update applies it next frame (a manual update here would land in the editor's buffers).
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(held.ToArray()));
        }

        private void Down(Key key) { held.Add(key); Push(); }
        private void Up(Key key) { held.Remove(key); Push(); }
        private void ReleaseAll() { held.Clear(); Push(); }

        private IEnumerator Tap(Key key, int frames = 2)
        {
            Down(key);
            for (int i = 0; i < frames; i++) yield return null;
            Up(key);
            yield return null; yield return null;
        }

        private void Look(Vector3 direction)
        {
            if (direction.sqrMagnitude < 1e-6f) return;
            mover.BeginRecoveryLook(Quaternion.LookRotation(direction.normalized, Vector3.up));
            mover.EndRecoveryLook();
        }

        private void LookAt(Vector3 point)
        {
            var eye = player.GetComponentInChildren<Camera>();
            Look(point - (eye != null ? eye.transform.position : player.transform.position + Vector3.up * 1.6f));
        }

        private void Teleport(Vector3 position, Vector3 facing)
        {
            // The game's own teleport (host = server): it also resets the network transform and the body's motion.
            Vector3 flat = Vector3.ProjectOnPlane(facing, Vector3.up);
            player.Teleport(position, flat.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(flat) : player.transform.rotation);
            Physics.SyncTransforms();
            Look(Vector3.ProjectOnPlane(facing, Vector3.up));
        }

        private string Where() => $"body at {player.transform.position:F2}; current keyboard ours={Keyboard.current == keyboard}, W={keyboard?.wKey.isPressed}, "
            + $"gate={DarkFantasy.UI.GameplayInputGate.Blocks(mover)}, mover={mover.enabled}, autopilot={mover.Autopilot}, owner={player.IsOwner}, cursor={DarkFantasy.UI.GameplayCursor.Locked}, "
            + $"timeScale={Time.timeScale}, cc={player.GetComponent<CharacterController>().enabled}, " + SkeletonState();

        private string SkeletonState()
        {
            var s = player.GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            if (s == null) return "no skeleton";
            var c = s.Controls;
            var rig = player.GetComponent<ProceduralRig>();
            return $"seated={(rig != null && rig.SeatedHipHeight.HasValue)} reviving={s.IsReviving} blocked={s.Blocked} dead={s.AshDead} skeleton head={s.HasHead} local={s.Local} controls={(c != null)} input={(c != null && c.InputEnabled(s))} canAct={(c != null && c.CanAct(s))} world={(s.World != null)}";
        }

        // ------------------------------------------------------------------ scene

        private static T Field<T>(Object target, string name) where T : Object =>
            new SerializedObject(target).FindProperty(name).objectReferenceValue as T;

        private static int IntField(Object target, string name) => new SerializedObject(target).FindProperty(name).intValue;

        private T Obstacle<T>(int corridor) where T : TutorialObstacle =>
            Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(o => IntField(o, "corridor") == corridor);

        private static Vector3 Centre(TutorialVolume v) => v.transform.TransformPoint(new SerializedObject(v).FindProperty("center").vector3Value);

        private IEnumerator Until(System.Func<bool> condition, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail(what + " (" + Where() + ")");
                yield return null;
            }
        }

        // ------------------------------------------------------------------ the walk

        [UnityTest, Timeout(900000)]
        public IEnumerator TheTutorialCanBePlayedThroughWithRealKeys()
        {
            EditorSceneManager.OpenScene(CastleTutorialBuilder.LabScenePath);
            LogAssert.ignoreFailingMessages = true;
            yield return new EnterPlayMode();
            for (int i = 0; i < 900 && !Application.isPlaying; i++) yield return null;
            if (!Application.isPlaying) { EditorApplication.isPlaying = true; for (int i = 0; i < 900 && !Application.isPlaying; i++) yield return null; }
            Assert.IsTrue(Application.isPlaying, "Play Mode started");
            savedEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            savedBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>("Walkthrough keyboard"); keyboard.MakeCurrent();
            mouse = InputSystem.AddDevice<Mouse>("Walkthrough mouse"); mouse.MakeCurrent();
            Time.captureFramerate = 60;
            const string languagePreference = DarkFantasy.UI.AdaptiveMainMenu.LanguagePreference;
            string previousLanguage = PlayerPrefs.GetString(languagePreference, string.Empty);
            try
            {
                PlayerPrefs.SetString(languagePreference, "ru");
                var manager = NetworkManager.Singleton;
                Assert.IsNotNull(manager, "the lab has a NetworkManager");
                var transport = manager.GetComponent<UnityTransport>();
                if (transport != null) transport.SetConnectionData("127.0.0.1", 18431, "0.0.0.0");
                Assert.IsTrue(manager.StartHost(), "host starts");
                DarkFantasy.UI.GameplayCursor.SimulateLocked = true;
                yield return Until(() => NetPlayer.Local != null && CastleTutorialController.Instance != null && CastleTutorialController.Instance.IsSpawned, 30f, "the local player and the controller spawn");
                Assert.AreEqual("skip", DarkFantasy.UI.UiLanguage.Text("Alternate-language label", "skip"));
                player = NetPlayer.Local; mover = player.GetComponent<PlayerBodyMover>(); controller = CastleTutorialController.Instance;
                me = manager.LocalClientId;
                yield return Until(() => controller.CorridorOf(me) >= 0, 15f, "the host gets a corridor");
                int corridor = controller.CorridorOf(me);
                var hints = DarkFantasy.Hints.HintDirector.Instance;
                if (hints != null) hints.BarrierCorrected += (id, client) => Debug.Log($"[Walkthrough]   barrier '{id}' pushed client {client} back");
                Debug.Log($"[Walkthrough] corridor {corridor}, balance {controller.Balance(me)}");

                var jump = Obstacle<JumpObstacle>(corridor);
                yield return PracticeJump(jump);
                yield return Jump(jump);
                yield return Crouch(Obstacle<CrouchObstacle>(corridor));
                Debug.Log($"[Walkthrough] after crouch balance {controller.Balance(me)}");
                yield return StoneLesson(Obstacle<PickupThrowObstacle>(corridor));
                Debug.Log($"[Walkthrough] after stone balance {controller.Balance(me)}");
                yield return SkullLesson(Obstacle<SkeletonObstacle>(corridor));
                Debug.Log($"[Walkthrough] after skull balance {controller.Balance(me)}");
                yield return StealthLesson(Obstacle<StealthObstacle>(corridor));
                Debug.Log($"[Walkthrough] after stealth balance {controller.Balance(me)}");
                yield return HallDialogue();
                Debug.Log($"[Walkthrough] after hall, dialogue done {controller.GroupDialogueDone}");
                yield return OrbPurchase();
                yield return InspectAndEquip(corridor);
                yield return LeaveThroughTheExit();
                foreach (var step in new[] { TutorialStep.Jump, TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton, TutorialStep.Stealth, TutorialStep.InspectEquip })
                    Assert.IsTrue(controller.StepDone(me, step), step + " is paid at the end");
                Assert.IsTrue(controller.HasFirstPick(me), "the first item was bought");
                Debug.Log($"[Walkthrough] COMPLETE: balance {controller.Balance(me)}, first item {controller.FirstItem(me)}");
            }
            finally
            {
                if (string.IsNullOrEmpty(previousLanguage)) PlayerPrefs.DeleteKey(languagePreference);
                else PlayerPrefs.SetString(languagePreference, previousLanguage);
                Time.captureFramerate = 0;
                DarkFantasy.UI.GameplayCursor.SimulateLocked = false;
                InputSystem.settings.editorInputBehaviorInPlayMode = savedEditorBehavior;
                InputSystem.settings.backgroundBehavior = savedBackground;
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                if (mouse != null) InputSystem.RemoveDevice(mouse);
                if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
            }
            yield return new ExitPlayMode();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheGapNeedsAJumpAndTheWatcherDetectsUprightExposure()
        {
            EditorSceneManager.OpenScene(CastleTutorialBuilder.LabScenePath);
            LogAssert.ignoreFailingMessages = true;
            yield return new EnterPlayMode();
            for (int i = 0; i < 900 && !Application.isPlaying; i++) yield return null;
            if (!Application.isPlaying) { EditorApplication.isPlaying = true; for (int i = 0; i < 900 && !Application.isPlaying; i++) yield return null; }
            savedEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            savedBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>("Design keyboard"); keyboard.MakeCurrent();
            mouse = InputSystem.AddDevice<Mouse>("Design mouse"); mouse.MakeCurrent();
            Time.captureFramerate = 60;
            DarkFantasy.UI.GameplayCursor.SimulateLocked = true;
            try
            {
                var manager = NetworkManager.Singleton;
                var transport = manager.GetComponent<UnityTransport>();
                if (transport != null) transport.SetConnectionData("127.0.0.1", 18432, "0.0.0.0");
                Assert.IsTrue(manager.StartHost());
                yield return Until(() => NetPlayer.Local != null && CastleTutorialController.Instance != null && CastleTutorialController.Instance.IsSpawned, 30f, "spawn");
                player = NetPlayer.Local; mover = player.GetComponent<PlayerBodyMover>(); controller = CastleTutorialController.Instance; me = manager.LocalClientId;
                yield return Until(() => controller.CorridorOf(me) >= 0, 15f, "corridor");
                int corridor = controller.CorridorOf(me);

                // 1. Sprinting straight at the gap without jumping must end in the pit, not on the far side.
                var jump = Obstacle<JumpObstacle>(corridor);
                yield return PracticeJump(jump);
                var landing = Field<TutorialVolume>(jump, "landing"); var pit = Field<TutorialVolume>(jump, "pit"); var start = jump.RetryPoint;
                Vector3 dir = Vector3.ProjectOnPlane(Centre(landing) - start.position, Vector3.up).normalized;
                Teleport(start.position + Vector3.up * .1f, dir);
                yield return null;
                Down(Key.W); Down(Key.LeftShift);
                int previousMistakes = controller.ServerMistakes(me, TutorialStep.Jump);
                float end = Time.realtimeSinceStartup + 12f;
                float fallingSince = -1f;
                var pitSize = new SerializedObject(pit).FindProperty("size").vector3Value;
                var cc = player.GetComponent<CharacterController>();
                Debug.Log($"[Walkthrough] design: pit centre {Centre(pit):F2} size {pitSize:F2} (world scale {pit.transform.lossyScale:F2}), landing {Centre(landing):F2}, radius {cc.radius * player.transform.lossyScale.x:F2}, step {cc.stepOffset:F2}");
                float minY = player.transform.position.y;
                while (Time.realtimeSinceStartup < end && !controller.StepDone(me, TutorialStep.Jump))
                {
                    Vector3 now = player.transform.position;
                    minY = Mathf.Min(minY, now.y);
                    Look(dir);
                    if (now.y < -1f && fallingSince < 0f) fallingSince = Time.time;
                    if (pit.Contains(now) || controller.ServerMistakes(me, TutorialStep.Jump) > previousMistakes) break;
                    yield return null;
                }
                ReleaseAll();
                float fallTime = fallingSince >= 0f ? Time.time - fallingSince : 0f;
                Debug.Log($"[Walkthrough] design: lowest observed height {minY:F2}, fall from one metre down lasted {fallTime:F2} s");
                Assert.IsFalse(controller.StepDone(me, TutorialStep.Jump), "the gap cannot be crossed by sprinting without a jump");
                Assert.Less(minY, -19f, "the player falls deep into the shaft before the retry");
                Assert.Greater(fallTime, 1.1f, "the fall is experienced before the retry");
                Debug.Log("[Walkthrough] design: the gap needs a jump");

                yield return Until(() => controller.ServerMistakes(me, TutorialStep.Jump) > previousMistakes, 5f, "the server records the fall");
                Assert.AreEqual(1, controller.ServerStage(me, TutorialStep.Jump), "falling preserves the basic jump practice");
                yield return Until(() => Vector3.Distance(player.transform.position, start.position) < 1f,
                    5f, $"retry starts after the practice ledge at {start.position:F2}");

                yield return new WaitForSecondsRealtime(1.3f); // the server's mistake cooldown
                Teleport(start.position, dir);
                yield return null;
                yield return null;
                Vector3 nearEdge = Centre(pit) - dir * (pit.Size.z * .5f);
                int mistakes = controller.ServerMistakes(me, TutorialStep.Jump);
                int jumpPresses = mover.JumpPressCount;
                bool jumped = false;
                Down(Key.W);
                yield return Until(() =>
                {
                    Look(dir);
                    float remaining = Vector3.Dot(nearEdge - player.transform.position, dir);
                    if (!jumped && remaining is > 0f and < .5f && mover.IsGrounded)
                    {
                        Down(Key.Space);
                        jumped = true;
                    }
                    else if (jumped && held.Contains(Key.Space)) Up(Key.Space);
                    return pit.Contains(player.transform.position) || controller.ServerMistakes(me, TutorialStep.Jump) > mistakes
                        || controller.StepDone(me, TutorialStep.Jump);
                }, 8f, "a normal jump ends in the moat");
                ReleaseAll();
                Assert.Greater(mover.JumpPressCount, jumpPresses, "Space was registered");
                Assert.IsFalse(controller.StepDone(me, TutorialStep.Jump), "a jump without sprint cannot clear the moat");
                Debug.Log("[Walkthrough] design: a walking jump falls short");
                yield return Until(() => controller.ServerMistakes(me, TutorialStep.Jump) > mistakes, 5f, "the server records the short jump");

                int beforeReward = controller.Balance(me);
                Assert.IsTrue(controller.ServerReportStep(me, TutorialStep.Jump));
                yield return Until(() => controller.Balance(me) > beforeReward, 5f, "the moat reward is published");
                int completedMistakes = controller.ServerMistakes(me, TutorialStep.Jump);
                int balance = controller.Balance(me);
                Vector3 opening = pit.WorldCenter;
                Teleport(new Vector3(opening.x, .1f, opening.z), dir);
                yield return Until(() => player.transform.position.y < -8f, 5f, "the cleared moat is still an open shaft");
                yield return Until(() => Vector3.Distance(player.transform.position, start.position) < 1f, 5f, "a completed moat also returns the player to the run-up");
                Assert.AreEqual(completedMistakes, controller.ServerMistakes(me, TutorialStep.Jump));
                Assert.AreEqual(balance, controller.Balance(me));

                // 2. An upright player who remains exposed in the watcher's lane must be noticed.
                // The lessons before it are reported done on the server (as the network tests do), so their barriers let the body through.
                foreach (var done in new[] { TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton })
                    controller.ServerReportStep(me, done);
                for (int i = 0; i < 30; i++) yield return null;
                var stealth = Obstacle<StealthObstacle>(corridor);
                var vision = Field<DarkFantasy.Stealth.NpcVision>(stealth, "vision");
                var finish = Centre(Field<TutorialVolume>(stealth, "finish"));
                var sStart = Field<Transform>(stealth, "start");
                Vector3 sDir = Vector3.ProjectOnPlane(finish - sStart.position, Vector3.up).normalized;
                Teleport(sStart.position + Vector3.up * .1f, sDir);
                yield return null;
                bool detected = false;
                System.Action<DarkFantasy.Stealth.StealthTarget, DarkFantasy.Stealth.DetectionStage> onStage = (who, stage) => { if (stage == DarkFantasy.Stealth.DetectionStage.Detected) detected = true; };
                vision.StageChanged += onStage;
                var tgt = player.GetComponent<DarkFantasy.Stealth.StealthTarget>();
                Debug.Log($"[Walkthrough] design: watcher scene '{vision.gameObject.scene.name}', player scene '{player.gameObject.scene.name}', vision enabled {vision.enabled}, authority {vision.HasAuthority}, target active {DarkFantasy.Stealth.StealthTarget.Active.Contains(tgt)}");
                Down(Key.W);
                bool atWatchPoint = false;
                end = Time.realtimeSinceStartup + 40f; int sf = 0;
                while (Time.realtimeSinceStartup < end && !detected && !controller.StepDone(me, TutorialStep.Stealth))
                {
                    Look(sDir);
                    // Hold at the point the guard sweeps on every turn, independent of the starting patrol phase.
                    if (!atWatchPoint && Vector3.Dot(player.transform.position - vision.transform.position, sDir) >= 0f)
                    {
                        Up(Key.W);
                        atWatchPoint = true;
                    }
                    if (++sf % 30 == 0)
                    {
                        vision.Memories.TryGetValue(tgt, out var memory);
                        Debug.Log($"[Walkthrough]   upright body {player.transform.position:F2} canSee {vision.CanSee(tgt)} sneaking {tgt.IsSneaking} stage {(memory != null ? memory.Stage.ToString() : "none")}");
                    }
                    yield return null;
                }
                ReleaseAll();
                vision.StageChanged -= onStage;
                Assert.IsTrue(detected, "the watcher notices a player who stays upright in its gaze");
                Assert.IsFalse(controller.StepDone(me, TutorialStep.Stealth), "detection does not pay the stealth lesson");
            }
            finally
            {
                Time.captureFramerate = 0;
                DarkFantasy.UI.GameplayCursor.SimulateLocked = false;
                InputSystem.settings.editorInputBehaviorInPlayMode = savedEditorBehavior;
                InputSystem.settings.backgroundBehavior = savedBackground;
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                if (mouse != null) InputSystem.RemoveDevice(mouse);
                if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
            }
            yield return new ExitPlayMode();
        }

        /// <summary>Review shot: the stone held in first person (the grip is checked by eye, not by numbers).</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator CaptureTheHeldStone()
        {
            EditorSceneManager.OpenScene(CastleTutorialBuilder.LabScenePath);
            LogAssert.ignoreFailingMessages = true;
            yield return new EnterPlayMode();
            for (int i = 0; i < 900 && !Application.isPlaying; i++) yield return null;
            savedEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode; savedBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>("Capture keyboard"); keyboard.MakeCurrent();
            mouse = InputSystem.AddDevice<Mouse>("Capture mouse"); mouse.MakeCurrent();
            Time.captureFramerate = 60; DarkFantasy.UI.GameplayCursor.SimulateLocked = true;
            try
            {
                var manager = NetworkManager.Singleton;
                var transport = manager.GetComponent<UnityTransport>();
                if (transport != null) transport.SetConnectionData("127.0.0.1", 18433, "0.0.0.0");
                Assert.IsTrue(manager.StartHost());
                yield return Until(() => NetPlayer.Local != null && CastleTutorialController.Instance != null && CastleTutorialController.Instance.IsSpawned, 30f, "spawn");
                player = NetPlayer.Local; mover = player.GetComponent<PlayerBodyMover>(); controller = CastleTutorialController.Instance; me = manager.LocalClientId;
                yield return Until(() => controller.CorridorOf(me) >= 0, 15f, "corridor");
                for (int i = 0; i < 480; i++) yield return null;   // past the controller's spawn grace, which pulls a far body back to its spawn
                foreach (var done in new[] { TutorialStep.Jump, TutorialStep.Crouch }) controller.ServerReportStep(me, done);
                var hintDirector = DarkFantasy.Hints.HintDirector.Instance;
                foreach (var gate in new[] { CastleHintIds.Gate(controller.CorridorOf(me), TutorialStep.Jump), CastleHintIds.Gate(controller.CorridorOf(me), TutorialStep.Crouch) })
                    if (hintDirector != null) yield return Until(() => hintDirector.Model.Barrier(gate).Has(me), 10f, "the passed lessons' barriers open");
                for (int i = 0; i < 30; i++) yield return null;
                var o = Obstacle<PickupThrowObstacle>(controller.CorridorOf(me));
                var stone = Field<NetworkArtifactCarry>(o, "stone").transform;
                yield return TakeStone(stone, Field<Transform>(o, "start").position + Vector3.up * .1f);
                Look(Vector3.ProjectOnPlane(player.transform.forward, Vector3.up));   // level gaze, as a player walks with it
                for (int i = 0; i < 60; i++) yield return null;
                var eye = player.GetComponentInChildren<Camera>();
                System.IO.Directory.CreateDirectory("output/castle-tutorial-ux");
                var rt = RenderTexture.GetTemporary(1280, 720, 24);
                var before = eye.targetTexture; eye.targetTexture = rt; eye.Render(); eye.targetTexture = before;
                RenderTexture.active = rt; var shot = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                shot.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); shot.Apply(); RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt);
                System.IO.File.WriteAllBytes("output/castle-tutorial-ux/held-stone.png", shot.EncodeToPNG());
                // Second view from the side, at the hand, to judge the grip itself.
                var side = new GameObject("Grip side camera").AddComponent<Camera>();
                Vector3 hand = Hands.Held != null ? Hands.Held.transform.position : player.transform.position + Vector3.up;
                side.transform.position = hand + player.transform.right * .55f + player.transform.forward * .35f + Vector3.up * .1f;
                side.transform.LookAt(hand); side.fieldOfView = 45f; side.nearClipPlane = .02f;
                var rt2 = RenderTexture.GetTemporary(800, 800, 24);
                side.targetTexture = rt2; side.Render(); side.targetTexture = null;
                RenderTexture.active = rt2; var shot2 = new Texture2D(800, 800, TextureFormat.RGB24, false);
                shot2.ReadPixels(new Rect(0, 0, 800, 800), 0, 0); shot2.Apply(); RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt2);
                System.IO.File.WriteAllBytes("output/castle-tutorial-ux/held-stone-side.png", shot2.EncodeToPNG());
                Object.Destroy(side.gameObject);
                var held = Hands.Held;
                Debug.Log($"[Walkthrough] held stone: profile {(held != null ? held.GetType().GetField("gripProfile", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(held) : null)}");
            }
            finally
            {
                Time.captureFramerate = 0; DarkFantasy.UI.GameplayCursor.SimulateLocked = false;
                InputSystem.settings.editorInputBehaviorInPlayMode = savedEditorBehavior; InputSystem.settings.backgroundBehavior = savedBackground;
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                if (mouse != null) InputSystem.RemoveDevice(mouse);
                if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
            }
            yield return new ExitPlayMode();
        }

        private IEnumerator PracticeJump(JumpObstacle jump)
        {
            var ledge = jump.transform.Find("Practice Ledge");
            Assert.IsNotNull(ledge, "the basic jump has its own ledge before the moat");
            Vector3 forward = jump.Start.forward;
            Vector3 edge = ledge.position - forward * (ledge.lossyScale.z * .5f);
            Teleport(jump.Start.position + Vector3.up * .1f, forward);
            yield return null;

            Down(Key.W);
            yield return Until(() => Vector3.Dot(edge - player.transform.position, forward) < .5f, 6f, "reach the ledge");
            for (int i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(0, controller.ServerStage(me, TutorialStep.Jump), "walking into the ledge does not finish the basic jump");
            yield return Tap(Key.Space);
            yield return Until(() => controller.ServerStage(me, TutorialStep.Jump) == 1, 8f, "a basic Space jump reaches the ledge");
            ReleaseAll();
            Assert.IsFalse(controller.StepDone(me, TutorialStep.Jump), "the moat is the next part of the lesson");
        }

        private IEnumerator Jump(JumpObstacle jump)
        {
            Assert.IsNotNull(jump, "jump obstacle in the corridor");
            var pit = Field<TutorialVolume>(jump, "pit"); var landing = Field<TutorialVolume>(jump, "landing");
            var start = jump.RetryPoint;
            Vector3 toLanding = Vector3.ProjectOnPlane(Centre(landing) - start.position, Vector3.up).normalized;
            float half = new SerializedObject(pit).FindProperty("size").vector3Value.z * .5f;
            Vector3 edge = Centre(pit) - toLanding * half;
            float end = Time.realtimeSinceStartup + 40f;
            int attempts = 0;
            while (!controller.StepDone(me, TutorialStep.Jump))
            {
                // One attempt: from the start, sprint at the gap and jump about half a metre before its edge.
                attempts++;
                Teleport(start.position + Vector3.up * .1f, toLanding);
                yield return null; yield return null;
                Down(Key.W); Down(Key.LeftShift);
                bool jumped = false;
                float attemptEnd = Time.realtimeSinceStartup + 8f;
                while (!controller.StepDone(me, TutorialStep.Jump) && Time.realtimeSinceStartup < attemptEnd)
                {
                    Look(toLanding);
                    float toEdge = Vector3.Dot(edge - player.transform.position, toLanding);
                    if (!jumped && toEdge < .55f && mover.IsGrounded)
                    {
                        Down(Key.Space); jumped = true;
                        if (attempts <= 3) Debug.Log($"[Walkthrough]   jump {attempts}: toEdge {toEdge:F2}, speed {Vector3.ProjectOnPlane(mover.WorldVelocity, Vector3.up).magnitude:F2}, shift {held.Contains(Key.LeftShift)}, jumps so far {mover.JumpPressCount}");
                    }
                    else if (jumped && held.Contains(Key.Space)) Up(Key.Space);
                    if (pit.Contains(player.transform.position)) break;
                    yield return null;
                }
                if (attempts <= 3) Debug.Log($"[Walkthrough]   jump {attempts} ended at {player.transform.position:F2}, jumps counted {mover.JumpPressCount}");
                ReleaseAll();
                if (Time.realtimeSinceStartup > end) Assert.Fail($"Jump lesson not paid after {attempts} attempts (" + Where() + ")");
                for (int i = 0; i < 20 && !controller.StepDone(me, TutorialStep.Jump); i++) yield return null;
            }
            float settle = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < settle || !mover.IsGrounded) yield return null;
            Debug.Log($"[Walkthrough] jump paid after {attempts} attempt(s), landed at {player.transform.position:F2}");
        }

        // ------------------------------------------------------------------ stone: take, put on the pedestal, throw at the target

        private ItemHands Hands => player.GetComponent<ItemHands>();

        private static int Stage(PickupThrowObstacle o) =>
            (int)typeof(PickupThrowObstacle).GetField("stage", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(o);

        private IEnumerator TakeStone(Transform stone, Vector3 from)
        {
            Vector3 flat = Vector3.ProjectOnPlane(stone.position - from, Vector3.up);
            Vector3 stand = stone.position - flat.normalized * 1.1f; stand.y = from.y;
            Teleport(stand, flat);
            for (int attempt = 0; attempt < 4 && Hands.Held == null; attempt++)
            {
                LookAt(stone.position);
                yield return null;
                yield return Tap(Key.E);
                float end = Time.realtimeSinceStartup + 2f;
                while (Hands.Held == null && Time.realtimeSinceStartup < end) yield return null;
            }
            Assert.IsNotNull(Hands.Held, $"E takes the stone (stone at {stone.position:F2}, " + Where() + ")");
        }

        private IEnumerator StoneLesson(PickupThrowObstacle o)
        {
            Assert.IsNotNull(o, "stone obstacle in the corridor");
            var stone = Field<NetworkArtifactCarry>(o, "stone").transform;
            var pedestal = Centre(Field<TutorialVolume>(o, "pedestal"));
            var start = Field<Transform>(o, "start");
            var target = Object.FindObjectsByType<TutorialThrowTarget>(FindObjectsSortMode.None).First(t => Field<PickupThrowObstacle>(t, "obstacle") == o).transform;
            Vector3 floor = start.position + Vector3.up * .1f;

            // 1. Take.
            yield return TakeStone(stone, floor);
            yield return Until(() => Stage(o) >= 1, 3f, "taking the stone is noticed by the server");
            // 2. Put it on the pedestal: stand right at it, look at its top, tap Q.
            Vector3 toPedestal = Vector3.ProjectOnPlane(pedestal - floor, Vector3.up).normalized;
            for (int attempt = 0; attempt < 3 && Stage(o) < 2; attempt++)
            {
                if (Hands.Held == null) yield return TakeStone(stone, floor);
                Vector3 stand = pedestal - toPedestal * .55f; stand.y = floor.y;
                Teleport(stand, toPedestal);
                LookAt(pedestal);
                yield return null;
                if (attempt == 0)
                {
                    HeldItem carriedStone = Hands.Held;
                    yield return Tap(Key.E);
                    Assert.AreSame(carriedStone, Hands.Held, "E keeps the stone held even when aimed at a valid surface");
                }
                yield return Tap(Key.Q);
                float end = Time.realtimeSinceStartup + 4f;
                while (Stage(o) < 2 && Time.realtimeSinceStartup < end) yield return null;
                Debug.Log($"[Walkthrough] put attempt {attempt}: stage {Stage(o)}, stone {stone.position:F2}, pedestal {pedestal:F2}, held {(Hands.Held != null)}");
            }
            Assert.AreEqual(2, Stage(o), "a stone put down (Q) on the pedestal is accepted");
            // 3. Throw: from the pedestal at the target, holding Q for different times until it hits.
            for (int attempt = 0; attempt < 40 && !controller.StepDone(me, TutorialStep.PickupThrow); attempt++)
            {
                if (Stage(o) < 2)
                {
                    Debug.Log("[Walkthrough] the stone was lost; the lesson restarted, putting it back first");
                    // Let the server bring the lost stone home and let it settle before reaching for it.
                    for (int k = 0; k < 45; k++) yield return null;
                    yield return TakeStone(stone, floor);
                    yield return Until(() => Stage(o) >= 1, 3f, "the retaken stone is noticed");
                    Vector3 again = pedestal - toPedestal * .55f; again.y = floor.y;
                    Teleport(again, toPedestal); LookAt(pedestal); yield return null; yield return Tap(Key.Q);
                    yield return Until(() => Stage(o) >= 2, 4f, "the stone is put back on the pedestal");
                }
                yield return TakeStone(stone, pedestal - toPedestal * .55f);
                Vector3 toTarget = Vector3.ProjectOnPlane(target.position - pedestal, Vector3.up);
                Vector3 throwFrom = pedestal - toPedestal * .55f; throwFrom.y = floor.y;
                Teleport(throwFrom, toTarget);
                // Power swings 30..100 % with a 1.6 s period; the target is placed for a mid-power throw, so try holds around 0.3..0.55 s.
                float[] holds = { .36f, .42f, .30f, .48f, .54f, .26f };
                float[] pitches = { 10f, 6f, 14f, 18f };
                float pitch = pitches[attempt % pitches.Length];
                float hold = holds[(attempt / pitches.Length) % holds.Length];
                Look(Quaternion.AngleAxis(-pitch, Vector3.Cross(Vector3.up, toTarget.normalized)) * (target.position - (player.GetComponentInChildren<Camera>().transform.position)));
                yield return null;
                var eye = player.GetComponentInChildren<Camera>().transform;
                Debug.Log($"[Walkthrough] throw {attempt} aim: eye fwd {eye.forward:F2} body fwd {player.transform.forward:F2} to target {(target.position - eye.position).normalized:F2} body {player.transform.position:F2}");
                Down(Key.Q);
                int holdFrames = Mathf.Max(3, Mathf.RoundToInt(hold * 60f));   // game frames (60 per second here), not wall time
                for (int k = 0; k < holdFrames; k++) yield return null;
                Debug.Log($"[Walkthrough] throw {attempt} release: eye fwd {eye.forward:F2} charging {Hands.IsChargingThrow} power {Hands.CurrentThrowPower:F2}");
                Up(Key.Q);
                float settle = Time.realtimeSinceStartup + 2.5f; int f = 0;
                while (!controller.StepDone(me, TutorialStep.PickupThrow) && Time.realtimeSinceStartup < settle)
                {
                    if (++f % 10 == 0) Debug.Log($"[Walkthrough]   stone {stone.position:F2} held {(Hands.Held != null)} stage {Stage(o)}");
                    yield return null;
                }
                Debug.Log($"[Walkthrough] throw {attempt} pitch {pitch} hold {hold:F1}: stone {stone.position:F2}, target {target.position:F2}, done {controller.StepDone(me, TutorialStep.PickupThrow)}");
            }
            Assert.IsTrue(controller.StepDone(me, TutorialStep.PickupThrow), "a thrown stone (Q) hits the target");
            ReleaseAll();
            Debug.Log("[Walkthrough] stone paid");
        }

        // ------------------------------------------------------------------ skull: stand on the pad, roll the skull back, E at the body

        private IEnumerator SkullLesson(SkeletonObstacle o)
        {
            Assert.IsNotNull(o, "skeleton obstacle in the corridor");
            var body = player.GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            Assert.IsNotNull(body, "the shared player has the skeleton system, so the lesson is not skipped");
            var pad = Centre(Field<TutorialVolume>(o, "pad"));
            var start = Field<Transform>(o, "start");
            Teleport(new Vector3(pad.x, start.position.y + .1f, pad.z), Vector3.ProjectOnPlane(pad - start.position, Vector3.up));
            yield return Until(() => !body.HasHead, 8f, "standing on the pad takes the skull off");
            var skull = body.World.Part(body.BodyId * 3).transform;
            Debug.Log($"[Walkthrough] skull off at {skull.position:F2}, body {player.transform.position:F2}");
            float end = Time.realtimeSinceStartup + 60f; int f = 0;
            while (!body.HasHead)
            {
                Vector3 to = Vector3.ProjectOnPlane(player.transform.position - skull.position, Vector3.up);
                float yaw = body.SkullLook.eulerAngles.y;
                Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * to.normalized;
                held.Remove(Key.W); held.Remove(Key.S); held.Remove(Key.A); held.Remove(Key.D);
                if (to.magnitude > .7f)
                {
                    if (local.z > .35f) held.Add(Key.W); else if (local.z < -.35f) held.Add(Key.S);
                    if (local.x > .35f) held.Add(Key.D); else if (local.x < -.35f) held.Add(Key.A);
                    Push();
                }
                else
                {
                    Push();
                    // Look from the skull's view at the body's chest, then E: the skull asks to be put back on that body.
                    var lens = player.GetComponentInChildren<Camera>().transform;
                    body.SetEventFocusLook(Quaternion.LookRotation(player.transform.position + Vector3.up * 1.1f - lens.position));
                    yield return null;
                    yield return Tap(Key.E);
                    float wait = Time.realtimeSinceStartup + 1f;
                    while (!body.HasHead && Time.realtimeSinceStartup < wait) yield return null;
                }
                if (++f % 40 == 0) Debug.Log($"[Walkthrough]   skull {skull.position:F2} to body {to.magnitude:F2} yaw {yaw:F0} keys {string.Join(",", held)}");
                if (Time.realtimeSinceStartup > end) Assert.Fail($"the skull could not be put back (skull {skull.position:F2}, " + Where() + ")");
                yield return null;
            }
            ReleaseAll();
            yield return Until(() => controller.StepDone(me, TutorialStep.Skeleton), 5f, "the skull lesson is paid");
            Debug.Log("[Walkthrough] skull paid");
        }

        // ------------------------------------------------------------------ stealth: crawl past the watcher while it looks away

        private IEnumerator StealthLesson(StealthObstacle o)
        {
            Assert.IsNotNull(o, "stealth obstacle in the corridor");
            var vision = Field<DarkFantasy.Stealth.NpcVision>(o, "vision");
            Assert.IsNotNull(vision, "the stealth lesson has a guard");
            var finish = Centre(Field<TutorialVolume>(o, "finish"));
            var start = Field<Transform>(o, "start");
            var target = player.GetComponent<DarkFantasy.Stealth.StealthTarget>();
            Assert.IsNotNull(target, "the player can be seen by watchers");
            Vector3 dir = Vector3.ProjectOnPlane(finish - start.position, Vector3.up).normalized;
            Teleport(start.position + Vector3.up * .1f, dir);
            yield return null;
            Down(Key.LeftCtrl);
            yield return Until(() => target.IsSneaking && !vision.CanSee(target), 15f,
                "start moving crouched while the guard looks away");
            Down(Key.W);
            float end = Time.realtimeSinceStartup + 120f; int f = 0, resets = 0;
            Vector3 last = player.transform.position;
            while (!controller.StepDone(me, TutorialStep.Stealth))
            {
                Look(dir);
                // A visible body can still pass its sneak check. Only actual detection restarts the crossing.
                bool seen = vision.CanSee(target);
                if ((player.transform.position - last).magnitude > 2f) { resets++; Debug.Log($"[Walkthrough]   stealth reset {resets} (detected), back at {player.transform.position:F2}"); }
                last = player.transform.position;
                if (++f % 60 == 0) Debug.Log($"[Walkthrough]   stealth body {player.transform.position:F2} seen {seen} sneaking {target.IsSneaking}");
                if (Time.realtimeSinceStartup > end) Assert.Fail($"the stealth lesson was not passed ({resets} detections, " + Where() + ")");
                yield return null;
            }
            ReleaseAll();
            Debug.Log($"[Walkthrough] stealth paid after {resets} detections");
        }

        // ------------------------------------------------------------------ hall: the group dialogue at the table (solo fallback for one player)

        private IEnumerator HallDialogue()
        {
            if (!controller.RequireGroupDialogue) { Debug.Log("[Walkthrough] the lab does not require the hall dialogue"); yield break; }
            Vector3 table = controller.DialogueCenter;
            Vector3 from = player.transform.position;
            Vector3 dir = Vector3.ProjectOnPlane(table - from, Vector3.up).normalized;
            Vector3 stand = table - dir * 1.6f; stand.y = from.y;
            Teleport(stand, dir);
            yield return null; yield return null;
            float end = Time.realtimeSinceStartup + 90f; int presses = 0;
            while (!controller.GroupDialogueDone)
            {
                LookAt(table + Vector3.up * .8f);
                // F opens the conversation; 1 and Enter answer; the closing line ends by itself.
                yield return Tap(Key.F);
                yield return Tap(Key.Digit1);
                yield return Tap(Key.Enter);
                presses++;
                for (int i = 0; i < 30; i++) yield return null;
                {
                    var src = DarkFantasy.Dialogue.DialogueSource.All.Where(s => s != null && s.isActiveAndEnabled).OrderBy(s => Vector3.Distance(s.CenterPosition, player.transform.position)).FirstOrDefault();
                    var dir2 = DarkFantasy.Dialogue.DialogueDirector.Instance;
                    var pres = dir2 != null ? dir2.GetComponent<DarkFantasy.Dialogue.DialoguePresenter>() : null;
                    Debug.Log($"[Walkthrough]   hall round {presses}: source {(src != null ? src.SourceId : "none")} dist {(src != null ? Vector3.Distance(src.CenterPosition, player.transform.position) : -1):F2}/{(src != null ? src.InteractRadius : 0):F2} running {(src != null && dir2 != null && dir2.IsSourceRunning(src.SourceId))} busy {(pres != null && pres.IsBusy)} gate {DarkFantasy.UI.GameplayInputGate.Blocks(player)} subtitle '{DarkFantasy.Dialogue.DialogueSpeech.ActiveSubtitleText}'");
                }
                if (Time.realtimeSinceStartup > end) Assert.Fail("the hall dialogue could not be finished with F, 1 and Enter (" + Where() + ")");
            }
            Debug.Log($"[Walkthrough] hall dialogue done after {presses} rounds");
            var hintDirector = DarkFantasy.Hints.HintDirector.Instance;
            if (hintDirector != null)
            {
                float opened = Time.realtimeSinceStartup;
                yield return Until(() => hintDirector.Model.Barrier(CastleHintIds.HallGate).Has(me), 20f, "the hall gate opens for the player after the conversation");
                Debug.Log($"[Walkthrough] hall gate open for me after {Time.realtimeSinceStartup - opened:F1} s");
            }
        }

        // ------------------------------------------------------------------ orb: F to enter, Enter to buy, Esc to leave

        private IEnumerator OrbPurchase()
        {
            Vector3 orb = controller.OrbPosition;
            Vector3 dir = Vector3.ProjectOnPlane(orb - player.transform.position, Vector3.up).normalized;
            Vector3 stand = orb - dir * Mathf.Max(1f, controller.OrbInteractRadius * .6f); stand.y = player.transform.position.y;
            Teleport(stand, dir);
            Debug.Log($"[Walkthrough] orb at {orb:F2}, teleported to {stand:F2}, body {player.transform.position:F2}");
            for (int i = 0; i < 6; i++) { yield return null; Debug.Log($"[Walkthrough]   orb f{i} body {player.transform.position:F2}"); }
            LookAt(orb);
            for (int i = 0; i < 5 && !controller.OrbContains(me); i++)
            {
                yield return Tap(Key.F);
                float w = Time.realtimeSinceStartup + 1.5f;
                while (!controller.OrbContains(me) && Time.realtimeSinceStartup < w) yield return null;
            }
            Assert.IsTrue(controller.OrbContains(me), $"F at the orb pulls the body in (distance {Vector3.Distance(player.transform.position, orb):F2}, radius {controller.OrbInteractRadius:F2})");
            for (int i = 0; i < 30; i++) yield return null;
            Debug.Log($"[Walkthrough] in the orb with balance {controller.Balance(me)}");
            for (int i = 0; i < 8 && !controller.HasFirstPick(me); i++)
            {
                yield return Tap(Key.Enter);
                float w = Time.realtimeSinceStartup + 1.5f;
                while (!controller.HasFirstPick(me) && Time.realtimeSinceStartup < w) yield return null;
                if (!controller.HasFirstPick(me)) yield return Tap(Key.DownArrow);
            }
            Assert.IsTrue(controller.HasFirstPick(me), $"Enter in the orb buys an item (balance {controller.Balance(me)})");
            Debug.Log($"[Walkthrough] bought item {controller.FirstItem(me)}, balance now {controller.Balance(me)}");
            yield return Tap(Key.Escape);
            yield return Until(() => !controller.OrbContains(me), 6f, "Esc leaves the orb");
            for (int i = 0; i < 60; i++) yield return null;
            Debug.Log($"[Walkthrough] after leaving the orb: menu open {DarkFantasy.UI.AdaptiveMainMenu.IsOpen}, input gate {DarkFantasy.UI.GameplayInputGate.Blocks(player)}, action locks {DarkFantasy.EventFocus.PlayerActionLocks.Blocks(player)}, gate blocked {DarkFantasy.UI.GameplayInputGate.IsBlocked}");
            Assert.IsFalse(DarkFantasy.UI.AdaptiveMainMenu.IsOpen, "the Esc that leaves the orb does not also open the pause menu");
            Assert.IsFalse(DarkFantasy.UI.GameplayInputGate.Blocks(player), "the player has control again after leaving the orb");
        }

        // ------------------------------------------------------------------ the bought item: R to inspect it on its pedestal, then wear it

        private IEnumerator InspectAndEquip(int corridor)
        {
            var display = Object.FindObjectsByType<TutorialItemDisplay>(FindObjectsSortMode.None).FirstOrDefault(d => IntField(d, "corridor") == corridor);
            Assert.IsNotNull(display, "the item pedestal of the corridor");
            var pick = Field<Collider>(display, "pick");
            Vector3 item = pick != null ? pick.bounds.center : display.transform.position + Vector3.up;
            Vector3 dir = Vector3.ProjectOnPlane(item - player.transform.position, Vector3.up).normalized;
            Vector3 stand = item - dir * 1.4f; stand.y = player.transform.position.y;
            Teleport(stand, dir);
            yield return null; yield return null;
            System.Action<DarkFantasy.Inspection.InspectableItem> onInspected = i => Debug.Log($"[Walkthrough]   local inspected '{(i != null ? i.name : "null")}', display {(i != null && i.GetComponentInParent<TutorialItemDisplay>() != null)}, distance to display {Vector3.Distance(player.transform.position, display.transform.position):F2}, display corridor {display.Corridor}");
            CastlePlayerKit.LocalInspected += onInspected;
            var viewer = player.GetComponent<DarkFantasy.Inspection.QuestSheetViewer>();
            for (int i = 0; i < 4 && !controller.StepDone(me, TutorialStep.InspectEquip) && !(viewer != null && viewer.IsOpen); i++)
            {
                LookAt(item);
                yield return null;
                yield return Tap(Key.R);
                for (int k = 0; k < 20; k++) yield return null;
            }
            Assert.IsTrue(viewer != null && viewer.IsOpen, "R opens the inspection of the bought item (" + Where() + ")");
            Debug.Log($"[Walkthrough]   viewer open; last opened '{player.GetComponent<DarkFantasy.Inspection.ItemInspectionInput>()?.LastOpened?.name}', kit {(player.GetComponent<CastlePlayerKit>() != null)}");
            yield return Tap(Key.Escape);
            for (int k = 0; k < 20; k++) yield return null;
            var equipment = player.GetComponent<DarkFantasy.Equipment.NetworkEquipment>();
            Assert.IsTrue(equipment.RequestEquip(controller.FirstItem(me)), "the equip request is accepted");
            float stop = Time.realtimeSinceStartup + 8f;
            while (!controller.StepDone(me, TutorialStep.InspectEquip) && Time.realtimeSinceStartup < stop) yield return null;
            var def = equipment.Catalog.Item(controller.FirstItem(me));
            Debug.Log($"[Walkthrough] equip check: first {controller.ServerFirstItem(me)}, inspected {controller.ServerHasInspected(me)}, slot {def?.Slot} holds {(def != null ? equipment.Snapshot.Get(def.Slot) : 0)}, ready {equipment.Ready}");
            Assert.IsTrue(controller.StepDone(me, TutorialStep.InspectEquip), "inspecting and wearing the bought item is noticed");
            Debug.Log("[Walkthrough] inspect and equip paid");
        }

        // ------------------------------------------------------------------ exit

        private IEnumerator LeaveThroughTheExit()
        {
            yield return Until(() => controller.GateOpen, 10f, "the exit opens when every player has their first item");
            var portal = Object.FindFirstObjectByType<TutorialExitPortal>();
            Assert.IsNotNull(portal, "the exit portal");
            Vector3 inside = Centre(portal.GetComponent<TutorialVolume>());
            Vector3 before = player.transform.position;
            Teleport(new Vector3(inside.x, before.y, inside.z), Vector3.forward);
            var target = Field<Transform>(portal, "returnPoint");
            yield return Until(() => Vector3.Distance(player.transform.position, target.position) < 2f, 8f, "the exit sends the player to the castle");
            Debug.Log($"[Walkthrough] left the tutorial, now at {player.transform.position:F2}");
        }

        private IEnumerator Crouch(CrouchObstacle crouch)
        {
            Assert.IsNotNull(crouch, "crouch obstacle in the corridor");
            var landing = Field<TutorialVolume>(crouch, "landing");
            var start = Field<Transform>(crouch, "start");
            Vector3 dir = Vector3.ProjectOnPlane(Centre(landing) - start.position, Vector3.up).normalized;
            Teleport(start.position + Vector3.up * .1f, dir);
            yield return null;
            Debug.Log($"[Walkthrough] crouch start {start.position:F2} landing {Centre(landing):F2}, body after teleport {player.transform.position:F2}");
            yield return null; yield return null;
            var capsule = player.GetComponent<CrawlCapsule>();
            Assert.IsNotNull(capsule, "the shared player has a crouch capsule");
            var beam = crouch.transform.Find("Low Beam").GetComponent<BoxCollider>().bounds;
            Vector3 entrance = beam.center - dir * beam.extents.z;
            float PastEntrance() => Vector3.Dot(player.transform.position - entrance, dir);
            Down(Key.W);
            yield return Until(() => PastEntrance() > -.7f, 6f, "reach the beam while standing");
            for (int i = 0; i < 45; i++) yield return null;
            Assert.That(capsule.Posture, Is.EqualTo(LowPosture.Standing));
            Assert.That(PastEntrance(), Is.LessThan(0f), "the beam stops the standing player");
            Up(Key.W);
            Down(Key.LeftCtrl);
            yield return Until(() => capsule.Posture == LowPosture.Crouch, 5f, "Ctrl did not lower the player capsule");
            Down(Key.W);
            int frame = 0;
            yield return Until(() => { Look(dir); if (++frame % 45 == 0) Debug.Log($"[Walkthrough] crouch f{frame} body {player.transform.position:F2} W={keyboard.wKey.isPressed} ctrl={keyboard.leftCtrlKey.isPressed} input {mover.MoveInput}"); return controller.StepDone(me, TutorialStep.Crouch); }, 10f, "The crouched player did not clear the beam");
            ReleaseAll();
            Debug.Log("[Walkthrough] crouch paid");
        }
    }
}
