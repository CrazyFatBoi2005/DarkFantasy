using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using DarkFantasy.EventFocus;
using DarkFantasy.Frank;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.Rendering;
using DarkFantasy.UI;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public sealed class ConveyorNightScenePlayTests
    {
        private const string Scene = "Assets/Game/Scenes/FranksConveyor.unity";
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        private SceneSetup[] previousScenes;

        [UnityTest, Timeout(180000)]
        public IEnumerator SoloPlaytestAscendsTheLadderGetsCapturedAndUsesTheCellLatch()
        {
            previousScenes = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.OpenScene(Scene);
            UnityEditor.SessionState.SetString("DarkFantasy.FranksConveyor.LowerProfile", "night");
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();

            var bootstrap = Object.FindAnyObjectByType<FarmSheepPlaytest>();
            Assert.That(bootstrap, Is.Not.Null);
            Assert.That(bootstrap.Launch(host: true, solo: true), Is.True);
            NetworkObject player = null;
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!player && Time.realtimeSinceStartup < deadline)
            {
                player = NetworkManager.Singleton?.LocalClient?.PlayerObject;
                yield return null;
            }
            Assert.That(player, Is.Not.Null, "Solo playtest must spawn the real owner-controlled Watcher.");

            var level = Object.FindAnyObjectByType<ConveyorLevel>();
            var ladder = Read<HouseWindowLadder>(level, "nightCaptureLadder");
            var focus = player.GetComponent<EventFocusPlayer>();
            var actor = player.GetComponent<ConveyorPlayerInteraction>();
            var mover = player.GetComponent<PlayerBodyMover>();
            var net = player.GetComponent<NetPlayer>();
            var cell = Read<DoorInteract>(level, "nightCageDoor");
            var cellArrival = Read<Transform>(level, "nightCageArrival");
            Assert.That(ladder && focus && actor && mover && net && cell && cellArrival, Is.True,
                "The scene and spawned player must have their authored capture references.");

            int renderInterval = UnityEngine.Rendering.OnDemandRendering.renderFrameInterval;
            try
            {
                var menu = Object.FindAnyObjectByType<AdaptiveMainMenu>();
                if (menu) menu.SetSessionMenu(false);
                GameplayCursor.SimulateLocked = true;
                var hands = player.GetComponent<ItemHands>();
                Assert.That(hands, Is.Not.Null);
                if (Read<GameObject>(bootstrap, "networkLantern"))
                {
                    // Let the startup grant complete before testing that the escape ladder accepts the light.
                    deadline = Time.realtimeSinceStartup + 8f;
                    while (!hands.Held && Time.realtimeSinceStartup < deadline) yield return null;
                    Assert.That(hands.Held, Is.Not.Null, "Solo must receive the authored starter lantern.");
                    Assert.That(hands.Held.HandCount, Is.EqualTo(1));
                }

                var sorting = Read<ConveyorSorting>(level, "sorting");
                deadline = Time.realtimeSinceStartup + 45f;
                while ((!level.LowerPreviewActive || !sorting.Docked) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(level.Phase, Is.EqualTo(ConveyorPhase.NightDelivery));
                Assert.That(sorting.Index, Is.EqualTo(7));
                Assert.That(sorting.Docked && sorting.Snapshot.AtInspection, Is.True,
                    "The final sheep has to arrive at the inspection window before the service bolt can open.");
                level.Interact(FarmAction.Release);
                Assert.That(level.Phase, Is.EqualTo(ConveyorPhase.Escape));
                yield return null;

                var ladderAction = ladder.GetComponent<ConveyorInteraction>();
                Assert.That(ladderAction, Is.Not.Null);
                var foot = ladder.transform.TransformPoint(Read<Vector3>(ladder, "foot"));
                var top = ladder.transform.TransformPoint(Read<Vector3>(ladder, "top"));
                var interior = ladder.transform.TransformPoint(Read<Vector3>(ladder, "inside"));
                var exterior = Vector3.ProjectOnPlane(foot - interior, Vector3.up).normalized;
                var facing = Quaternion.LookRotation(top - foot - exterior * .3f);
                var bodyFacing = Quaternion.LookRotation(-exterior);
                var upright = ladder.transform.localRotation;
                foreach (float setback in new[] { .10f, .24f, .41f })
                {
                    net.Teleport(foot + exterior * setback + Vector3.up * .06f, bodyFacing);
                    Physics.SyncTransforms();
                    if (ladderAction.CanUse(actor)) break;
                }
                Assert.That(ladderAction.CanUse(actor), Is.True, "The owner must be able to mount the authored ladder from below.");
                mover.SetEventFocusLook(facing);
                yield return null;
                CaptureWorld("01-ladder-approach");

                Assert.That(ladderAction.CanUse(actor), Is.True,
                    $"After one live frame at the ladder, mounted reach must still be valid. Feet: {actor.transform.position}, foot: {foot}, held: {hands.Held}.");
                var controller = actor.GetComponent<CharacterController>();
                Assert.That(controller && controller.enabled, Is.True,
                    "The owner-controlled capsule must be enabled at the ladder.");
                ladderAction.Use(actor);
                Assert.That(actor.Ladder, Is.SameAs(ladder), "Enter the real window-ladder traversal.");
                mover.Autopilot = true;
                mover.AutoMove = Vector2.up;
                deadline = Time.realtimeSinceStartup + 18f;
                while (GetCaptureStage(level) == "Ready" && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(GetCaptureStage(level), Is.EqualTo("Grabbed"),
                    $"Ascending under input should trigger the actual capture near the sill. Feet: {actor.transform.position}, sill: {top}.");
                Assert.That(focus.IsFocusing && PlayerActionLocks.Blocks(actor), Is.True,
                    "The real event-focus lease must be active on the participating owner.");
                Assert.That(Read<Transform>(level, "sheepCarrier"), Is.Null,
                    "Capturing the carrier must leave the sheep available to the party.");
                mover.AutoMove = Vector2.zero;
                mover.Autopilot = false;
                var frank = Read<GameObject>(level, "frank");
                Assert.That(frank.activeSelf, Is.False, "The empty window holds before the lunge.");
                deadline = Time.realtimeSinceStartup + 10f;
                while (!frank.activeSelf && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(frank.activeSelf, Is.True, "Frank appears at the window on the reveal beat.");
                Assert.That(Read<bool>(ladder, "fallen"), Is.False, "The ladder stays up while Frank grabs the climber.");
                Assert.That(mover.ExternalMotion, Is.True, "The pull owns the captive before they can fall off the ladder.");
                yield return null;
                CaptureWorld("02-window-capture");
                var opening = Read<Transform>(level, "nightWindow");
                Assert.That(opening, Is.Not.Null, "The pull is aligned to the house’s shared window marker.");
                var ragdoll = actor.GetComponent<PlayerRagdoll>();
                Assert.That(ragdoll, Is.Not.Null);
                deadline = Time.realtimeSinceStartup + 10f;
                while (!Read<Rigidbody>(ragdoll, "captureGrip") && Time.realtimeSinceStartup < deadline)
                    yield return null;
                var shoulderGrip = Read<Rigidbody>(ragdoll, "captureGrip");
                Assert.That(shoulderGrip && shoulderGrip.GetComponent<ConfigurableJoint>(), Is.True,
                    "The existing physics rig is pulled at the shoulder.");
                Assert.That(ragdoll.Dead, Is.False, "A capture does not transition the player to death.");
                var grabPose = frank.GetComponentInChildren<FrankGrabPose>();
                var frankAnimator = grabPose.GetComponent<Animator>();
                var forearm = frankAnimator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                var holdingHand = frankAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
                var wristBind = Read<Quaternion>(grabPose, "nightWristBind");
                var wristLimit = Read<float>(grabPose, "nightWristLimit");
                var eventSource = Read<EventFocusSource>(level, "nightCaptureFocus");
                bool observedHoldingHand = false;
                deadline = Time.realtimeSinceStartup + 15f;
                while (focus.IsFocusing && Time.realtimeSinceStartup < deadline)
                {
                    if (Read<bool>(grabPose, "windowPull") && Read<float>(grabPose, "windowReach") >= .999f)
                    {
                        Assert.That(Quaternion.Angle(forearm.rotation * wristBind, holdingHand.rotation),
                            Is.LessThanOrEqualTo(wristLimit + .5f), "The grip must keep the cuff and palm aligned.");
                        observedHoldingHand = true;
                    }
                    yield return null;
                }
                Assert.That(observedHoldingHand, Is.True, "The full grip was visible during the drag.");
                Assert.That(focus.IsFocusing, Is.False, "The captive's strike camera takes over as the pull ends.");
                Assert.That(eventSource.ActiveEventId, Is.Not.Null, "The window event remains active for the witnesses.");
                Assert.That(Read<bool>(ladder, "fallen"), Is.False, "The captive's strike begins before the ladder falls.");
                Assert.That(opening.InverseTransformPoint(actor.transform.position).x, Is.LessThan(-1f),
                    "The captive has gone through the opening before the strike.");
                var face = Read<Transform>(grabPose, "hunterHead");
                var eyes = focus.View.transform;
                Assert.That(Vector3.Dot(eyes.forward, (face.position - eyes.position).normalized), Is.GreaterThan(.80f),
                    "The captive camera still follows Frank after passing the sill.");
                UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = 120;

                // Capture both milestones even if very little editor frame time falls between them.
                deadline = Time.realtimeSinceStartup + 10f;
                while ((!Read<bool>(ladder, "fallen") || Read<float>(level, "nightBlackout") < .999f)
                    && Time.realtimeSinceStartup < deadline)
                    yield return null;
                var fallingLadder = ladder.GetComponent<Rigidbody>();
                Assert.That(Read<bool>(ladder, "fallen"), Is.True);
                Assert.That(fallingLadder && !fallingLadder.isKinematic && fallingLadder.useGravity, Is.True,
                    "The ladder falls as an authoritative rigidbody.");
                Assert.That(GetCaptureStage(level), Is.EqualTo("Grabbed"),
                    "The captive is blacked out during the remaining window focus.");
                Assert.That(Read<float>(level, "nightBlackout"), Is.EqualTo(1f).Within(.001f));
                Assert.That(PlayerActionLocks.Blocks(actor), Is.True);

                deadline = Time.realtimeSinceStartup + 12f;
                while (eventSource.ActiveEventId != null && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(eventSource.ActiveEventId, Is.Null);
                Assert.That(GetCaptureStage(level), Is.EqualTo("Escorting"));
                Assert.That(Quaternion.Angle(upright, ladder.transform.localRotation), Is.GreaterThan(25f));

                deadline = Time.realtimeSinceStartup + 100f;
                while (GetCaptureStage(level) != "Confined" && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(GetCaptureStage(level), Is.EqualTo("Confined"));
                Assert.That(Vector3.Distance(actor.transform.position, cellArrival.position), Is.LessThan(.22f));
                Assert.That(PlayerActionLocks.Blocks(actor), Is.False, "The player can look around after landing in the cell.");
                Assert.That(mover.ExternalMotion, Is.False);
                Assert.That(Read<Rigidbody>(ragdoll, "captureGrip"), Is.Null);
                Assert.That(cell.Open, Is.False);
                yield return null;
                Assert.That(Read<AudioSource>(level, "nightCaptiveAudio")?.clip, Is.Not.Null,
                    "The captive must receive the authored audio instead of the shared ambience.");
                Assert.That(level.GetComponent<FrankHunt>().AwakeForHunt, Is.True,
                    "Frank begins his house patrol after confinement.");
                UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = renderInterval;
                yield return null;
                yield return null;
                CaptureWorld("03-confined");

                var latch = cell.GetComponent<ConveyorInteraction>();
                var closedGate = cell.transform.localRotation;
                Assert.That(latch.CanUse(actor), Is.True, "A solo captive must be able to reach the real inside latch.");
                latch.Use(actor);
                Assert.That(GetCaptureStage(level), Is.EqualTo("Resolved"));
                Assert.That(cell.Open, Is.True);
                Assert.That(PlayerActionLocks.Blocks(actor), Is.False);
                UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = 120;
                deadline = Time.realtimeSinceStartup + 20f;
                while (Quaternion.Angle(closedGate, cell.transform.localRotation) < 80f && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(Quaternion.Angle(closedGate, cell.transform.localRotation), Is.GreaterThanOrEqualTo(80f), "The solo latch opens a path through the animated gate.");
                UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = renderInterval;
                yield return null;
                CaptureWorld("04-solo-latch-open");

                foreach (float setback in new[] { .15f, .30f, .42f })
                {
                    net.Teleport(foot + exterior * setback + Vector3.up * .06f, bodyFacing);
                    Physics.SyncTransforms();
                    if (ladderAction.CanUse(actor)) break;
                }
                Assert.That(ladderAction.CanUse(actor), Is.True, "The fallen ladder grip remains reachable at ground level.");
                ladderAction.Use(actor);
                UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = 120;
                deadline = Time.realtimeSinceStartup + 20f;
                while (Quaternion.Angle(upright, ladder.transform.localRotation) > .5f && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(Quaternion.Angle(upright, ladder.transform.localRotation), Is.LessThanOrEqualTo(.5f));
                foreach (float setback in new[] { .10f, .24f, .41f })
                {
                    net.Teleport(foot + exterior * setback + Vector3.up * .06f, bodyFacing);
                    Physics.SyncTransforms();
                    if (ladderAction.CanUse(actor)) break;
                }
                Assert.That(ladderAction.CanUse(actor), Is.True, "A player can approach and mount the ladder again once it is upright.");
                ladderAction.Use(actor);
                Assert.That(actor.Ladder, Is.SameAs(ladder));
            }
            finally
            {
                UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = renderInterval;
                mover.AutoMove = Vector2.zero;
                mover.Autopilot = false;
                GameplayCursor.SimulateLocked = false;
                if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening) NetworkManager.Singleton.Shutdown();
            }
        }

        [UnityTearDown]
        public IEnumerator RestoreEditor()
        {
            UnityEditor.SessionState.EraseString("DarkFantasy.FranksConveyor.LowerProfile");
            if (Application.isPlaying)
            {
                if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening) NetworkManager.Singleton.Shutdown();
                yield return new ExitPlayMode();
            }
            if (previousScenes != null && previousScenes.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(previousScenes);
            previousScenes = null;
        }

        private static T Read<T>(Component component, string field) =>
            (T)component.GetType().GetField(field, PrivateInstance).GetValue(component);

        private static string GetCaptureStage(ConveyorLevel level)
        {
            object state = Read<object>(level, "nightCapture");
            return state.GetType().GetField("Stage").GetValue(state).ToString();
        }

        private static void CaptureWorld(string name)
        {
            string directory = System.Environment.GetEnvironmentVariable("DF_NIGHT_CAPTURE_DIR");
            if (string.IsNullOrEmpty(directory) ||
                SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var world = Object.FindObjectsByType<ReadablePixelCanvas>()
                .FirstOrDefault(canvas => canvas.isActiveAndEnabled && canvas.WorldTarget);
            if (!world) return;
            var target = world.WorldTarget;
            var previous = RenderTexture.active;
            var frame = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                if (!target.sRGB && QualitySettings.activeColorSpace == ColorSpace.Linear)
                {
                    var colors = frame.GetPixels32();
                    for (int i = 0; i < colors.Length; i++) colors[i] = ((Color)colors[i]).gamma;
                    frame.SetPixels32(colors);
                }
                frame.Apply();
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), frame.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                Object.Destroy(frame);
            }
        }
    }
}
