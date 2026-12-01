using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using DarkFantasy.Dialogue;
using DarkFantasy.EventFocus;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Hints;
using DarkFantasy.Interaction;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class FarmSheepYardTests
    {
        [InputControlLayout(canRunInBackground = true)]
        private sealed class YardTestKeyboard : Keyboard { }

        private const string ScenePath = "Assets/Game/Scenes/FranksConveyor.unity";

        [Test]
        public void YardInitializationKeepsTheRemainingCageWhenSceneCagesAreRemoved()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var round = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<FarmSheepRound>(true)).Single();
                var data = new SerializedObject(round);
                var slots = data.FindProperty("quarantine");
                var remainingDoor = slots.GetArrayElementAtIndex(0).FindPropertyRelative("door").objectReferenceValue;
                Assert.That(remainingDoor, Is.Not.Null);
                slots.arraySize = Math.Max(slots.arraySize, 2);

                for (int i = 1; i < slots.arraySize; i++)
                    slots.GetArrayElementAtIndex(i).FindPropertyRelative("door").objectReferenceValue = null;
                data.ApplyModifiedPropertiesWithoutUndo();

                typeof(FarmSheepRound).GetMethod("InitializeYard", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(round, null);

                var active = new SerializedObject(round).FindProperty("quarantine");
                Assert.That(active.arraySize, Is.EqualTo(1));
                Assert.That(active.GetArrayElementAtIndex(0).FindPropertyRelative("door").objectReferenceValue, Is.EqualTo(remainingDoor));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void YardReusesPrefabsAndKeepsDeliveryPastTheGate()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var round = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<FarmSheepRound>(true)).Single();
                var data = new SerializedObject(round);
                var automaticDoor = Ref<GameObject>(data, "entrance").GetComponentInParent<DoorInteract>();
                Assert.That(automaticDoor, Is.Not.Null);
                Assert.That(automaticDoor.GetComponentsInChildren<InteractionVolume>(true).All(volume => volume.Target),
                    Is.True, "The briefing-controlled entrance must not retain aim volumes for a removed manual action.");
                Assert.That(round.Animals.Count, Is.EqualTo(6));
                Assert.That(round.Animals.Count(sheep => sheep.IsAnomalous), Is.EqualTo(1));
                var sheepAssets = round.Animals.Select(sheep => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(sheep.gameObject)).Distinct();
                CollectionAssert.AreEqual(new[] { "Assets/Game/Art/FarmSheepIntake/FarmIntakeSheep.prefab" }, sheepAssets);
                var identities = round.Animals.Select(sheep => sheep.GetComponent<NetworkObject>().PrefabIdHash).ToArray();
                Assert.That(identities, Has.None.EqualTo(0u));
                Assert.That(identities.Distinct().Count(), Is.EqualTo(identities.Length));
                var pasture = Ref<FarmPushGate>(data, "pastureGate");
                var healthy = Ref<FarmPushGate>(data, "healthyGate");
                Assert.That(pasture, Is.Not.SameAs(healthy));
                Assert.That(Ref<Transform>(data, "frankYard").position.x, Is.GreaterThan(pasture.transform.position.x + 1f));
                foreach (var gate in new[] { pasture, healthy })
                {
                    Assert.That(gate.GetComponent<ConveyorInteraction>(), Is.Null);
                    Assert.That(gate.GetComponentInChildren<DoorInteract>(), Is.Null);
                    Assert.That(gate.GetComponentsInChildren<BoxCollider>().Count(c => !c.isTrigger), Is.EqualTo(2));
                }
                Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(pasture.gameObject),
                    Is.EqualTo(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(healthy.gameObject)));
                var enclosure = Ref<BoxCollider>(data, "healthyEnclosure");
                var target = Ref<BoxCollider>(data, "healthyPen");
                var mouth = Ref<Transform>(data, "healthyMouth");
                Assert.That(FarmSheepRound.InsidePen(enclosure, mouth.position), Is.True);
                Assert.That(FarmSheepRound.InsidePen(target, mouth.position), Is.False);
                Assert.That(FarmSheepRound.InsidePen(target, target.transform.position), Is.True);
                var posts = data.FindProperty("healthyTiePosts");
                for (int i = 0; i < posts.arraySize; i++)
                {
                    var post = (BoxCollider)posts.GetArrayElementAtIndex(i).objectReferenceValue;
                    var volume = InteractionVolume.ForPhysical(post);
                    Assert.That(volume, Is.Not.Null, $"Tie post {i + 1} is aimable in the saved scene.");
                    Assert.That(post.isTrigger, Is.False);
                    Assert.That(volume.Shape.isTrigger, Is.True);
                    Assert.That(volume.Shape.size.x, Is.GreaterThan(post.size.x));
                }
                var cages = data.FindProperty("quarantine");
                int usableCages = 0;
                for (int i = 0; i < cages.arraySize; i++)
                {
                    var slot = cages.GetArrayElementAtIndex(i);
                    var opening = slot.FindPropertyRelative("opening").objectReferenceValue;
                    var door = slot.FindPropertyRelative("door").objectReferenceValue;
                    var seat = slot.FindPropertyRelative("seat").objectReferenceValue;
                    var collider = (BoxCollider)slot.FindPropertyRelative("interactionVolume").objectReferenceValue;
                    if (!opening && !door && !seat && !collider) continue;
                    Assert.That(opening && door && seat && collider, Is.True, $"Quarantine cage {i + 1} is fully configured.");
                    usableCages++;
                    Assert.That(collider.isTrigger, Is.True);
                    Assert.That(collider.size.x, Is.GreaterThan(2.1f));
                    Assert.That(collider.size.y, Is.GreaterThan(1.7f));
                    Assert.That(slot.FindPropertyRelative("signal").objectReferenceValue, Is.Not.Null);
                }
                Assert.That(usableCages, Is.GreaterThanOrEqualTo(round.Animals.Count(sheep => sheep.IsAnomalous)));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void CoachingStartsWithFrankAndSpeaksOnlyAfterTurning()
        {
            Assert.That(FarmSheepRound.CoachingPhase(.3, .65f, 3.4f), Is.EqualTo(1));
            Assert.That(FarmSheepRound.CoachingPhase(.9, .65f, 3.4f), Is.EqualTo(2));
            Assert.That(FarmSheepRound.CoachingPhase(4.3, .65f, 3.4f), Is.EqualTo(3));
            Assert.That(FarmSheepRound.CoachingPhase(5.0, .65f, 3.4f), Is.EqualTo(4));
        }

        [Test]
        public void GateRespondsToForwardPressureAndKeepsTheSweepClear()
        {
            const float width = 3.18f, reach = .73f;
            int Push(float x0, float z0, float x1, float z1) =>
                FarmPushGate.PushDirection(new Vector3(x0, 0, z0), new Vector3(x1, 0, z1), width, reach);
            Assert.That(Push(1.6f, -.9f, 1.6f, -.65f), Is.EqualTo(1));
            Assert.That(Push(1.6f, .9f, 1.6f, .65f), Is.EqualTo(-1));
            Assert.That(Push(1.6f, -.65f, 1.6f, -.65f), Is.Zero);
            Assert.That(Push(1.6f, -.4f, 1.6f, -.6f), Is.Zero);
            Assert.That(Push(1.6f, -2.5f, 1.6f, -.65f), Is.Zero, "Teleporting cannot push a gate.");
            Assert.That(Push(-.4f, -.9f, -.4f, -.65f), Is.Zero, "Moving into the fence cannot operate the gate.");
            Assert.That(FarmPushGate.BlocksReturn(new Vector3(1.6f, 0, -.5f), width, 80f), Is.True);
            Assert.That(FarmPushGate.BlocksReturn(new Vector3(.25f, 0, 1.5f), width, 80f), Is.True);
            Assert.That(FarmPushGate.BlocksReturn(new Vector3(.25f, 0, -1.5f), width, 80f), Is.False);
            Assert.That(FarmPushGate.BlocksReturn(new Vector3(1.6f, 0, 2.1f), width, 80f), Is.False);
        }

        [UnityTest]
        public IEnumerator HostCanInspectResumeLeadReleaseAndQuarantine()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("The farm Play Mode requires graphics.");
            var previous = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.OpenScene(ScenePath);
            if (!Application.isPlaying) yield return new EnterPlayMode();

            var bootstrap = Object.FindAnyObjectByType<FarmSheepPlaytest>();
            Assert.That(bootstrap.Launch(true, true), Is.True);
            NetworkObject body = null;
            var round = Object.FindAnyObjectByType<FarmSheepRound>();
            yield return WaitFor(() => (body = NetworkManager.Singleton.LocalClient?.PlayerObject) && round.IsSpawned, "host spawned");
            var host = body.OwnerClientId;
            var player = body.GetComponent<NetPlayer>();
            var menu = Object.FindAnyObjectByType<DarkFantasy.UI.AdaptiveMainMenu>();
            if (menu) menu.SetSessionMenu(false);
            // The briefing/house route has independent coverage. Begin here at the first yard inspection.
            var flags = BindingFlags.NonPublic | BindingFlags.Instance;
            ((NetworkVariable<byte>)typeof(FarmSheepRound).GetField("stage", flags).GetValue(round)).Value = 3;
            typeof(FarmSheepRound).GetField("party", flags).SetValue(round, new[] { host });
            var data = new SerializedObject(round);
            var ground = Ref<Collider>(data, "ground");
            var camera = body.GetComponent<EventFocusPlayer>();
            var target = Ref<BoxCollider>(data, "healthyPen");
            var enclosure = Ref<BoxCollider>(data, "healthyEnclosure");
            var gate = Ref<FarmPushGate>(data, "healthyGate");
            var pasture = Ref<FarmPushGate>(data, "pastureGate");
            var mark = Ref<Transform>(data, "frankCoachingLook");

            Vector3 Feet(float x, float z)
            {
                Assert.That(ground.Raycast(new Ray(new Vector3(x, 30f, z), Vector3.down), out var hit, 60f), Is.True);
                return hit.point + Vector3.up * .05f;
            }
            void MovePlayer(float x, float z) => player.Teleport(Feet(x, z), Quaternion.identity);
            void MoveSheep(int i, float x, float z)
            {
                var sheep = round.Animals[i];
                sheep.GetComponent<NetworkTransform>().Teleport(Feet(x, z), Quaternion.identity, sheep.transform.localScale);
            }

            IEnumerator WalkAgainst(FarmPushGate targetGate, Vector3 fromLocal, Vector3 direction, bool expectedOpen)
            {
                var from = targetGate.transform.TransformPoint(fromLocal);
                MovePlayer(from.x, from.z);
                yield return null;
                yield return null;
                var controller = body.GetComponent<CharacterController>();
                double deadline = Time.realtimeSinceStartupAsDouble + 3.5;
                while (targetGate.Open != expectedOpen && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    controller.Move(targetGate.transform.TransformDirection(direction) * (1.6f * Time.deltaTime));
                    yield return null;
                }
                Assert.That(targetGate.Open, Is.EqualTo(expectedOpen), $"Walking must move {targetGate.name} without a key. Player: {body.transform.position}");
            }

            var starts = round.Animals.Select(sheep => sheep.transform.position).ToArray();
            yield return WaitFor(() => round.Animals.Where((s, i) => !s.IsAnomalous &&
                Vector3.Distance(s.transform.position, starts[i]) > .45f).Count() >= 2, "healthy sheep roam with the gates closed");
            // Other roaming sheep can walk between the two projected positions. Stage a clear
            // approach to the chosen animal, then make the ordinary server request exactly once.
            var canReach = typeof(FarmSheepRound).GetMethod("CanReach", flags);
            bool ClearApproach() => (bool)canReach.Invoke(round,
                new object[] { body.transform, round.Animals[0].HeadPosition, round.Animals[0].transform });
            MoveSheep(0, -22.9f, 76.8f);
            yield return null;
            string obstacles = "";
            foreach (var direction in new[] { Vector3.forward, Vector3.right, Vector3.left, Vector3.back })
            {
                var position = round.Animals[0].transform.position + direction * 1.15f;
                MovePlayer(position.x, position.z);
                yield return null;
                Physics.SyncTransforms();
                if (ClearApproach()) break;
                var origin = body.transform.position + Vector3.up * 1.28f;
                var delta = round.Animals[0].HeadPosition - origin;
                var blockers = Physics.RaycastAll(origin, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
                obstacles += $" {direction} actor {body.transform.position:F2} sheep {round.Animals[0].transform.position:F2} head {round.Animals[0].HeadPosition:F2} ray [{string.Join(", ", blockers.Select(h => h.collider.name))}]";
            }
            Assert.That(ClearApproach(), Is.True, "No unobstructed approach to the chosen sheep." + obstacles);
            Assert.That(round.CanInspect, Is.True);
            Assert.That(DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(body.transform), Is.True);
            round.Act(FarmSheepRound.Command.Inspect, 0);
            yield return WaitFor(() => round.Sheep(0).Status == FarmSheepRound.Step.Inspecting, "sheep inspection accepted");
            double started = NetworkManager.Singleton.ServerTime.Time;
            typeof(FarmSheepRound).GetField("angle", flags).SetValue(round, new Vector2(18f, 7f));
            round.Aim(0, new Vector2(18f, 7f));
            yield return WaitFor(() => round.Sheep(0).Angles.x == 18f, "head pose changed");
            yield return WaitFor(() => round.Sheep(0).Coaching, "Frank begins the private lesson", 6f);
            Assert.That(NetworkManager.Singleton.ServerTime.Time - started, Is.InRange(4.2, 5.1));
            round.Aim(0, new Vector2(-32f, -9f));
            round.Act(FarmSheepRound.Command.Normal, 0);
            round.Act(FarmSheepRound.Command.Release, 0);
            yield return WaitFor(() => DialogueSpeech.ActiveSubtitleText == "No human eyes. It's healthy. Lead it into the pen.", "first line");
            Assert.That(round.Sheep(0).Status, Is.EqualTo(FarmSheepRound.Step.Inspecting));
            Assert.That(round.Sheep(0).Angles.x, Is.EqualTo(18f));
            Assert.That(camera.IsFocusing, Is.True);
            Assert.That(Vector3.Angle(camera.View.transform.forward, mark.position - camera.View.transform.position), Is.LessThan(15f));
            Capture("frank-line");
            yield return WaitFor(() => DialogueSpeech.ActiveSubtitleText == "Over there!", "second line");
            var signal = Ref<HintSignal>(data, "healthySignal");
            Assert.That(Vector3.Angle(camera.View.transform.forward,
                signal.Anchor + Vector3.up * 1.2f - camera.View.transform.position), Is.LessThan(15f));
            Capture("destination-line");
            yield return WaitFor(() => !round.Sheep(0).Coaching && !camera.IsFocusing, "focus releases and inspection resumes");
            Assert.That(round.Sheep(0).Status, Is.EqualTo(FarmSheepRound.Step.Inspecting));
            yield return WaitFor(() => Vector3.Angle(camera.View.transform.forward,
                round.Animals[0].HeadPosition - camera.View.transform.position) < 10f,
                "the camera returns to the original sheep without another interaction", 3f);
            round.Aim(0, new Vector2(10f, 0f));
            yield return WaitFor(() => round.Sheep(0).Angles.x == 10f, "same sheep accepts input after tutorial");
            Capture("resumed-inspection");
            yield return WaitFor(() => signal.LocalState == HintSignalState.Active, "owner receives destination highlight");
            Assert.That(HintDirector.Instance.Model.Signals.GetState(signal.Id, 1000), Is.Not.EqualTo(HintSignalState.Active));

            round.Act(FarmSheepRound.Command.Normal, 0);
            yield return WaitFor(() => round.Sheep(0).Status == FarmSheepRound.Step.Leading, "healthy verdict attaches rope");
            yield return WalkAgainst(gate, new Vector3(1.59f, 0, -1.05f), Vector3.forward, true);
            yield return WaitFor(() => Mathf.DeltaAngle(0, gate.transform.Find("Left leaf").localEulerAngles.y) < -60 &&
                Mathf.DeltaAngle(0, gate.transform.Find("Right leaf").localEulerAngles.y) > 60,
                "healthy gate swings both leaves away from the player", 5f);
            yield return new WaitForSecondsRealtime(2.6f);
            Assert.That(gate.IsClosed, Is.False, "A player in the opening holds the gate.");
            MovePlayer(-22.9f, 82.45f);
            yield return WaitFor(() => FarmSheepRound.InsidePen(enclosure, round.Animals[0].transform.position), "sheep crosses the threshold");
            Assert.That(round.Sheep(0).Status, Is.EqualTo(FarmSheepRound.Step.Leading), "the threshold must not release the rope");
            Assert.That(FarmSheepRound.InsidePen(target, round.Animals[0].transform.position), Is.False);
            Capture("sheep-at-threshold");
            MovePlayer(-22.9f, 85.7f);
            yield return WaitFor(() => FarmSheepRound.InsidePen(target, round.Animals[0].transform.position), "the lead enters the inner pen");
            Assert.That(round.Sheep(0).Status, Is.EqualTo(FarmSheepRound.Step.Leading), "the sheep is not delivered until tied");
            MoveSheep(0, -22.9f, 83.8f);
            MovePlayer(-23.15f, 88.0f);
            var postRefs = data.FindProperty("healthyTiePosts");
            var posts = Enumerable.Range(0,postRefs.arraySize)
                .Select(i => (BoxCollider)postRefs.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
            int post = Enumerable.Range(0,posts.Length)
                .OrderBy(i => Vector3.Distance(posts[i].bounds.center, new Vector3(-23.15f,-5.4f,89f))).First();
            var upright = posts[post];
            var animal = round.Animals[0];
            Vector3 Knot() => upright.bounds.center;
            float DistanceToKnot() => Vector3.ProjectOnPlane(animal.transform.position - Knot(), Vector3.up).magnitude;
            var mover = body.GetComponent<PlayerBodyMover>();
            IEnumerator AimAt(Vector3 point)
            {
                for (int i = 0; i < 4; i++)
                {
                    mover.SetEventFocusLook(Quaternion.LookRotation(point - camera.View.transform.position));
                    yield return null;
                }
            }
            Keyboard keyboard = null;
            var previousInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            var previousBackground = InputSystem.settings.backgroundBehavior;
            var previousUpdateMode = InputSystem.settings.updateMode;
            try
            {
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
                InputSystem.RegisterLayout<YardTestKeyboard>();
                keyboard = InputSystem.AddDevice<YardTestKeyboard>();
                keyboard.MakeCurrent();
                var bounds = upright.bounds;
                yield return AimAt(bounds.center + Vector3.right * (bounds.extents.x + .06f) +
                    Vector3.up * (bounds.extents.y - .04f));
                var ray = new Ray(camera.View.transform.position, camera.View.transform.forward);
                Assert.That(upright.Raycast(ray, out _, 2.25f), Is.False, "The crosshair is beyond the physical post.");
                Assert.That(DistanceToKnot(), Is.GreaterThan(2.6f), "The sheep still trails beyond the tether radius.");
                var clickVolume = InteractionVolume.ForPhysical(upright).Shape;
                clickVolume.enabled = false;
                try
                {
                    yield return null;
                    Assert.That(round.AimedYardTarget, Is.Null);
                    Capture("post-physical-only");
                    yield return null;
                }
                finally { clickVolume.enabled = true; }
                yield return null;
                Assert.That(round.AimedYardTarget, Is.EqualTo(upright), "An in-reach post offers the tie while the sheep trails.");
                Capture("post-aim-with-sheep-apart");
                yield return null;
                // Re-establish the off-mesh aim after the diagnostic capture and send the same
                // configured interaction the player sees on the enlarged tie-post target.
                yield return AimAt(bounds.center + Vector3.right * (bounds.extents.x + .06f) +
                    Vector3.up * (bounds.extents.y - .04f));
                Assert.That(round.AimedYardTarget, Is.EqualTo(upright));
                var take = DarkFantasy.UI.ControlBindings.KeyFor(DarkFantasy.UI.ControlBindings.Action.Take, Key.E);
                yield return InteractionVolumeTests.SendKeyState(keyboard, new KeyboardState(take));
                yield return InteractionVolumeTests.SendKeyState(keyboard, new KeyboardState());
            }
            finally
            {
                InputSystem.settings.editorInputBehaviorInPlayMode = previousInputBehavior;
                InputSystem.settings.backgroundBehavior = previousBackground;
                InputSystem.settings.updateMode = previousUpdateMode;
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveLayout(nameof(YardTestKeyboard));
            }
            yield return WaitFor(() => round.Sheep(0).Status == FarmSheepRound.Step.Delivered, "tying to any healthy-pen fence post delivers");
            Assert.That(round.Sheep(0).TiePost, Is.EqualTo(post+1));
            yield return WaitFor(() => DistanceToKnot() < 2.58f, "The tethered sheep walks into rope range.");
            var settled = animal.transform.position;
            bool walked = false;
            float roamUntil = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < roamUntil)
            {
                Assert.That(DistanceToKnot(), Is.LessThanOrEqualTo(2.61f), "Roaming respects the rope limit.");
                Assert.That(FarmSheepRound.InsidePen(enclosure, animal.transform.position), Is.True);
                walked |= Vector3.Distance(settled, animal.transform.position) > .45f;
                yield return null;
            }
            Assert.That(walked, Is.True, "The tied sheep continues grazing and walking.");
            MovePlayer(-23.9f, 85.4f);
            yield return AimAt(Vector3.Lerp(animal.transform.position + Vector3.up * .55f, Knot(), .42f));
            Assert.That(animal.GetComponent<LineRenderer>().enabled, Is.True, "The tie rope stays visible as the sheep roams.");
            Capture("tethered-sheep-roaming");
            yield return WaitFor(() => gate.IsClosed, "the empty healthy gate closes on its own", 9f);

            var slot = new SerializedObject(round).FindProperty("quarantine").GetArrayElementAtIndex(0);
            var opening = (Transform)slot.FindPropertyRelative("opening").objectReferenceValue;
            var sheepApproach = opening.TransformPoint(new Vector3(0f, 0f, .65f));
            var playerApproach = opening.TransformPoint(new Vector3(0f, 0f, 1.65f));
            MoveSheep(1, sheepApproach.x, sheepApproach.z);
            MovePlayer(playerApproach.x, playerApproach.z);
            yield return null;
            round.Act(FarmSheepRound.Command.Inspect, 1);
            yield return WaitFor(() => round.Sheep(1).Status == FarmSheepRound.Step.Inspecting, "anomaly inspected");
            yield return WaitFor(() => DialogueSpeech.ActiveSubtitleText == "That one's not right. Take it to quarantine.",
                "the same player receives independent coaching for the anomaly", 8f);
            yield return WaitFor(() => !round.Sheep(1).AwaitingCoaching, "the second lesson releases the inspection", 8f);
            round.Act(FarmSheepRound.Command.Anomaly, 1);
            yield return WaitFor(() => round.Sheep(1).Status == FarmSheepRound.Step.Leading, "anomaly receives the quarantine lead");
            // Stand with the sheep to the side so it cannot occlude the line of sight into the cage.
            var sheepBesideCage = opening.TransformPoint(new Vector3(.85f, 0, .65f));
            MoveSheep(1, sheepBesideCage.x, sheepBesideCage.z);
            Physics.SyncTransforms();
            round.Act(FarmSheepRound.Command.Cage, 1, 0);
            yield return WaitFor(() => round.Sheep(1).Status == FarmSheepRound.Step.Delivered, "the available cage accepts an anomaly");
            var door = (Transform)slot.FindPropertyRelative("door").objectReferenceValue;
            var seat = (Transform)slot.FindPropertyRelative("seat").objectReferenceValue;
            Assert.That(Vector3.Distance(round.Animals[1].transform.position, seat.position), Is.LessThan(.22f));
            MovePlayer(-19.6f, 76.5f);
            yield return null;
            yield return WaitFor(() => Quaternion.Angle(door.localRotation, Quaternion.identity) < 1f, "cage closes when no player is inside");
            var approach = Ref<Transform>(data, "pastureMouth").position;
            MoveSheep(2, approach.x - .4f, approach.z);
            yield return WalkAgainst(pasture, new Vector3(1.59f, 0, 1.08f), Vector3.back, true);
            yield return WaitFor(() => Mathf.DeltaAngle(0, pasture.transform.Find("Left leaf").localEulerAngles.y) > 60,
                "pasture gate opens in the reverse direction", 5f);
            MovePlayer(-19.6f, 76.5f);
            double escapeDeadline = Time.realtimeSinceStartupAsDouble + 21;
            bool SheepOutside() => round.Animals.Any(sheep => sheep.transform.position.x > -16.85f);
            while (!SheepOutside() && Time.realtimeSinceStartupAsDouble < escapeDeadline)
                yield return null;
            Assert.That(SheepOutside(), Is.True, () =>
                $"No sheep crossed the open pasture gate (yaw={pasture.transform.eulerAngles.y:F1}). " +
                string.Join(", ", round.Animals.Select(s => $"{s.name} at {s.transform.position:F2} ({s.LastObstruction})")));
            yield return WaitFor(() => pasture.IsClosed, "the gate returns after the sheep clears both leaves", 18f);
            yield return new ExitPlayMode();
            if (previous.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(previous);
        }

        private static T Ref<T>(SerializedObject data, string field) where T : Object
            => (T)data.FindProperty(field).objectReferenceValue;

        private static IEnumerator WaitFor(Func<bool> predicate, string description, float seconds = 12f)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!predicate() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(predicate(), Is.True, description);
        }

        private static void Capture(string name)
        {
            var directory = Environment.GetEnvironmentVariable("DF_SHEEP_YARD_EVIDENCE");
            if (!string.IsNullOrEmpty(directory)) ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(directory, name + ".png"));
        }
    }
}
