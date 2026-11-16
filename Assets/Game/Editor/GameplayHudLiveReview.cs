using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Items;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Net;
using DarkFantasy.Skeleton;
using DarkFantasy.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    // Fixed, explicit requests keep scene mutation and screenshots out of normal editor startup.
    [InitializeOnLoad]
    public static class GameplayHudLiveReview
    {
        private const string Output = "output/gameplay-hud-live";
        private const string Armed = "DarkFantasy.GameplayHudLiveReview";
        private const string BackgroundOwned = Armed + ".BackgroundOwned";
        private const string PreviousBackground = Armed + ".PreviousBackground";
        private static readonly List<string> evidence = new List<string>();
        private static readonly List<string> errors = new List<string>();
        private static ItemHands hands;
        private static HeldItem item;
        private static GameplayHudPresenter presenter;
        private static Camera eye;
        private static double next, timeout;
        private static int stage;
        private static GameObject obstruction;
        private static TestRunnerApi tests;
        private static bool runningTests;
        private static bool launched;
        private static double nextStatus;
        private static DarkFantasy.Equipment.PlayerEquipmentPanel equipment;
        private static EquipmentWorldView equipmentWorld;
        private static Vector3 actorPosition;
        private static float inventoryDistance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void KeepReviewRendering()
        {
            if (!SessionState.GetBool(Armed, false)) return;
            SessionState.SetBool(PreviousBackground, Application.runInBackground);
            SessionState.SetBool(BackgroundOwned, true);
            Application.runInBackground = true;
        }

        static GameplayHudLiveReview()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += state =>
            {
                WriteEditorState(state.ToString());
                if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(BackgroundOwned, false)) return;
                Application.runInBackground = SessionState.GetBool(PreviousBackground, false);
                SessionState.SetBool(BackgroundOwned, false);
            };
            Application.logMessageReceived += (message, trace, type) =>
            {
                if (SessionState.GetBool(Armed, false) && (type == LogType.Error || type == LogType.Exception)) errors.Add(message);
            };
        }

        [MenuItem("Dark Fantasy/UI/Gameplay HUD/Review on Farm")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Start in Edit Mode.");
            Directory.CreateDirectory(Output);
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isDirty && !EditorSceneManager.SaveScene(scene, Output + "/" + scene.name + "-before-ui.unity", true))
                    throw new IOException("Could not back up dirty scene " + scene.name);
            }
            GameplayHudBuilder.InstallOnPlayer();
            if (SceneManager.GetActiveScene().path != "Assets/Game/Scenes/FranksConveyor.unity")
                EditorSceneManager.OpenScene("Assets/Game/Scenes/FranksConveyor.unity");
            var game = EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
            game.Show(); game.maximized = true; game.Focus();
            evidence.Clear(); errors.Clear(); stage = 0; launched = false;
            timeout = EditorApplication.timeSinceStartup + 600;
            string failure = Output + "/failure.txt";
            if (File.Exists(failure)) File.Delete(failure);
            SessionState.SetBool(Armed, true);
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                string request = Output + "/request.txt";
                if (File.Exists(request))
                {
                    string command = File.ReadAllText(request).Trim();
                    if (command == "stop")
                    {
                        File.Delete(request); SessionState.SetBool(Armed, false); EditorApplication.isPlaying = false; return;
                    }
                    if (command != "state" && (EditorApplication.isCompiling || EditorApplication.isUpdating)) return;
                    File.Delete(request);
                    if (command == "state") WriteEditorState("requested");
                    else if (command == "play") Run();
                    else if (command == "install") GameplayHudBuilder.InstallOnPlayer();
                    else if (command == "tests") RunTests();
                    else throw new InvalidOperationException("Unknown HUD review request.");
                }
                if (!SessionState.GetBool(Armed, false) || !EditorApplication.isPlaying) return;
                if (EditorApplication.timeSinceStartup > nextStatus)
                {
                    nextStatus = EditorApplication.timeSinceStartup + 2;
                    File.WriteAllText(Output + "/status.txt", "stage=" + stage + " gameTime=" + Time.timeSinceLevelLoad
                        + " cursor=" + Cursor.lockState + " focused=" + Application.isFocused + " background=" + Application.runInBackground
                        + " local=" + (NetPlayer.Local ? NetPlayer.Local.name : "missing") + " held=" + (hands && hands.Held ? hands.Held.name : "none")
                        + " target=" + (hands && hands.GetPickupTarget() ? hands.GetPickupTarget().name : "none")
                        + " eyeForward=" + (eye ? eye.transform.forward.ToString("F2") : "none"));
                }
                if (EditorApplication.timeSinceStartup > timeout) throw new TimeoutException("Farm HUD review stalled at stage " + stage);
                if (EditorApplication.timeSinceStartup < next) return;
                if (stage == 0)
                {
                    var farm = Object.FindFirstObjectByType<FarmSheepPlaytest>();
                    if (!launched && farm)
                    {
                        // A solo HUD proof does not need a cloud voice login or its asynchronous failure noise.
                        var voice = DarkFantasy.Voice.VoiceRuntime.Instance;
                        if (voice)
                        {
                            voice.enabled = false;
                            var voiceHud = voice.GetComponent<DarkFantasy.Voice.VoiceSettingsHud>();
                            if (voiceHud) voiceHud.enabled = false;
                        }
                        Require(farm.Launch(true, true), "Start the real farm solo host through its existing launcher.");
                        launched = true; next = EditorApplication.timeSinceStartup + 3; return;
                    }
                    hands = NetPlayer.Local ? NetPlayer.Local.GetComponent<ItemHands>() :
                        Object.FindObjectsByType<ItemHands>(FindObjectsSortMode.None)
                            .FirstOrDefault(value => value.name == "Player" && value.OwnerViewCamera && !value.IsRemotePresentation);
                    if (!hands || Time.timeSinceLevelLoad < 3) return;
                    foreach (var menu in Object.FindObjectsByType<AdaptiveMainMenu>(FindObjectsSortMode.None)) menu.CloseWindow();
                    Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
                    eye = hands.OwnerViewCamera;
                    presenter = hands.GetComponentInChildren<GameplayHudPresenter>(true);
                    Require(presenter != null, "The real shared Player must contain the production HUD.");
                    item = hands.Held;
                    Require(item != null, "Use the authored starting item; do not grant a generated review item.");
                    evidence.Add("Scene=" + SceneManager.GetActiveScene().path);
                    evidence.Add("Player=" + PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(hands.gameObject));
                    evidence.Add("Actual held item=" + item.name + "; meshes=" + item.GetComponentsInChildren<MeshFilter>(true).Length);
                    presenter.enabled = false; Advance(1, 2); return;
                }
                if (stage == 1)
                {
                    Capture("before-held"); Advance(10, .7); return;
                }
                if (stage == 10) { presenter.enabled = true; Advance(2, 2); return; }
                if (stage == 2)
                {
                    Require(presenter.GetComponent<GameplayHudView>().IsVisible, "Owner HUD must be visible in real gameplay.");
                    var graphic = presenter.GetComponentsInChildren<Image>().Single(value => value.name == "Real item model");
                    Require(graphic.enabled && graphic.sprite != null, "Held object must have its rendered model thumbnail.");
                    Require(graphic.sprite.texture.GetPixels32().Any(pixel => pixel.a > 16), "Real model must contribute visible pixels.");
                    Capture("held-item"); evidence.Add("Model thumbnail: visible real mesh pixels PASS"); Advance(11, .7); return;
                }
                if (stage == 11)
                {
                    equipment = hands.GetComponent<DarkFantasy.Equipment.PlayerEquipmentPanel>();
                    if (!equipment.OpenWindow())
                    {
                        if (EditorApplication.timeSinceStartup < next + 10) return;
                        var network = hands.GetComponent<DarkFantasy.Equipment.NetworkEquipment>();
                        var body = hands.GetComponent<SkeletonBody>();
                        throw new InvalidOperationException("Equipment unavailable: enabled=" + equipment.isActiveAndEnabled
                            + " network=" + (network ? network.isActiveAndEnabled + "/spawned=" + network.IsSpawned + "/owner=" + network.IsOwner + "/ready=" + network.Ready : "none")
                            + " gate=" + GameplayInputGate.IsBlocked + " windows=" + WindowRouter.HasOpenWindows
                            + " actionLock=" + DarkFantasy.EventFocus.PlayerActionLocks.Blocks(hands)
                            + " skeletonLocal=" + (body && body.Local) + " canAct=" + (!body || !body.Controls || body.Controls.CanAct(body)));
                    }
                    else { Advance(20, 1.5); }
                    return;
                }
                if (stage == 3)
                {
                    var bounds = ItemTargetBounds();
                    var look = Quaternion.LookRotation(bounds.center - eye.transform.position);
                    var body = hands.GetComponent<SkeletonBody>();
                    if (body) body.SetEventFocusLook(look);
                    AimAtPickup(look);
                    if (hands.GetPickupTarget() != item)
                    {
                        if (EditorApplication.timeSinceStartup > next + 10) throw new InvalidOperationException(PickupDiagnostic());
                        return;
                    }
                    Advance(4, .7); return;
                }
                if (stage == 4)
                {
                    Require(hands.HudPickupTarget == item, "HUD and real pickup must share the eligible target.");
                    Require(presenter.GetComponentsInChildren<Text>().Any(value => value.text.Contains("E — Взять")), "Actual interaction binding must show E — Взять.");
                    Capture("pickup-prompt"); evidence.Add("Eligible real pickup target and E prompt PASS"); Advance(12, .7); return;
                }
                if (stage == 12)
                {
                    obstruction = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    obstruction.name = "Temporary HUD occlusion test";
                    obstruction.transform.position = Vector3.Lerp(eye.transform.position, ItemTargetBounds().center, .5f);
                    obstruction.transform.localScale = Vector3.one * .3f;
                    Physics.SyncTransforms(); Advance(5, .5); return;
                }
                if (stage == 5)
                {
                    Require(hands.GetPickupTarget() == null && hands.HudPickupTarget == null, "Wall must remove both pickup and its prompt.");
                    evidence.Add("Occluded item: no pickup target PASS");
                    Object.DestroyImmediate(obstruction); Physics.SyncTransforms(); Advance(6, .3); return;
                }
                if (stage == 6)
                {
                    Require(hands.TryTake(), "The same real target must be picked up by ItemHands.TryTake.");
                    Advance(7, 1.2); return;
                }
                if (stage == 7)
                {
                    Require(hands.Held == item && hands.HudPickupTarget == null, "Occupied hand must remove the pickup target.");
                    evidence.Add("Real pickup/occupied hand PASS");
                    Finish(); return;
                }
                if (stage == 20)
                {
                    equipmentWorld = hands.GetComponent<EquipmentWorldView>();
                    Require(equipment.IsOpen && equipmentWorld && equipmentWorld.IsOpen, "Real equipment window and character camera must open.");
                    actorPosition = hands.transform.position;
                    inventoryDistance = Vector3.Distance(equipmentWorld.CaptureCamera.transform.position, actorPosition);
                    Capture("inventory-before-drop"); Advance(21, .7); return;
                }
                if (stage == 21)
                {
                    hands.DropForAssembly();
                    // Move the same real dropped prop away to reproduce stale cached-renderer framing deterministically.
                    item.transform.position = actorPosition + hands.transform.right * 12 + Vector3.up * .3f;
                    Physics.SyncTransforms(); Advance(22, 1.5); return;
                }
                if (stage == 22)
                {
                    Require(hands.Held == null && !item.IsHeld, "The real item must be dropped while the inventory stays open.");
                    float after = Vector3.Distance(equipmentWorld.CaptureCamera.transform.position, hands.transform.position);
                    Require(after < inventoryDistance * 1.25f && after > inventoryDistance * .7f, "Dropping a prop must keep the character's framing stable.");
                    Require(Vector3.Distance(actorPosition, hands.transform.position) < .05f, "Inventory framing must not move the actual player.");
                    evidence.Add("Inventory camera distance before=" + inventoryDistance + " after=" + after + "; dropped prop displaced 12m; actor unmoved PASS");
                    Capture("inventory-after-drop"); Advance(23, .7); return;
                }
                if (stage == 23)
                {
                    equipment.CloseWindow(); Advance(24, .7); return;
                }
                if (stage == 24)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Vector3 ahead = eye.transform.position + Vector3.ProjectOnPlane(eye.transform.forward, Vector3.up).normalized * .25f;
                    var hit = Physics.RaycastAll(ahead + Vector3.up * 6, Vector3.down, 16, ~0, QueryTriggerInteraction.Ignore)
                        .Where(value => !value.transform.IsChildOf(hands.transform) && !value.transform.IsChildOf(item.transform) && value.normal.y > .5f)
                        .OrderBy(value => value.distance).First();
                    var bounds = ItemTargetBounds();
                    item.transform.position += hit.point + Vector3.up * .015f - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                    Physics.SyncTransforms(); Advance(3, 2); return;
                }
            }
            catch (Exception exception)
            {
                bool ownedReview = SessionState.GetBool(Armed, false);
                Directory.CreateDirectory(Output); File.WriteAllText(Output + "/failure.txt", exception.ToString());
                SessionState.SetBool(Armed, false); Debug.LogException(exception);
                if (ownedReview && EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            }
        }

        private static void Advance(int value, double delay)
        {
            stage = value; next = EditorApplication.timeSinceStartup + delay;
            timeout = next + 120;
        }
        private static void AimAtPickup(Quaternion look)
        {
            var mover = hands.GetComponent<DarkFantasy.Locomotion.PlayerBodyMover>();
            if (!mover) return;
            mover.Autopilot = false;
            mover.BeginRecoveryLook(look);
            mover.EndRecoveryLook();
        }
        private static void Capture(string name) => ScreenCapture.CaptureScreenshot(Output + "/" + name + ".png");
        private static Bounds ItemTargetBounds()
        {
            var solids = item.GetComponentsInChildren<Collider>().Where(value => value.enabled && !value.isTrigger).ToArray();
            Require(solids.Length > 0, "The real dropped item must expose a solid collider: held=" + item.IsHeld);
            var bounds = solids[0].bounds;
            foreach (var solid in solids) bounds.Encapsulate(solid.bounds);
            return bounds;
        }
        private static string PickupDiagnostic()
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            float reach = (float)typeof(ItemHands).GetMethod("Reach", flags).Invoke(hands, null);
            float radius = (float)typeof(ItemHands).GetField("castRadius", flags).GetValue(hands);
            var view = hands.OwnerViewCamera;
            var hits = Physics.SphereCastAll(view.transform.position, radius, view.transform.forward, 10, ~0, QueryTriggerInteraction.Ignore)
                .Where(hit => !hit.transform.IsChildOf(hands.transform)).OrderBy(hit => hit.distance).ToArray();
            string nearest = hits.Length == 0 ? "none" : hits[0].collider.name + " at " + hits[0].distance;
            return "Pickup fixture: item=" + item.name + " held=" + item.IsHeld + " carry=" + hands.CanCarryItem(item)
                + " targetWithoutEligibility=" + (hands.GetPickupTarget(false) ? hands.GetPickupTarget(false).name : "none")
                + " reach=" + reach + " distance=" + Vector3.Distance(view.transform.position, ItemTargetBounds().center)
                + " nearest=" + nearest + " view=" + view.name + " eye=" + view.transform.position + " itemBounds=" + ItemTargetBounds();
        }
        private static void Finish()
        {
            evidence.Add("Runtime errors=" + errors.Count);
            Require(errors.Count == 0, string.Join("\n", errors));
            evidence.Add("PASS"); File.WriteAllLines(Output + "/play-report.txt", evidence);
            SessionState.SetBool(Armed, false); EditorApplication.ExitPlaymode();
        }
        private static void WriteEditorState(string reason)
        {
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output + "/editor-state.txt", DateTime.UtcNow.ToString("O") + " minimal-hud-v2 " + reason
                + " playing=" + EditorApplication.isPlaying + " changing=" + EditorApplication.isPlayingOrWillChangePlaymode
                + " paused=" + EditorApplication.isPaused + " compiling=" + EditorApplication.isCompiling + " updating=" + EditorApplication.isUpdating);
        }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static void RunTests()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Tests require Edit Mode.");
            GameplayHudBuilder.InstallOnPlayer();
            var active = SceneManager.GetActiveScene();
            if (active.isDirty && !EditorSceneManager.SaveScene(active, Output + "/before-tests.unity", true)) throw new IOException("Cannot back up dirty test scene.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            tests = ScriptableObject.CreateInstance<TestRunnerApi>(); tests.RegisterCallbacks(new Results()); runningTests = true;
            tests.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, testNames = new[]
            {
                "DarkFantasy.EditorTests.GameplayHudTests", "DarkFantasy.Tests.HeldItemPresentationTests",
                "DarkFantasy.EditorTests.ItemHandsTargetTests", "DarkFantasy.EditorTests.EquipmentItemPreviewTests",
                "DarkFantasy.EditorTests.EquipmentWorldViewTests", "DarkFantasy.EditorTests.EquipmentCameraMathTests",
                "DarkFantasy.EditorTests.EquipmentWindowViewTests", "DarkFantasy.EditorTests.EquipmentHudLayoutTests"
            }}));
        }
        private sealed class Results : ICallbacks
        {
            public void RunStarted(ITestAdaptor value) { }
            public void TestStarted(ITestAdaptor value) { }
            public void TestFinished(ITestResultAdaptor value) { }
            public void RunFinished(ITestResultAdaptor value)
            {
                if (!runningTests) return;
                runningTests = false; TestRunnerApi.SaveResultToFile(value, Output + "/editmode-results.xml");
                File.WriteAllText(Output + "/tests.txt", value.ResultState + " passed=" + value.PassCount + " failed=" + value.FailCount);
                Object.DestroyImmediate(tests); tests = null;
            }
        }
    }
}
