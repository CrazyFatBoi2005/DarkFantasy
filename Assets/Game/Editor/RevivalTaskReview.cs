using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Locomotion;
using DarkFantasy.Skeleton;
using DarkFantasy.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class RevivalTaskReview
    {
        private const string Key = "DarkFantasy.RevivalTaskReview";
        private const string Output = "output/revival-vfx";
        private static SkeletonBody helper, friend;
        private static SkeletonPartView skull;
        private static HoldActionIndicator indicator;
        private static Mouse mouse;
        private static Keyboard keyboard;
        private static GameObject interactionTarget;
        private static Camera sideCamera;
        private static RenderTexture sideTarget;
        private static Texture2D sidePixels;
        private static Quaternion lookBefore, bodyBeforeLook;
        private static int lookStep;
        private static bool looked;
        private static InputSettings originalSettings;
        private static readonly List<InputDevice> disabledDevices = new();
        private static GameObject blocker;
        private static int stage, frame;
        private static float deadline, entered, nextCapture;
        private static bool sawPull, sawAsh, sawRaise;
        private static string mode;

        static RevivalTaskReview()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }

        public static void RunLab() => Open(false);
        public static void RunFarm() => Open(true);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void PrepareReviewInput()
        {
            if (!SessionState.GetBool(Key, false)) return;
            originalSettings = InputSystem.settings;
            var settings = Object.Instantiate(originalSettings);
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings = settings;
            // Desktop input must not alter a recorded test (for example Ctrl can
            // request crawling). Only this Unity process's devices are disabled.
            foreach (var device in InputSystem.devices.ToArray())
            {
                if (!device.enabled) continue;
                disabledDevices.Add(device);
                InputSystem.DisableDevice(device);
            }
            mouse = InputSystem.AddDevice<Mouse>(); mouse.MakeCurrent();
            keyboard = InputSystem.AddDevice<Keyboard>(); keyboard.MakeCurrent();
        }

        private static void Open(bool farm)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Review requires a clean, stopped editor.");
            Directory.CreateDirectory(Output);
            string scenePath = farm ? "Assets/Game/Scenes/FranksConveyor.unity" :
                "Assets/Game/Scenes/Tests/SkeletonAssemblyLab.unity";
            if (farm)
            {
                Directory.CreateDirectory(Output + "/rollback");
                File.Copy(scenePath, Output + "/rollback/FranksConveyor.unity", true);
                File.Copy(scenePath + ".meta", Output + "/rollback/FranksConveyor.unity.meta", true);
            }
            EditorSceneManager.OpenScene(scenePath);
            SessionState.SetBool(Key + ".Farm", farm);
            if (farm)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                var player = GameObject.Find("Player");
                var companion = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab"), scene);
                companion.name = "Revival review companion";
                companion.GetComponent<SkeletonBody>().SetLocalControl(false);
                foreach (var camera in companion.GetComponentsInChildren<Camera>()) camera.enabled = false;
                foreach (var listener in companion.GetComponentsInChildren<AudioListener>()) listener.enabled = false;
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "Temporary revival review floor";
                floor.transform.position = new Vector3(0f, 40f, 0f);
                floor.transform.localScale = new Vector3(14f, 1f, 14f);
                Place(player.transform, new Vector3(-1f, 40.55f, 0f));
                Place(companion.transform, new Vector3(.8f, 40.55f, .5f));
            }
            SessionState.SetBool(Key, true);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterFarmCompanion()
        {
            if (!SessionState.GetBool(Key, false) || !SessionState.GetBool(Key + ".Farm", false)) return;
            var level = Object.FindAnyObjectByType<ConveyorLevel>();
            var companion = GameObject.Find("Revival review companion");
            if (level && companion) level.RegisterCheckpointMember(companion.transform);
        }

        private static void Place(Transform actor, Vector3 position)
        {
            var controller = actor.GetComponent<CharacterController>();
            if (controller) controller.enabled = false;
            actor.SetPositionAndRotation(position, Quaternion.identity);
            if (controller) controller.enabled = true;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (stage == 0)
                {
                    if (Time.timeSinceLevelLoad < 1f) return;
                    mode = SessionState.GetBool(Key + ".Farm", false) ? "farm" : "lab";
                    var world = Object.FindAnyObjectByType<SkeletonWorld>();
                    var bodies = Object.FindObjectsByType<SkeletonBody>();
                    if (!world || bodies.Length < 2) return;
                    helper = mode == "farm" ? GameObject.Find("Player").GetComponent<SkeletonBody>() : bodies.Single(b => b.BodyId == 1);
                    friend = mode == "farm" ? GameObject.Find("Revival review companion").GetComponent<SkeletonBody>() : bodies.Single(b => b.BodyId == 2);
                    helper.SetLocalControl(true); friend.SetLocalControl(false);
                    foreach (var body in bodies) world.Register(body);
                    helper.DropOrdinaryItem();
                    helper.AllowPreviewInput();
                    helper.SetRevivePreviewLook(true);
                    foreach (var body in new[] { helper, friend })
                    {
                        var mover = body.GetComponent<PlayerBodyMover>();
                        if (mover) mover.Autopilot = true;
                    }
                    Require(world.TryKill(friend.BodyId, Vector3.zero), "Could not kill companion.");
                    skull = world.Part(friend.BodyId * 3);
                    indicator = helper.GetComponent<HoldActionIndicator>();
                    Directory.CreateDirectory(Output + "/" + mode);
                    File.WriteAllText(Output + "/" + mode + "/frames.csv",
                        "frame,gameTime,unscaledTime,stage,ready,active,progress\n");
                    deadline = Time.realtimeSinceStartup + 180f;
                    Advance(); return;
                }
                Require(Time.realtimeSinceStartup < deadline, "Review timeout at stage " + stage);
                if (stage >= 2) Capture();
                if (stage == 1 && skull.DeathLanded)
                {
                    helper.World.Request(helper.BodyId, skull.Id, skull.Revision, 0, 0);
                    Require(helper.World.Carried(helper.BodyId) == skull, "Pickup rejected: " + helper.World.LastRejection);
                    var lab = Object.FindAnyObjectByType<SkeletonAssemblyLab>();
                    if (lab) lab.ShowRevivePreview(helper);
                    Advance();
                }
                else if (stage == 2 && Elapsed > .2f)
                {
                    if (mode == "farm")
                    {
                        var mover = helper.GetComponent<PlayerBodyMover>();
                        var stealth = helper.GetComponent<DarkFantasy.Stealth.StealthTarget>();
                        // UHPA detaches the Humanoid Avatar while driving this generic rig.
                        var hips = helper.Model.GetComponentsInChildren<Transform>(true)
                            .Single(t => t.name == "mixamorig:Hips");
                        Require(mover.IsGrounded && (!stealth || !stealth.SneakRequested) &&
                            hips.position.y - helper.transform.position.y > mover.Metrics.Height * .35f,
                            $"Review helper is not standing: grounded={mover.IsGrounded}, crawl={stealth && stealth.SneakRequested}, hips={hips.position.y - helper.transform.position.y:F3}.");
                    }
                    Require(indicator.State.Visible && indicator.State.Ready && indicator.State.Progress == 0f,
                        "No empty ready circle before pressing.");
                    blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    blocker.name = "Temporary blocked revival volume";
                    blocker.transform.position = helper.transform.position + helper.transform.forward * 1.1f + Vector3.up;
                    blocker.transform.localScale = new Vector3(3f, 3f, 2f);
                    Physics.SyncTransforms(); Advance();
                }
                else if (stage == 3 && Elapsed > .2f)
                {
                    Require(indicator.State.Visible && !indicator.State.Ready && indicator.State.Progress == 0f,
                        "Blocked placement did not keep an empty unavailable circle.");
                    Object.Destroy(blocker); Advance();
                }
                else if (stage == 4 && Elapsed > .25f)
                { Press(true); Advance(); }
                else if (stage == 5 && Elapsed > .05f)
                { Press(false); Advance(); }
                else if (stage == 6 && Elapsed > .4f)
                {
                    Require(helper.Health == 100f && friend.AshDead && skull.Location == PartLocation.Carried,
                        "Tap charged health or lost the skull.");
                    Require(indicator.State.Visible && indicator.State.Progress == 0f, "Tap did not reset the circle.");
                    Press(true); Advance();
                }
                else if (stage == 7 && !sawRaise && skull.ReviveProgress > .2f)
                {
                    var shoulder = helper.Socket(helper.CarrySlot);
                    var wrist = helper.Grip.parent;
                    var elbow = wrist.parent;
                    float length = Vector3.Distance(shoulder.position, elbow.position) + Vector3.Distance(elbow.position, wrist.position);
                    LogSkullProjection("before-check");
                    var heldMesh = skull.GetComponentInChildren<MeshRenderer>();
                    var ownMesh = helper.World.Part(helper.BodyId * 3).GetComponentInChildren<MeshRenderer>();
                    Require(Vector3.Distance(shoulder.position, wrist.position) / length > .95f,
                        "Raised arm is not extended.");
                    Require(Mathf.Abs(heldMesh.bounds.center.y - ownMesh.bounds.center.y) < ownMesh.bounds.size.y * .8f,
                        $"Raised skull is outside head height: held={heldMesh.bounds.center.y:F3}, own={ownMesh.bounds.center.y:F3}, headSize={ownMesh.bounds.size.y:F3}.");
                    sawRaise = true;
                    var calibratedView = helper.PlayerView.GetComponent<PlayerHeadCamera>();
                    if (calibratedView && calibratedView.TryGetStandingEyePose(out var expectedEye, out _))
                        Require(Vector3.Distance(helper.PlayerView.transform.position, expectedEye) < .15f,
                            "Revival moved the camera away from its calibrated first-person eye mount.");
                    LogSkullProjection("raised");
                    VerifySkullVisibility();
                }
                else if (stage == 7 && skull.ReviveProgress > .5f)
                {
                    LogSkullProjection("gathered");
                    VerifySkullVisibility();
                    Require(Mathf.Abs(indicator.State.Progress - skull.ReviveProgress) < .04f,
                        "HUD progress differs from confirmed action progress.");
                    Press(false); Advance();
                }
                else if (stage == 8 && Elapsed > .35f)
                {
                    sawAsh = GameObject.Find("Cancelled revival ash");
                    Require(sawAsh && helper.Health == 100f && friend.AshDead &&
                        helper.World.Carried(helper.BodyId) == skull, "Midway cancel did not retain skull, health and ash.");
                    Require(indicator.State.Visible && indicator.State.Progress == 0f, "Cancel circle did not reset.");
                    Press(true); Advance();
                }
                else if (stage == 9)
                {
                    if (lookStep == 0 && skull.ReviveProgress > .3f)
                    {
                        var lab = Object.FindAnyObjectByType<SkeletonAssemblyLab>();
                        if (lab) lab.SetRevivePreviewFirstPerson(true);
                        lookStep = 1;
                    }
                    else if (lookStep == 1 && skull.ReviveProgress > .4f)
                    {
                        lookBefore = helper.PlayerView.transform.rotation;
                        bodyBeforeLook = helper.transform.rotation;
                        InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(170f, -25f));
                        lookStep = 2;
                    }
                    else if (lookStep == 2 && skull.ReviveProgress > .5f)
                    {
                        Require(Quaternion.Angle(lookBefore, helper.PlayerView.transform.rotation) > 5f &&
                            Quaternion.Angle(bodyBeforeLook, helper.transform.rotation) < 2f,
                            "Free look did not rotate camera independently of helper body.");
                        LogSkullProjection("free-look");
                        VerifySkullVisibility();
                        looked = true; lookStep = 3;
                    }
                    if (skull.ReviveProgress > .86f && skull.ReviveProgress < .96f)
                        sawPull |= Vector3.Distance(skull.transform.position, helper.Grip.position) > .06f;
                    if (friend.AshDead) return;
                    Require(sawRaise && sawPull && sawAsh && looked && helper.Health == 50f && friend.Health == 50f && friend.HasHead,
                        "Completion did not dock skull and transfer half health.");
                    Press(false); Advance();
                }
                else if (stage == 10 && Elapsed > .8f)
                {
                    Require(!indicator.State.Visible && helper.GetComponent<SkeletonRevivePose>().PoseWeight == 0f,
                        "Successful action did not hide ring and lower arm.");
                    var interactor = helper.GetComponent<ConveyorPlayerInteraction>();
                    if (!interactor) interactor = helper.gameObject.AddComponent<ConveyorPlayerInteraction>();
                    interactionTarget = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    interactionTarget.name = "Temporary long interaction review target";
                    interactionTarget.transform.position = helper.PlayerView.transform.position + helper.PlayerView.transform.forward * 1.5f;
                    interactionTarget.transform.localScale = Vector3.one * .4f;
                    interactionTarget.AddComponent<ConveyorInteraction>().Configure(FarmAction.Pump,
                        "Проверка удержания насоса", Object.FindAnyObjectByType<ConveyorLevel>());
                    keyboard.MakeCurrent();
                    Physics.SyncTransforms(); Advance();
                }
                else if (stage == 11 && Elapsed > .3f)
                {
                    Require(indicator.State.Visible && indicator.State.Ready && indicator.State.Progress == 0f,
                        "Other long action has no preview.");
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(UnityEngine.InputSystem.Key.F)); InputSystem.Update(); Advance();
                }
                else if (stage == 12 && Elapsed > .6f)
                {
                    Require(indicator.State.Active && indicator.State.Progress > 0f && indicator.State.Progress < 1f,
                        "Other long action did not drive the shared ring.");
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); InputSystem.Update(); Advance();
                }
                else if (stage == 13 && Elapsed > .15f)
                {
                    Require(indicator.State.Visible && indicator.State.Progress == 0f, "F release did not reset shared ring.");
                    interactionTarget.GetComponent<ConveyorInteraction>().Configure(FarmAction.Inspect,
                        "Мгновенное действие", null); Advance();
                }
                else if (stage == 14 && Elapsed > .15f)
                {
                    Require(!indicator.State.Visible, "Instant interaction advertised a hold.");
                    interactionTarget.GetComponent<ConveyorInteraction>().Configure(FarmAction.Pump,
                        "Проверка потери цели", null); Advance();
                }
                else if (stage == 15 && Elapsed > .15f)
                {
                    Require(indicator.State.Visible, "Long target preview did not return.");
                    interactionTarget.transform.position += Vector3.up * 20f;
                    Physics.SyncTransforms(); Advance();
                }
                else if (stage == 16 && Elapsed > .15f)
                {
                    Require(!indicator.State.Visible, "Lost target did not hide ring.");
                    Debug.Log("REVIVAL_TASK_" + mode.ToUpperInvariant() + "_PASS");
                    File.WriteAllText(Output + "/" + mode + "-result.txt", "PASS: preview, blocked preview, tap, midway cancel, ash, progress, docking, health, arm lowering, second hold action, instant action, target loss.");
                    Finish(0);
                }
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/review-error.txt", error.ToString());
                Debug.LogException(error); Finish(1);
            }
        }

        private static float Elapsed => Time.realtimeSinceStartup - entered;
        private static void VerifySkullVisibility()
        {
            var mesh = skull.GetComponentInChildren<MeshRenderer>();
            var view = helper.PlayerView;
            var centre = view.WorldToViewportPoint(mesh.bounds.center);
            Require(centre.z > view.nearClipPlane && centre.x > .65f && centre.x < 1f &&
                centre.y > .2f && centre.y < .8f,
                "Raised skull is outside the visible side of the gaze: " + centre.ToString("F3"));
            var ray = view.ViewportPointToRay(new Vector3(.5f, .5f));
            var localRay = new Ray(mesh.transform.InverseTransformPoint(ray.origin),
                mesh.transform.InverseTransformVector(ray.direction));
            Require(!mesh.localBounds.IntersectRay(localRay), "Raised skull covers the reticle.");
        }

        private static void LogSkullProjection(string phase)
        {
            var renderer = skull.GetComponentInChildren<MeshRenderer>();
            var bounds = renderer.localBounds;
            var centre = helper.PlayerView.WorldToViewportPoint(renderer.transform.TransformPoint(bounds.center));
            Debug.Log($"[RevivalPose] {phase} progress={skull.ReviveProgress:F3} centre={centre.ToString("F3")} eye={helper.PlayerView.transform.position.ToString("F3")} skull={skull.transform.position.ToString("F3")} own={helper.Socket(SkeletonSlot.Skull).position.ToString("F3")} wrist={helper.Grip.parent.position.ToString("F3")} shoulder={helper.Socket(helper.CarrySlot).position.ToString("F3")}");
        }

        private static void Advance() { stage++; entered = Time.realtimeSinceStartup; }
        private static void Press(bool value)
        {
            mouse.MakeCurrent();
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, value));
            InputSystem.Update();
        }

        private static void Capture()
        {
            if (Time.realtimeSinceStartup < nextCapture) return;
            nextCapture = Time.realtimeSinceStartup + .125f;
            string filename = "frame-" + (frame++).ToString("D4") + ".png";
            File.AppendAllText(Output + "/" + mode + "/frames.csv", FormattableString.Invariant(
                $"{frame - 1},{Time.timeAsDouble:F6},{Time.unscaledTimeAsDouble:F6},{stage},{indicator.State.Ready},{indicator.State.Active},{indicator.State.Progress:F4}\n"));
            if (!sideCamera)
            {
                sideCamera = new GameObject("Temporary revival side camera").AddComponent<Camera>();
                sideCamera.CopyFrom(helper.PlayerView); sideCamera.cullingMask = ~0; sideCamera.enabled = false;
                sideTarget = new RenderTexture(960, 540, 24); sideTarget.Create();
                sidePixels = new Texture2D(960, 540, TextureFormat.RGB24, false);
                Directory.CreateDirectory(Output + "/" + mode + "-side");
            }
            // Batch editors have no Game View. Render the real local camera and its
            // actual HUD into a target, restoring the overlay before the side view.
            var preview = Object.FindAnyObjectByType<SkeletonRevivePreviewCamera>();
            var helperCamera = preview && preview.enabled && preview.PreviewView ? preview.PreviewView : helper.PlayerView;
            var originalTarget = helperCamera.targetTexture;
            helperCamera.targetTexture = sideTarget;
            // The transient HUD uses DontSave, so ordinary scene searches omit it.
            var hud = Resources.FindObjectsOfTypeAll<Canvas>().FirstOrDefault(c =>
                c.name == "Hold action HUD" && c.isActiveAndEnabled && c.gameObject.scene.IsValid());
            Require(!indicator.State.Visible || hud, "Visible hold HUD was not found for native capture.");
            RenderMode oldMode = hud ? hud.renderMode : RenderMode.ScreenSpaceOverlay;
            Camera oldCamera = hud ? hud.worldCamera : null;
            float oldDistance = hud ? hud.planeDistance : 0f;
            try
            {
                if (hud)
                {
                    hud.renderMode = RenderMode.ScreenSpaceCamera;
                    hud.worldCamera = helperCamera;
                    hud.planeDistance = helperCamera.nearClipPlane + .1f;
                    Canvas.ForceUpdateCanvases();
                }
                CaptureCamera(helperCamera, Output + "/" + mode + "/" + filename);
            }
            finally
            {
                if (hud)
                {
                    helperCamera.targetTexture = originalTarget;
                    hud.renderMode = oldMode; hud.worldCamera = oldCamera; hud.planeDistance = oldDistance;
                    Canvas.ForceUpdateCanvases();
                }
            }
            helperCamera.targetTexture = originalTarget;
            var centre = helper.transform.position + helper.transform.forward * .6f + Vector3.up;
            sideCamera.transform.position = centre + helper.transform.right * -2.6f + helper.transform.forward * 1.8f + Vector3.up * .5f;
            sideCamera.transform.LookAt(centre);
            CaptureCamera(sideCamera, Output + "/" + mode + "-side/" + filename);
        }

        private static void CaptureCamera(Camera camera, string path)
        {
            var previous = RenderTexture.active;
            try
            {
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,
                    new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = sideTarget });
                RenderTexture.active = sideTarget;
                sidePixels.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); sidePixels.Apply();
                File.WriteAllBytes(path, sidePixels.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; }
        }
        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }

        private static void Finish(int code)
        {
            SessionState.EraseBool(Key); SessionState.EraseBool(Key + ".Farm");
            EditorApplication.update -= Tick;
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            foreach (var device in disabledDevices)
                if (device.added) InputSystem.EnableDevice(device);
            disabledDevices.Clear();
            if (sideTarget)
            {
                foreach (var camera in Resources.FindObjectsOfTypeAll<Camera>())
                    if (camera.targetTexture == sideTarget) camera.targetTexture = null;
                if (RenderTexture.active == sideTarget) RenderTexture.active = null;
                sideTarget.Release(); Object.Destroy(sideTarget);
            }
            if (sidePixels) Object.Destroy(sidePixels);
            if (sideCamera) Object.Destroy(sideCamera.gameObject);
            if (originalSettings)
            {
                var settings = InputSystem.settings;
                InputSystem.settings = originalSettings;
                Object.Destroy(settings);
            }
            EditorApplication.Exit(code);
        }
    }
}
