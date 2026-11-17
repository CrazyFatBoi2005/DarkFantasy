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
using UnityEngine.Rendering;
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
        private const string PreviousGameSize = Armed + ".PreviousGameSize";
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
        private static EquipmentCharacterPreview probedPortrait;
        private static Vector3[] previewPoints;
        private static bool preparedGaze;
        private static Quaternion savedGameLook;
        private static float savedPitch, savedYaw;
        private static Transform[] probeBones;
        private static Vector3[] probePositions;
        private static Quaternion[] probeRotations;
        private static int probeSamples;
        private static float maxPoseDrift, maxPoseAngle;
        private static readonly EquipmentHudCell[] FocusCells = { EquipmentHudCell.Head, EquipmentHudCell.Torso,
            EquipmentHudCell.Bracers, EquipmentHudCell.Pants, EquipmentHudCell.Amulet, EquipmentHudCell.HandPrimary };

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
                if (state == PlayModeStateChange.EnteredEditMode) RenderPipelineManager.beginCameraRendering -= ProbeStillPose;
                RenderPipelineManager.endCameraRendering -= VerifySourcePose;
                if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(BackgroundOwned, false)) return;
                Application.runInBackground = SessionState.GetBool(PreviousBackground, false);
                SessionState.SetBool(BackgroundOwned, false);
                RestoreGameSize();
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
            evidence.Clear(); errors.Clear(); stage = 0; launched = false; preparedGaze = false;
            probeBones = null; probePositions = null; probedPortrait = null; previewPoints = null; probeSamples = 0; maxPoseDrift = maxPoseAngle = 0;
            evidence.Add("Review=Cloth equipment " + DateTime.UtcNow.ToString("O"));
            timeout = EditorApplication.timeSinceStartup + 600;
            string failure = Output + "/failure.txt";
            if (File.Exists(failure)) File.Delete(failure);
            if (File.Exists(Output + "/play-report.txt")) File.Delete(Output + "/play-report.txt");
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
                    else if (command == "play-1080") { SetGameSize(1920, 1080); Run(); }
                    else if (command == "play-720") { SetGameSize(1280, 720); Run(); }
                    else if (command == "size-1080")
                    {
                        SetGameSize(1920, 1080); SessionState.EraseInt(PreviousGameSize);
                        File.WriteAllText(Output + "/resolution.txt", "1920x1080 fixed Game view selected " + DateTime.UtcNow.ToString("O"));
                    }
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
                    evidence.Add("Player=" + AssetDatabase.GetAssetPath(Unity.Netcode.NetworkManager.Singleton.NetworkConfig.PlayerPrefab));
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
                    if (Cursor.lockState != CursorLockMode.Locked || AdaptiveMainMenu.IsOpen)
                    {
                        var menu = Object.FindAnyObjectByType<AdaptiveMainMenu>();
                        if (menu) menu.SetSessionMenu(false);
                        Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
                        next = EditorApplication.timeSinceStartup + .7; return;
                    }
                    Require(presenter.GetComponent<GameplayHudView>().IsVisible, "Owner HUD must be visible in real gameplay.");
                    var graphic = presenter.GetComponentsInChildren<Image>().Single(value => value.name == "Real item model");
                    Require(graphic.enabled && graphic.sprite != null, "Held object must have its rendered model thumbnail.");
                    Require(graphic.sprite.texture.GetPixels32().Any(pixel => pixel.a > 16), "Real model must contribute visible pixels.");
                    Capture("held-item"); evidence.Add("Model thumbnail: visible real mesh pixels PASS"); Advance(11, .7); return;
                }
                if (stage == 11)
                {
                    if (!preparedGaze)
                    {
                        var body = hands.GetComponent<SkeletonBody>();
                        var look = Quaternion.Euler(40, hands.transform.eulerAngles.y + 25, 0);
                        if (body) body.SetEventFocusLook(look);
                        AimAtPickup(look); savedGameLook = body ? body.SkullLook : look;
                        var mover = hands.GetComponent<DarkFantasy.Locomotion.PlayerBodyMover>();
                        savedPitch = mover.LookPitch; savedYaw = mover.LookYaw;
                        preparedGaze = true; Advance(11, .7); return;
                    }
                    equipment = hands.GetComponent<DarkFantasy.Equipment.PlayerEquipmentPanel>();
                    if (!equipment.IsOpen && !equipment.OpenWindow())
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
                    if (!equipment.IsOpen || !equipmentWorld || !equipmentWorld.IsOpen)
                    {
                        if (EditorApplication.timeSinceStartup > next + 10)
                            throw new InvalidOperationException("Equipment view readiness: panel=" + equipment.IsOpen
                                + " world=" + (equipmentWorld && equipmentWorld.IsOpen) + " focused=" + Application.isFocused
                                + " eye=" + (hands.OwnerViewCamera ? hands.OwnerViewCamera.name : "none")
                                + " gate=" + GameplayInputGate.IsBlocked + " windows=" + WindowRouter.HasOpenWindows);
                        if (!equipment.IsOpen) equipment.OpenWindow();
                        else if (WindowRouter.IsTop(equipment)) equipment.SetWindowFocus(true);
                        return;
                    }
                    actorPosition = hands.transform.position;
                    inventoryDistance = equipmentWorld.CaptureCamera.orthographicSize;
                    var model = hands.GetComponent<SkeletonBody>().Model;
                    probeBones = new[] { HumanBodyBones.Head, HumanBodyBones.Hips, HumanBodyBones.RightHand }
                        .Select(bone => DarkFantasy.Locomotion.CharacterBones.Resolve(model, bone)).Where(bone => bone != null).ToArray();
                    Require(probeBones.Length == 3, "Still-pose probe requires real head, pelvis and hand bones.");
                    RenderPipelineManager.beginCameraRendering -= ProbeStillPose;
                RenderPipelineManager.endCameraRendering -= VerifySourcePose;
                    RenderPipelineManager.beginCameraRendering += ProbeStillPose;
                    RenderPipelineManager.endCameraRendering += VerifySourcePose;
                    var preview = equipmentWorld.Portrait;
                    File.WriteAllText(Output + "/portrait-geometry.txt", "body=" + preview.BodyBounds + " camera=" + preview.Camera.transform.position + " size=" + preview.Camera.orthographicSize
                        + "\n" + string.Join("\n", probeBones.Select(bone => bone.name + " source=" + bone.position + " scale=" + bone.lossyScale))
                        + "\n" + string.Join("\n", new[] { HumanBodyBones.Head, HumanBodyBones.Hips, HumanBodyBones.RightHand }.Select(bone => bone + " clone=" + preview.Locate(bone)))
                        + "\n" + string.Join("\n", preview.VisualRoot.GetComponentsInChildren<MeshFilter>(true).Select(filter => filter.transform.parent.name + " mesh=" + filter.sharedMesh.bounds + " scale=" + filter.transform.lossyScale
                            + " geometry=" + EquipmentWorldView.TransformBounds(filter.sharedMesh.bounds, filter.transform.localToWorldMatrix))));
                    Capture("inventory-before-drop"); Advance(49, .7); return;
                }
                if (stage == 49)
                {
                    equipment.GetComponentInChildren<EquipmentWindowView>().OpenInventory(FocusCells[0]);
                    Advance(50, .8); return;
                }
                if (stage >= 50 && stage <= 55)
                {
                    var cell = FocusCells[stage - 50];
                    Require(equipmentWorld.Focus == cell && equipmentWorld.HasStandingPresentation, "Held portrait must use canonical standing data: " + cell);
                    if (cell == EquipmentHudCell.Head) VerifyWholeSkull();
                    Capture("held-focus-" + cell.ToString().ToLowerInvariant());
                    Advance(stage + 10, .7); return;
                }
                if (stage >= 60 && stage <= 65)
                {
                    var view = equipment.GetComponentInChildren<EquipmentWindowView>();
                    int index = stage - 60;
                    if (index + 1 < FocusCells.Length) { view.OpenInventory(FocusCells[index + 1]); Advance(51 + index, .8); }
                    else
                    {
                        var candidate = view.GetComponentsInChildren<Button>().Single(button => button.name == "Hand item 0");
                        candidate.onClick.Invoke(); Advance(66, .8);
                    }
                    return;
                }
                if (stage == 66)
                {
                    var view = equipment.GetComponentInChildren<EquipmentWindowView>();
                    Require(view.GetComponentsInChildren<Text>().Any(label => label.name == "Item name" && label.text == item.DisplayName),
                        "Inspecting the actual candidate must update the right description.");
                    Capture("hand-list-inspected"); Advance(67, .7); return;
                }
                if (stage == 67)
                {
                    var view = equipment.GetComponentInChildren<EquipmentWindowView>();
                    Require(view.Back(), "Held focus Back"); Advance(21, 1); return;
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
                    Require(equipmentWorld.IsOpen && equipmentWorld.CaptureCamera, "Inventory camera closed during drop: panel="
                        + equipment.IsOpen + " focused=" + Application.isFocused + " actor=" + hands.transform.position);
                    float after = equipmentWorld.CaptureCamera.orthographicSize;
                    Require(after < inventoryDistance * 1.25f && after > inventoryDistance * .7f, "Dropping a prop must keep the character's framing stable.");
                    Require(Mathf.Abs(after - inventoryDistance) < .03f, "Frozen standing pose must not resize its overview after dropping an item.");
                    Require(Vector3.Distance(actorPosition, hands.transform.position) < .05f, "Inventory framing must not move the actual player.");
                    evidence.Add("Inventory orthographic size before=" + inventoryDistance + " after=" + after + "; dropped prop displaced 12m; actor unmoved PASS");
                    Capture("inventory-after-drop"); Advance(23, .7); return;
                }
                if (stage == 23)
                {
                    equipment.GetComponentInChildren<EquipmentWindowView>().OpenInventory(FocusCells[0]);
                    Advance(30, .8); return;
                }
                if (stage >= 30 && stage <= 35)
                {
                    var cell = FocusCells[stage - 30];
                    Require(equipmentWorld.Focus == cell, "Camera must track the explicitly opened slot " + cell);
                    if (cell == EquipmentHudCell.Head) VerifyWholeSkull();
                    Require(equipment.GetComponentsInChildren<Button>().Count(button => button.name.StartsWith("Cell ")) == 7,
                        "All seven slots must stay available during focused browsing.");
                    Capture("focus-" + cell.ToString().ToLowerInvariant());
                    if (stage == 30)
                        Require(equipmentWorld.CaptureCamera.orthographicSize < inventoryDistance * .65f,
                            "Head focus must move closer than the full-body overview.");
                    Advance(stage + 10, .7); return;
                }
                if (stage >= 40 && stage <= 45)
                {
                    var view = equipment.GetComponentInChildren<EquipmentWindowView>();
                    int index = stage - 40;
                    if (index + 1 < FocusCells.Length)
                    {
                        view.OpenInventory(FocusCells[index + 1]); Advance(31 + index, .8);
                    }
                    else
                    {
                        Require(view.Back(), "Back must return from slot browsing."); Advance(37, .8);
                    }
                    return;
                }
                if (stage == 37)
                {
                    Require(equipmentWorld.Focus == null, "Back must restore overview focus.");
                    Capture("inventory-overview-return"); Advance(38, .7); return;
                }
                if (stage == 38)
                {
                    var body = hands.GetComponent<SkeletonBody>();
                    var mover = hands.GetComponent<DarkFantasy.Locomotion.PlayerBodyMover>();
                    Require(!body || Quaternion.Angle(savedGameLook, body.SkullLook) < .1f, "Inventory must preserve the real skull gaze.");
                    Require(Mathf.Abs(savedPitch - mover.LookPitch) < .1f && Mathf.Abs(savedYaw - mover.LookYaw) < .1f,
                        "Inventory must preserve the actual gameplay look angles.");
                    Require(Vector3.Distance(actorPosition, hands.transform.position) < .05f, "Focus must not move the actual player.");
                    evidence.Add("Frontal overview, six slot focus views, seven cells, Back and preserved gameplay gaze PASS");
                    Require(probeSamples > 30 && maxPoseDrift < .0001f && maxPoseAngle < .01f, "Inventory rendered bones must stay still across animation ticks.");
                    evidence.Add("Source unchanged / frozen replica: samples=" + probeSamples + " maxPositionDrift=" + maxPoseDrift
                        + " maxAngle=" + maxPoseAngle + " canonicalStanding=" + equipmentWorld.HasStandingPresentation + " PASS");
                    var controller = hands.GetComponent<CharacterController>();
                    bool enabled = controller && controller.enabled;
                    if (enabled) controller.enabled = false;
                    hands.transform.position = actorPosition + hands.transform.right * 1.2f;
                    if (enabled) controller.enabled = true;
                    obstruction = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    obstruction.name = "Temporary portrait wall regression";
                    obstruction.transform.position = hands.transform.position + hands.transform.forward * .65f + Vector3.up;
                    obstruction.transform.rotation = Quaternion.LookRotation(hands.transform.forward);
                    obstruction.transform.localScale = new Vector3(2, 3, .1f);
                    Physics.SyncTransforms(); Advance(70, .8); return;
                }
                if (stage == 70)
                {
                    Require(Vector3.Distance(hands.transform.position, actorPosition) > .8f, "Second actual player position must differ from spawn.");
                    Require(Mathf.Abs(equipmentWorld.CaptureCamera.orthographicSize - inventoryDistance) < .03f, "Nearby scene wall/player displacement must not resize the portrait.");
                    Capture("inventory-near-wall");
                    evidence.Add("Actual player displaced 1.2m, solid wall .65m in front: portrait framing stable PASS");
                    Advance(71, .7); return;
                }
                if (stage == 71)
                {
                    Object.DestroyImmediate(obstruction); obstruction = null;
                    var controller = hands.GetComponent<CharacterController>();
                    bool enabled = controller && controller.enabled;
                    if (enabled) controller.enabled = false;
                    hands.transform.position = actorPosition;
                    if (enabled) controller.enabled = true;
                    Physics.SyncTransforms(); Advance(72, .8); return;
                }
                if (stage == 72) { Capture("inventory-final-overview"); Advance(73, .7); return; }
                if (stage == 73) { equipment.CloseWindow(); Advance(74, .7); return; }
                if (stage == 74) { Require(equipment.OpenWindow(), "Reopen actual equipment"); Advance(75, 1); return; }
                if (stage == 75)
                {
                    Require(equipmentWorld.Focus == null, "Reopen must restore overview.");
                    Capture("inventory-reopened"); Advance(76, .7); return;
                }
                if (stage == 76) { equipment.CloseWindow(); Advance(24, .7); return; }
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
        private static void ProbeStillPose(ScriptableRenderContext context, Camera camera)
        {
            if (equipmentWorld == null || !equipmentWorld.IsOpen || camera != equipmentWorld.CaptureCamera || probeBones == null) return;
            probePositions = probeBones.Select(bone => bone.localPosition).ToArray();
            probeRotations = probeBones.Select(bone => bone.localRotation).ToArray();
            var preview = equipmentWorld.Portrait;
            var points = new[] { HumanBodyBones.Head, HumanBodyBones.Hips, HumanBodyBones.RightHand }.Select(bone => preview.Locate(bone).Value).ToArray();
            if (probedPortrait != preview) { probedPortrait = preview; previewPoints = points; }
            for (int i = 0; i < points.Length; i++)
                maxPoseDrift = Mathf.Max(maxPoseDrift, Vector3.Distance(points[i], previewPoints[i]));
            Require(preview.VisualRoot.GetComponentsInChildren<MonoBehaviour>(true).Length == 0, "Replica cannot contain gameplay scripts.");
            probeSamples++;
        }
        private static void VerifySourcePose(ScriptableRenderContext context, Camera camera)
        {
            if (equipmentWorld == null || !equipmentWorld.IsOpen || camera != equipmentWorld.CaptureCamera || probePositions == null) return;
            for (int i = 0; i < probeBones.Length; i++)
            {
                maxPoseDrift = Mathf.Max(maxPoseDrift, Vector3.Distance(probePositions[i], probeBones[i].localPosition));
                maxPoseAngle = Mathf.Max(maxPoseAngle, Quaternion.Angle(probeRotations[i], probeBones[i].localRotation));
            }
        }
        private static void AimAtPickup(Quaternion look)
        {
            var mover = hands.GetComponent<DarkFantasy.Locomotion.PlayerBodyMover>();
            if (!mover) return;
            mover.Autopilot = false;
            mover.BeginRecoveryLook(look);
            mover.EndRecoveryLook();
        }
        private static void Capture(string name)
        {
            if (equipment && equipment.IsOpen && equipmentWorld && equipmentWorld.Portrait != null)
            {
                var view = equipment.GetComponentInChildren<EquipmentWindowView>();
                Canvas.ForceUpdateCanvases();
                var cells = view.GetComponentsInChildren<Button>().Where(button => button.name.StartsWith("Cell ")).ToArray();
                Require(cells.Length == 7, "All seven cells must be visible: " + name);
                var browser = view.GetComponentsInChildren<RectTransform>().FirstOrDefault(rect => rect.name == "Slot inventory");
                var details = view.GetComponentsInChildren<RectTransform>().Single(rect => rect.name == "Item details");
                var portraitViewport = view.GetComponentsInChildren<RectTransform>().Single(rect => rect.name == "Character portrait viewport");
                var portraitRect = UiRect(portraitViewport);
                Require(portraitRect.yMin < 0 && portraitRect.yMax > Screen.height && portraitRect.xMin < 0 && portraitRect.xMax > Screen.width,
                    "Portrait raster edges must stay outside the visible screen: " + name);
                var glyphs = new System.Text.StringBuilder();
                foreach (var label in details.GetComponentsInChildren<Text>().Where(label => label.name.StartsWith("Stat ") && label.text.Length > 0))
                {
                    var mesh = label.canvasRenderer.GetMesh();
                    bool found = label.font.GetCharacterInfo(label.text[0], out var info, label.fontSize);
                    glyphs.AppendLine(label.name + "=" + label.text + " vertices=" + (mesh ? mesh.vertexCount : 0)
                        + " clipping=" + label.canvasRenderer.hasRectClipping + " fontTexture=" + label.font.material.mainTexture.width + "x" + label.font.material.mainTexture.height
                        + " firstGlyph=" + found + " uv=" + info.uvBottomLeft + "/" + info.uvTopRight
                        + " meshUV=" + (mesh && mesh.uv.Length > 0 ? string.Join(",", mesh.uv.Take(4).Select(uv => uv.ToString("F4"))) : "none"));
                }
                File.WriteAllText(Output + "/ui-glyphs-" + name + ".txt", glyphs.ToString());
                foreach (var label in details.GetComponentsInChildren<Text>())
                    Require(!label.canvasRenderer.hasRectClipping, "Unmasked right-card label inherited clipping: " + label.name);
                foreach (var button in cells)
                {
                    var rect = UiRect(button.GetComponent<RectTransform>());
                    Require(rect.xMin >= 0 && rect.xMax <= Screen.width && rect.yMin >= 0 && rect.yMax <= Screen.height, "Cell outside viewport: " + name);
                    Require(!rect.Overlaps(UiRect(details)) && (!browser || !rect.Overlaps(UiRect(browser))), "Cell covered: " + name);
                }
                if (!view.InventoryOpen)
                {
                    var portrait = view.GetComponentsInChildren<RawImage>().Single(image => image.name == "Actual character portrait");
                    float occupancy = UiRect(portrait.rectTransform).height / Screen.height
                        * equipmentWorld.Portrait.BodyBounds.size.y / (2 * equipmentWorld.CaptureCamera.orthographicSize);
                    evidence.Add(name + " viewport=" + Screen.width + "x" + Screen.height + " bodyOccupancy=" + occupancy);
                    Require(occupancy > .54f && occupancy < .66f, "Overview body occupancy must match approved composition.");
                }
            }
            ScreenCapture.CaptureScreenshot(Output + "/" + name + ".png");
        }
        private static Rect UiRect(RectTransform rect)
        {
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
        private static void VerifyWholeSkull()
        {
            var bounds = equipmentWorld.Portrait.HeadBounds;
            Require(bounds.HasValue, "Real modular skull must expose drawn bounds.");
            var camera = equipmentWorld.CaptureCamera;
            foreach (var point in new[] { bounds.Value.min, bounds.Value.max })
            {
                var viewport = camera.WorldToViewportPoint(point);
                Require(viewport.x > .02f && viewport.x < .98f && viewport.y > .02f && viewport.y < .98f,
                    "Head focus must contain the complete drawn skull: " + viewport);
            }
        }
        private static void SetGameSize(int width, int height)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Set review resolution in Edit Mode.");
            var assembly = typeof(EditorWindow).Assembly;
            var type = assembly.GetType("UnityEditor.GameViewSizes");
            var instance = typeof(ScriptableSingleton<>).MakeGenericType(type).GetProperty("instance").GetValue(null);
            var groupType = assembly.GetType("UnityEditor.GameViewSizeGroupType");
            var group = type.GetMethod("GetGroup").Invoke(instance, new[] { Enum.Parse(groupType, "Standalone") });
            var sizeType = assembly.GetType("UnityEditor.GameViewSize");
            var fixedType = assembly.GetType("UnityEditor.GameViewSizeType");
            var size = Activator.CreateInstance(sizeType, Enum.Parse(fixedType, "FixedResolution"), width, height, "Equipment review " + width + "x" + height);
            var getSize = group.GetType().GetMethod("GetGameViewSize");
            int count = (int)group.GetType().GetMethod("GetTotalCount").Invoke(group, null);
            int index = -1;
            for (int i = 0; i < count; i++)
            {
                var existing = getSize.Invoke(group, new object[] { i });
                if ((int)sizeType.GetProperty("width").GetValue(existing) == width
                    && (int)sizeType.GetProperty("height").GetValue(existing) == height) { index = i; break; }
            }
            if (index < 0) { group.GetType().GetMethod("AddCustomSize").Invoke(group, new[] { size }); index = count; }
            var game = EditorWindow.GetWindow(assembly.GetType("UnityEditor.GameView"));
            var selected = game.GetType().GetProperty("selectedSizeIndex");
            SessionState.SetInt(PreviousGameSize, (int)selected.GetValue(game));
            selected.SetValue(game, index); game.Repaint();
        }
        private static void RestoreGameSize()
        {
            int previous = SessionState.GetInt(PreviousGameSize, -1);
            if (previous < 0) return;
            var game = EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
            game.GetType().GetProperty("selectedSizeIndex").SetValue(game, previous);
            SessionState.EraseInt(PreviousGameSize); game.Repaint();
        }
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
            File.WriteAllText(Output + "/editor-state.txt", DateTime.UtcNow.ToString("O") + " cloth-equipment-v1 " + reason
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
                "DarkFantasy.EditorTests.EquipmentWindowViewTests", "DarkFantasy.EditorTests.EquipmentHudLayoutTests",
                "DarkFantasy.EditorTests.EquipmentFocusFramingTests", "DarkFantasy.EditorTests.EquipmentPresentationPoseTests"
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
