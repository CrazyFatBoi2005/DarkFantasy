using System;
using System.Globalization;
using System.IO;
using System.Linq;
using DarkFantasy.Skeleton;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class RevivePoseProbe
    {
        private const string Key = "DarkFantasy.RevivePoseProbe";
        private const string WorkshopKey = "DarkFantasy.SkullGripWorkshopProbe";
        private static SkeletonBody helper, recipient;
        private static SkeletonPartView skull;
        private static SkeletonRevivePose pose;
        private static Vector3 initialGrip;
        private static Mouse probeMouse;
        private static InputSettings originalInputSettings;
        private static int stage;
        private static bool sawPull, sawGather;
        private static int lookStep;
        private static Quaternion viewBeforeLook, bodyBeforeLook;
        private static float releaseWeight;
        private static int lookSamples;
        private static Vector3 pullTarget;
        private static Quaternion pullRotation;
        private static float started, pickedUp;
        private const int CaptureFps = 24, CaptureWidth = 960, CaptureHeight = 540, CaptureFrames = CaptureFps * 7;
        private static Camera captureCamera;
        private static RenderTexture captureTarget;
        private static Texture2D capturePixels;
        private static StreamWriter captureLog;
        private static string captureDirectory;
        private static int captureIndex, lastCapturedFrame, previousCaptureRate;
        static RevivePoseProbe()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
            if (SessionState.GetBool(WorkshopKey, false)) EditorApplication.update += CheckWorkshop;
        }
        [MenuItem("Dark Fantasy/Skeleton/Play Revival Pose Preview")]
        public static void OpenLive()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(SkeletonAssemblyLabSetup.ScenePath);
            SessionState.SetBool(Key + ".Live", true);
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            // The prepared preview is offline; do not add the test scene to the build list.
            var manager = Object.FindAnyObjectByType<Unity.Netcode.NetworkManager>();
            bool restoreSceneSync = manager && manager.NetworkConfig.EnableSceneManagement;
            if (restoreSceneSync) manager.NetworkConfig.EnableSceneManagement = false;
            try { EditorApplication.EnterPlaymode(); }
            finally { if (restoreSceneSync && manager) manager.NetworkConfig.EnableSceneManagement = true; }
        }

        public static void OpenWorkshopLive()
        {
            EditorSceneManager.OpenScene(GripWorkshopSetup.ScenePath);
            SessionState.SetBool(WorkshopKey + ".Live", true);
            SessionState.SetBool(WorkshopKey, true);
            EditorApplication.update += CheckWorkshop;
            EditorApplication.EnterPlaymode();
        }

        public static void RunWorkshop()
        {
            EditorSceneManager.OpenScene(GripWorkshopSetup.ScenePath);
            SessionState.SetBool(WorkshopKey, true);
            EditorApplication.update += CheckWorkshop;
            EditorApplication.EnterPlaymode();
        }

        private static void CheckWorkshop()
        {
            if (!EditorApplication.isPlaying) return;
            var lab = Object.FindAnyObjectByType<DarkFantasy.Items.GripWorkshop>();
            if (!lab || !lab.Draft) return;
            int exit = 0;
            try
            {
                lab.SelectItem(3);
                Require(lab.CurrentItem && lab.CurrentItem.DisplayName == "Череп игрока" && lab.CurrentItem.IsHeld,
                    "Player skull did not equip in Grip Workshop.");
                Require(Resources.Load<DarkFantasy.Items.GripPoseProfile>("Skeleton/PlayerSkullGrip"),
                    "Workshop profile is not available to the live skull.");
                Debug.Log("SKULL_GRIP_PASS: fourth entry equipped and gameplay profile available.");
            }
            catch (Exception error) { Debug.LogException(error); exit = 1; }
            bool live = SessionState.GetBool(WorkshopKey + ".Live", false);
            SessionState.EraseBool(WorkshopKey);
            SessionState.EraseBool(WorkshopKey + ".Live");
            EditorApplication.update -= CheckWorkshop;
            if (live)
            {
                EditorApplication.ExecuteMenuItem("Window/General/Game");
                if (exit == 0) Debug.Log("SKULL_WORKSHOP_LIVE_READY");
            }
            else EditorApplication.Exit(exit);
        }

        public static void Run()
        {
            SessionState.EraseBool(Key + ".Capture");
            StartProbe();
        }

        public static void RunCapture()
        {
            SessionState.SetBool(Key + ".Capture", true);
            StartProbe();
        }

        private static void StartProbe()
        {
            EditorSceneManager.OpenScene(SkeletonAssemblyLabSetup.ScenePath);
            SessionState.EraseBool(Key + ".Live");
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }
        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            bool live = SessionState.GetBool(Key + ".Live", false);
            bool record = SessionState.GetBool(Key + ".Capture", false);
            try
            {
                if (record && captureCamera) CaptureFrame();
                if (stage == 0)
                {
                    var world = Object.FindAnyObjectByType<SkeletonWorld>();
                    var bodies = Object.FindObjectsByType<SkeletonBody>(FindObjectsSortMode.None);
                    if (!world || bodies.Length < 2) return;
                    helper = bodies.Single(b => b.BodyId == 1);
                    var friend = recipient = bodies.Single(b => b.BodyId == 2);
                    foreach (var body in bodies) world.Register(body);
                    pose = helper.GetComponent<SkeletonRevivePose>();
                    if (!pose) return;
                    Require(world.TryKill(friend.BodyId, Vector3.zero), "Could not create the test skull.");
                    skull = world.Part(friend.BodyId * 3);
                    started = Time.realtimeSinceStartup;
                    stage++;
                    return;
                }
                if (Time.realtimeSinceStartup - started > (record ? 120f : 25f)) throw new InvalidOperationException($"Revive pose timed out at stage {stage}, progress {pose.Progress}, mouse {Mouse.current?.leftButton.isPressed}, local {helper.Local}, can interact {helper.CanInteract}.");
                if (stage == 1 && skull.DeathLanded)
                {
                    var lab = Object.FindAnyObjectByType<SkeletonAssemblyLab>();
                    helper.DropOrdinaryItem();
                    helper.World.Request(helper.BodyId, skull.Id, skull.Revision, 0, 0);
                    Require(helper.World.Carried(helper.BodyId) == skull, "Could not pick up: " + helper.World.LastRejection);
                    lab.ShowRevivePreview(helper);
                    if (live)
                    {
                        EditorApplication.ExecuteMenuItem("Window/General/Game");
                        Cursor.lockState = CursorLockMode.None;
                        Cursor.visible = true;
                        Debug.Log("REVIVE_LIVE_READY: skull in hand, hold left mouse button.");
                        Stop();
                        return;
                    }
                    pickedUp = Time.time;
                    stage++;
                }
                else if (stage == 2)
                {
                    if (Time.time - pickedUp < .5f) return;
                    if (probeMouse == null)
                    {
                        initialGrip = helper.transform.InverseTransformPoint(helper.Grip.position);
                        originalInputSettings = InputSystem.settings;
                        var testSettings = Object.Instantiate(originalInputSettings);
                        testSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                        testSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                        InputSystem.settings = testSettings;
                        probeMouse = InputSystem.AddDevice<Mouse>();
                        probeMouse.MakeCurrent();
                        InputSystem.QueueStateEvent(probeMouse, new MouseState().WithButton(MouseButton.Left, true));
                        InputSystem.Update();
                    }
                    if (pose.Progress < .25f) return;
                    Require(pose.PoseWeight >= .99f, "Raise did not complete.");
                    var raised = helper.transform.InverseTransformPoint(helper.Grip.position);
                    Require(raised.y - initialGrip.y > .12f, $"Hand did not rise: {initialGrip} to {raised}.");
                    var shoulder = helper.Socket(helper.CarrySlot);
                    var wrist = helper.Grip.parent;
                    var elbow = wrist.parent;
                    float armLength = Vector3.Distance(shoulder.position, elbow.position) + Vector3.Distance(elbow.position, wrist.position);
                    float extension = Vector3.Distance(wrist.position, shoulder.position) / armLength;
                    float headHeightError = Mathf.Abs(Vector3.Dot(skull.transform.position -
                        helper.Socket(SkeletonSlot.Skull).position, helper.transform.up));
                    Require(extension > .96f && Vector3.Dot(wrist.position - shoulder.position, helper.transform.forward) > .7f * armLength,
                        $"Arm is not extended forward: {extension:P0}.");
                    Require(headHeightError < .05f, $"Held skull is not at head height: {headHeightError:F3} m.");
                    Debug.Log($"REVIVE_REACH: extension {extension:P0}, head height difference {headHeightError:F3} m.");
                    var gripProfile = Resources.Load<DarkFantasy.Items.GripPoseProfile>("Skeleton/PlayerSkullGrip");
                    var expected = gripProfile ? helper.Grip.TransformPoint(gripProfile.ItemPosition) : helper.Grip.position;
                    Require(Vector3.Distance(skull.transform.position, expected) < .04f, "Skull slipped from authored grip.");
                    if (gripProfile)
                        Require(Quaternion.Angle(skull.transform.rotation, helper.Grip.rotation * gripProfile.ItemRotation) < 2f,
                            "Carried skull ignored the workshop rotation.");
                    var screen = helper.PlayerView.WorldToViewportPoint(skull.transform.position);
                    Require(screen.z > 0f && screen.x > .05f && screen.x < .95f && screen.y > .05f && screen.y < .95f,
                        "Prepared Game camera does not frame the skull.");
                    CapturePose();
                    InputSystem.QueueStateEvent(probeMouse, new MouseState());
                    InputSystem.Update();
                    stage++;
                }
                else if (stage == 3)
                {
                    if (pose.PoseWeight > 0f) return;
                    stage++;
                }
                else if (stage == 4)
                {
                    Require(pose.Progress == 0f && helper.World.Carried(helper.BodyId) == skull, "Release changed carry state.");
                    var lowered = helper.transform.InverseTransformPoint(helper.Grip.position);
                    Require(lowered.y < initialGrip.y + .10f, "Hand did not return to ordinary carry.");
                    Require(recipient.AshDead && recipient.Health == 0f && helper.Health == 100f &&
                        !GameObject.Find("Body rising from ground"), "Cancel consumed health, revived player, or kept the proxy.");
                    var ash = GameObject.Find("Cancelled revival ash");
                    Require(ash && ash.transform.Find("Ash").GetComponent<ParticleSystem>().particleCount > 0,
                        "Cancellation did not emit the shared ash effect.");
                    if (record) BeginCapture();
                    InputSystem.QueueStateEvent(probeMouse, new MouseState().WithButton(MouseButton.Left, true));
                    InputSystem.Update();
                    stage++;
                }
                else if (stage == 5)
                {
                    if (recipient.AshDead)
                    {
                        var lab = Object.FindAnyObjectByType<SkeletonAssemblyLab>();
                        if (lookStep == 0 && skull.ReviveProgress > .33f)
                        {
                            lab.SetRevivePreviewFirstPerson(true);
                            lookStep = 1;
                        }
                        else if (lookStep == 1 && skull.ReviveProgress > .39f)
                        {
                            viewBeforeLook = helper.PlayerView.transform.rotation;
                            bodyBeforeLook = helper.transform.rotation;
                            lookSamples = 5;
                            InputSystem.onAfterUpdate += InjectLook;
                            lookStep = 2;
                        }
                        else if (lookStep == 2 && skull.ReviveProgress > .47f)
                        {
                            float viewTurn = Quaternion.Angle(viewBeforeLook, helper.PlayerView.transform.rotation);
                            Require(viewTurn > 35f && Quaternion.Angle(bodyBeforeLook, helper.transform.rotation) < 3f,
                                $"Camera and body did not separate during revival: camera {viewTurn:F1} degrees.");
                            InputSystem.onAfterUpdate -= InjectLook;
                            lab.SetRevivePreviewFirstPerson(false);
                            lookStep = 3;
                            Debug.Log($"REVIVE_LOOK: camera turned {viewTurn:F1} degrees without moving the body.");
                        }
                        if (!sawGather && skull.ReviveProgress > .49f && skull.ReviveProgress < .58f)
                        {
                            var shoulder = helper.Socket(helper.CarrySlot);
                            var wrist = helper.Grip.parent;
                            var elbow = wrist.parent;
                            float length = Vector3.Distance(shoulder.position, elbow.position) +
                                Vector3.Distance(elbow.position, wrist.position);
                            Require(Vector3.Distance(shoulder.position, wrist.position) / length < .93f,
                                "The helper did not perform the gathering gesture.");
                            sawGather = true;
                        }
                        if (!sawPull && skull.ReviveProgress > .86f && skull.ReviveProgress < .96f)
                        {
                            var grip = Resources.Load<DarkFantasy.Items.GripPoseProfile>("Skeleton/PlayerSkullGrip");
                            Vector3 hand = grip ? helper.Grip.TransformPoint(grip.ItemPosition) : helper.Grip.position;
                            Require(skull.Location == PartLocation.Carried && Vector3.Distance(skull.transform.position, hand) > .06f,
                                "Skull did not move towards the neck before being installed.");
                            var effect = skull.GetComponent<SkeletonReviveVisual>();
                            Require(effect && effect.TryHeadPose(1f, out pullTarget, out pullRotation), "No docking pose.");
                            sawPull = true;
                            CapturePose("/tmp/df-revive-pull.png");
                        }
                        return;
                    }
                    Require(sawPull && sawGather && lookStep == 3, "Missed pull, gesture or look during revival.");
                    releaseWeight = pose.PoseWeight;
                    Require(releaseWeight > .5f, "The helper arm snapped down on completion.");
                    float dockGap = Vector3.Distance(pullTarget, skull.transform.position);
                    Require(dockGap < .045f && Quaternion.Angle(pullRotation, skull.transform.rotation) < 6f,
                        $"Pull endpoint differs from installed skull: {dockGap:F3} m.");
                    Debug.Log($"REVIVE_DOCK: preview and installed skull differ by {dockGap:F3} m.");
                    Require(recipient.HasHead && skull.Location == PartLocation.Installed &&
                        skull.Target == recipient.BodyId && !helper.World.Carried(helper.BodyId), "Skull not installed on its owner.");
                    Require(helper.Health == 50f && recipient.Health == 50f, "Half current health was not transferred.");
                    Require(recipient.GetComponent<CharacterController>().enabled &&
                        recipient.Model.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r => r.enabled),
                        "Player body did not return to active play.");
                    Require(!GameObject.Find("Body rising from ground"), "The preview body leaked into play.");
                    var feet = recipient.Model.GetComponentsInChildren<Transform>()
                        .Where(t => t.name.EndsWith(":LeftFoot") || t.name.EndsWith(":RightFoot")).ToArray();
                    Require(feet.Length == 2 && feet.All(t => t.position.y - recipient.transform.position.y < .22f),
                        "Revived legs are not planted near the ground.");
                    CapturePose("/tmp/df-revive-completed.png");
                    stage++;
                }
                else if (stage == 6)
                {
                    if (pose.PoseWeight >= releaseWeight) return;
                    Require(pose.PoseWeight > 0f, "No blended arm lowering was observed.");
                    stage++;
                }
                else if (stage == 7 && pose.PoseWeight <= 0f && (!record || captureIndex == CaptureFrames))
                {
                    Debug.Log("REVIVE_MECHANIC_PASS: gesture, free look, smooth arm lowering, cancel free, completion and health transfer.");
                    if (record) Debug.Log($"REVIVE_CAPTURE_PASS: {captureIndex} frames at {CaptureFps} FPS in {captureDirectory}");
                    Finish(0);
                }
            }
            catch (Exception error) { Debug.LogException(error); if (live) Stop(); else Finish(1); }
        }
        private static void InjectLook()
        {
            if (lookSamples <= 0 || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            lookSamples--;
            probeMouse.MakeCurrent();
            InputState.Change(probeMouse.delta, new Vector2(95f, -18f));
        }

        private static void BeginCapture()
        {
            captureDirectory = Path.Combine("/tmp/df-watcher-revive-runtime", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(captureDirectory);
            captureLog = new StreamWriter(Path.Combine(captureDirectory, "frames.csv"));
            captureLog.WriteLine("frame,game_time,channel_progress,arm_pose_weight,skull_location,helper_health,recipient_health,skull_view_x,skull_view_y");
            captureTarget = new RenderTexture(CaptureWidth, CaptureHeight, 24);
            captureTarget.Create();
            capturePixels = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGB24, false);

            // Keep both bodies in the review shot while the ordinary first-person look check runs.
            var cameraObject = new GameObject("Revive gameplay capture camera");
            captureCamera = cameraObject.AddComponent<Camera>();
            captureCamera.enabled = false;
            captureCamera.clearFlags = CameraClearFlags.SolidColor;
            captureCamera.backgroundColor = new Color(.10f, .11f, .14f);
            captureCamera.fieldOfView = 34f;
            var root = helper.transform;
            var focus = root.position + root.forward * .42f + root.up * .91f;
            cameraObject.transform.position = focus + root.right * 3.5f + root.up * .25f + root.forward * 1.34f;
            cameraObject.transform.LookAt(focus, root.up);

            captureIndex = 0;
            lastCapturedFrame = -1;
            previousCaptureRate = Time.captureFramerate;
            Time.captureFramerate = CaptureFps;
            CaptureFrame();
        }

        private static void CaptureFrame()
        {
            if (lastCapturedFrame == Time.frameCount || captureIndex >= CaptureFrames) return;
            lastCapturedFrame = Time.frameCount;
            var previous = RenderTexture.active;
            try
            {
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(captureCamera,
                    new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = captureTarget });
                RenderTexture.active = captureTarget;
                capturePixels.ReadPixels(new Rect(0f, 0f, CaptureWidth, CaptureHeight), 0, 0);
                capturePixels.Apply();
                File.WriteAllBytes(Path.Combine(captureDirectory, $"{captureIndex:D4}.jpg"), capturePixels.EncodeToJPG(93));
                var skullScreen = captureCamera.WorldToViewportPoint(skull.transform.position);
                captureLog.WriteLine(FormattableString.Invariant($"{captureIndex},{Time.timeAsDouble:F6},{skull.ReviveProgress:F4},{pose.PoseWeight:F4},{skull.Location},{helper.Health:F2},{recipient.Health:F2},{skullScreen.x:F4},{skullScreen.y:F4}"));
                captureIndex++;
            }
            finally { RenderTexture.active = previous; }
        }

        private static void EndCapture()
        {
            if (captureCamera)
            {
                Time.captureFramerate = previousCaptureRate;
                Object.Destroy(captureCamera.gameObject);
            }
            if (captureTarget) { captureTarget.Release(); Object.Destroy(captureTarget); }
            if (capturePixels) Object.Destroy(capturePixels);
            captureCamera = null;
            captureTarget = null;
            capturePixels = null;
            captureLog?.Dispose();
            captureLog = null;
        }

        private static void CapturePose(string path = "/tmp/df-revive-pose.png")
        {
            var view = new GameObject("Revive pose review camera");
            var camera = view.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.10f, .11f, .14f);
            camera.fieldOfView = 33f;
            var focus = helper.transform.position + helper.transform.up * 1.05f;
            view.transform.position = helper.PlayerView.transform.position;
            view.transform.LookAt(focus);
            var target = new RenderTexture(960, 540, 24);
            var pixels = new Texture2D(960, 540, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                target.Create();
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,
                    new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                pixels.Apply();
                System.IO.File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                target.Release();
                Object.Destroy(target);
                Object.Destroy(pixels);
                Object.Destroy(view);
            }
        }

        private static void Require(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException(message);
        }
        private static void Stop()
        {
            EndCapture();
            InputSystem.onAfterUpdate -= InjectLook;
            if (probeMouse != null) { InputSystem.RemoveDevice(probeMouse); probeMouse = null; }
            if (originalInputSettings)
            {
                var testSettings = InputSystem.settings;
                InputSystem.settings = originalInputSettings;
                originalInputSettings = null;
                Object.Destroy(testSettings);
            }
            SessionState.EraseBool(Key);
            SessionState.EraseBool(Key + ".Live");
            SessionState.EraseBool(Key + ".Capture");
            EditorApplication.update -= Tick;
        }
        private static void Finish(int code)
        {
            Stop();
            EditorApplication.Exit(code);
        }
    }
}
