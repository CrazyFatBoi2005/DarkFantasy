using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using DarkFantasy.EventFocus;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Items;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class ConveyorLowerPreviewTests
    {
        private const string FarmScene = "Assets/Game/Scenes/FranksConveyor.unity";
        private const string ProfileKey = "DarkFantasy.FranksConveyor.LowerProfile";
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private SceneSetup[] previousScenes;

        [TestCase("Day")]
        [TestCase("Night")]
        public void LowerHostAndJoiningGuestShareTheNgoConnectionHash(string profile)
        {
            var scene = EditorSceneManager.OpenPreviewScene(FarmScene);
            try
            {
                var lobby = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<FarmSheepPlaytest>(true)).Single();
                var manager = lobby.GetComponent<NetworkManager>();
                var config = manager.NetworkConfig;
                var lobbyType = typeof(FarmSheepPlaytest);
                lobbyType.GetField("manager", PrivateInstance).SetValue(lobby, manager);
                var selected = lobbyType.GetField("lowerProfile", PrivateInstance);
                var guest = lobbyType.GetField("lowerGuest", PrivateInstance);
                var configure = lobbyType.GetMethod("ConfigureLowerSession", PrivateInstance);

                void Configure(string selection, bool host, bool explicitGuest)
                {
                    selected.SetValue(lobby, Enum.Parse(selected.FieldType, selection));
                    guest.SetValue(lobby, explicitGuest);
                    config.ConnectionApproval = false;
                    Assert.That(configure.Invoke(lobby, new object[] { host, false }), Is.True);
                }

                Assert.That(config.ConnectionApproval, Is.False, "The authored ordinary lobby uses the standard connection configuration.");
                ulong ordinary = config.GetConfig(cache: false);
                Configure("None", host: false, explicitGuest: false);
                Assert.That(config.ConnectionApproval, Is.False,
                    "Join without an editor profile or guest flag must use the ordinary handshake.");

                Configure(profile, host: true, explicitGuest: false);
                Assert.That(config.ConnectionApproval, Is.True);
                Assert.That(manager.ConnectionApprovalCallback, Is.Not.Null);
                ulong host = config.GetConfig(cache: false);
                Assert.That(host, Is.Not.EqualTo(ordinary), "NGO includes the approval setting in the connection handshake.");

                Configure(profile, host: false, explicitGuest: false);
                Assert.That(config.ConnectionApproval, Is.True,
                    "The editor profile must configure the guest handshake before Join.");
                Assert.That(manager.ConnectionApprovalCallback, Is.Null);
                Assert.That(config.GetConfig(cache: false), Is.EqualTo(host));

                Configure("None", host: false, explicitGuest: true);
                Assert.That(config.ConnectionApproval, Is.True,
                    "The explicit CLI guest flag supplies the join mode without selecting a local phase.");
                Assert.That(config.GetConfig(cache: false), Is.EqualTo(host));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [UnityTest, Timeout(150000)]
        public IEnumerator DayStartsBeforeBellAndShutdownReturnsToTheOrdinaryFarm() =>
            VerifyProfile("day", "daySpawnSlots", ConveyorPhase.Arrival, FarmCheckpoint.LowerLanding, verifyReset: true);

        [UnityTest, Timeout(110000)]
        public IEnumerator NightFeedsSheepToInspectionWithARealLowerCheckpoint() =>
            VerifyProfile("night", "nightSpawnSlots", ConveyorPhase.NightDelivery, FarmCheckpoint.DayBatchDone, verifyReset: false);

        private IEnumerator VerifyProfile(string profile, string slotsField, ConveyorPhase phase, FarmCheckpoint checkpoint,
            bool verifyReset)
        {
            previousScenes = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.OpenScene(FarmScene);
            SessionState.SetString(ProfileKey, profile);
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();

            var lobby = Object.FindAnyObjectByType<FarmSheepPlaytest>();
            var level = Object.FindAnyObjectByType<ConveyorLevel>();
            var round = Object.FindAnyObjectByType<FarmSheepRound>();
            var sorting = Object.FindAnyObjectByType<ConveyorSorting>();
            Assert.That(lobby && level && round && sorting, Is.True);
            var upper = (round.Briefed, round.HouseClosed, round.Ready);
            var message = typeof(ConveyorLevel).GetField("message", PrivateInstance);
            var messageUntil = typeof(ConveyorLevel).GetField("messageUntil", PrivateInstance);
            string surfaceBriefing = (string)message.GetValue(level);
            var slots = new SerializedObject(lobby).FindProperty(slotsField);
            Assert.That(slots.arraySize, Is.EqualTo(4));
            var hostSlot = (Transform)slots.GetArrayElementAtIndex(0).objectReferenceValue;
            Assert.That(hostSlot, Is.Not.Null);

            Assert.That(lobby.Launch(host: true), Is.True);
            yield return WaitFor(() => level.LowerPreviewActive && level.LastCheckpoint == checkpoint, 45f,
                $"Lower {profile} must finish startup and accept its lower checkpoint.");
            var manager = NetworkManager.Singleton;
            var player = manager.LocalClient.PlayerObject;
            Assert.That(player && player.IsSpawned && manager.IsHost, Is.True);
            Assert.That(manager.NetworkConfig.ConnectionApproval, Is.True,
                "The active cooperative lower host must advertise the lower connection configuration.");
            Assert.That(Vector3.Distance(player.transform.position, hostSlot.position), Is.LessThan(.25f));
            Assert.That(player.GetComponent<ItemHands>().Held, Is.Not.Null, "The lower start grants the regular equipment.");
            Assert.That(PlayerActionLocks.Blocks(player), Is.False);
            Assert.That(level.Phase, Is.EqualTo(phase));
            Assert.That(!Equals(message.GetValue(level), surfaceBriefing) || (float)messageUntil.GetValue(level) <= Time.time,
                Is.True, "A direct lower arrival must not display the ordinary upper-farm briefing.");
            Assert.That(FarmLiftNetwork.Active.Lift.AtUpper, Is.False);
            Assert.That(FarmLiftNetwork.Active.Moving, Is.False);
            Assert.That((round.Briefed, round.HouseClosed, round.Ready), Is.EqualTo(upper));
            Assert.That(round.Animals.Select((_, i) => round.Sheep(i).Status),
                Is.All.EqualTo(FarmSheepRound.Step.Waiting));
            Assert.That(level.SurfaceIntakeInProgress, Is.False);
            Assert.That(level.CanUseSurfaceLift, Is.True);
            var raven = Object.FindAnyObjectByType<RavenArrivalLook>();
            Assert.That(raven && raven.IsSpawned, Is.True);
            Assert.That(raven.transform.Find("Raven portal transition"), Is.Null);

            var cargo = sorting.Snapshot;
            Assert.That(sorting.Active, Is.EqualTo(phase == ConveyorPhase.NightDelivery));
            if (phase == ConveyorPhase.NightDelivery)
            {
                Assert.That(cargo.Index, Is.EqualTo(7));
                Assert.That(cargo.Dock, Is.EqualTo(-1), "The night preview feeds the target into the dedicated inspection stop.");
                Assert.That(cargo.Released, Is.EqualTo(0b0111_1111));
                Assert.That(cargo.Motion, Is.EqualTo(CargoMotion.Feeding).Or.EqualTo(CargoMotion.Docked));
            }
            else
            {
                Assert.That(cargo.Index, Is.EqualTo(-1));
                Assert.That(cargo.Released, Is.Zero);
            }

            if (!verifyReset)
            {
                yield return VerifyOccupiedLatch(level, sorting, player.GetComponent<ConveyorPlayerInteraction>(), player.GetComponent<ItemHands>());
                yield break;
            }

            manager.Shutdown();
            yield return WaitFor(() =>
            {
                var replacement = Object.FindAnyObjectByType<FarmSheepPlaytest>();
                return replacement && replacement != lobby;
            }, 20f, "Ending the lower session must reload the ordinary farm and replace its NGO lobby.");

            var ordinaryLobby = Object.FindAnyObjectByType<FarmSheepPlaytest>();
            var ordinaryLevel = Object.FindAnyObjectByType<ConveyorLevel>();
            var previewPlayer = (GameObject)new SerializedObject(ordinaryLobby).FindProperty("preview").objectReferenceValue;
            Assert.That(ordinaryLobby.Launch(host: true, solo: true), Is.True);
            yield return WaitFor(() => NetworkManager.Singleton?.LocalClient?.PlayerObject, 15f,
                "The fresh ordinary lobby must spawn its regular Watcher.");
            var ordinaryPlayer = NetworkManager.Singleton.LocalClient.PlayerObject;
            Assert.That(Vector3.Distance(ordinaryPlayer.transform.position, previewPlayer.transform.position), Is.LessThan(.25f));
            Assert.That(ordinaryLevel.LowerPreviewActive, Is.False);
            Assert.That(ordinaryLevel.SurfaceIntakeInProgress, Is.True);
            Assert.That(ordinaryLevel.LastCheckpoint, Is.EqualTo(FarmCheckpoint.Arrival));
            yield return WaitFor(() =>
            {
                var ordinaryRaven = Object.FindAnyObjectByType<RavenArrivalLook>();
                return ordinaryRaven && ordinaryRaven.IsSpawned && ordinaryRaven.transform.Find("Raven portal transition");
            }, 10f, "The ordinary lobby must prepare the Raven intro after the lower session is cleared.");
        }

        private IEnumerator VerifyOccupiedLatch(ConveyorLevel level, ConveyorSorting sorting,
            ConveyorPlayerInteraction actor, ItemHands hands)
        {
            var crateScene = EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/Tests/EventFocusLab.unity");
            GameObject crate = null;
            try
            {
                var source = crateScene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HeldItem>(true))
                    .First(item => item.HandCount == 2 && item.HasTwoHandGrips);
                crate = Object.Instantiate(source.gameObject);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(crate, actor.gameObject.scene);
            }
            finally { EditorSceneManager.ClosePreviewScene(crateScene); }

            try
            {
                var lantern = hands.Held;
                lantern.Release(Vector3.zero);
                hands.ApplyNetworkHeldItem(lantern, false);
                var heavy = crate.GetComponent<HeldItem>();
                hands.ApplyNetworkHeldItem(heavy, true);
                Assert.That(hands.Held, Is.SameAs(heavy), "Watcher carries the authored two-hand training crate");
                yield return WaitFor(() => sorting.Docked && sorting.Snapshot.AtInspection, 12, "Sheep docks at the genuine service latch");
                var latch = Object.FindObjectsByType<ConveyorInteraction>(FindObjectsInactive.Exclude).Single(c => c.Action == FarmAction.Release);
                var approach = GameObject.Find("Service Latch Approach").transform;
                actor.GetComponent<DarkFantasy.Net.NetPlayer>().Teleport(approach.position + Vector3.up * .05f, approach.rotation);
                yield return null;
                ManifestResult? reply = null;
                void Observe(FarmAction action, int delta, ManifestResult result) { if (action == FarmAction.Release) reply = result; }
                level.LocalStationResult += Observe;
                try
                {
                    var before = sorting.Snapshot;
                    latch.Use(actor);
                    yield return WaitFor(() => reply.HasValue, 5, "Host replies to the attempted latch");
                    Assert.That(reply, Is.EqualTo(ManifestResult.CannotCarry));
                    Assert.That(sorting.Snapshot.Generation, Is.EqualTo(before.Generation));
                    Assert.That(sorting.Snapshot.Motion, Is.EqualTo(CargoMotion.Docked));
                    Assert.That(sorting.Snapshot.Released, Is.EqualTo(before.Released));
                    Assert.That(hands.Held, Is.SameAs(heavy));
                    Assert.That(sorting.Index, Is.EqualTo(7));
                }
                finally { level.LocalStationResult -= Observe; }
            }
            finally { if (crate) Object.Destroy(crate); }
        }

        [UnityTest, Timeout(230000)]
        public IEnumerator OrdinaryIntakeOpensTheLiftAndReachesTheWorkersFirstShift()
        {
            previousScenes = EditorSceneManager.GetSceneManagerSetup();
            SessionState.EraseString(ProfileKey);
            EditorSceneManager.OpenScene(FarmScene);
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            var lobby = Object.FindAnyObjectByType<FarmSheepPlaytest>();
            var level = Object.FindAnyObjectByType<ConveyorLevel>();
            var round = Object.FindAnyObjectByType<FarmSheepRound>();
            var sorting = Object.FindAnyObjectByType<ConveyorSorting>();
            Assert.That(lobby.Launch(true, true), Is.True);
            yield return WaitFor(() => NetworkManager.Singleton?.LocalClient?.PlayerObject && round.IsSpawned, 20, "Ordinary host");
            var actor = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<ConveyorPlayerInteraction>();
            var mover = actor.GetComponent<DarkFantasy.Net.NetPlayer>();
            var lift = FarmLiftNetwork.Active;
            var button = lift.Lift.Cabin.GetComponentsInChildren<ConveyorInteraction>().Single(c => c.Action == FarmAction.LiftToggle);
            var floor = lift.Lift.Cabin.GetComponentsInChildren<Collider>().First(c => c.name == "Cabin floor");
            var allStations = Object.FindObjectsByType<ConveyorInteraction>(FindObjectsInactive.Exclude);
            var bell = allStations.Single(c => c.Action == FarmAction.StartDelivery);
            var worker = allStations.Single(c => c.Action == FarmAction.RepeatLesson);
            var story = Object.FindAnyObjectByType<LowerShiftEvents>();
            var yard = new SerializedObject(round);
            var ground = (Collider)yard.FindProperty("ground").objectReferenceValue;
            var enclosure = (BoxCollider)yard.FindProperty("healthyEnclosure").objectReferenceValue;

            Vector3 Ground(Vector3 p)
            {
                Assert.That(ground.Raycast(new Ray(new Vector3(p.x, 25, p.z), Vector3.down), out var hit, 80f), Is.True);
                return hit.point + Vector3.up * .04f;
            }
            void PositionPlayer(Vector3 feet) => mover.Teleport(feet, Quaternion.identity);
            void PositionSheep(int i, Vector3 feet)
            {
                var sheep = round.Animals[i];
                sheep.GetComponent<Unity.Netcode.Components.NetworkTransform>().Teleport(feet, Quaternion.identity, sheep.transform.localScale);
            }
            void Board()
            {
                Vector3 point = Vector3.MoveTowards(button.transform.position, floor.bounds.center, 1.05f);
                point.y = floor.bounds.max.y + .06f;
                PositionPlayer(point);
            }
            Board();
            yield return null;
            Assert.That(level.LowerPreviewActive, Is.False);
            Assert.That(level.SurfaceIntakeInProgress, Is.True);
            Assert.That(lift.Lift.AtUpper && lift.Lift.ContainsPlayer(actor.transform.position), Is.True);
            lift.Request(button);
            yield return WaitFor(() => lift.LastRefusal == "intake incomplete", 5, "The ordinary unfinished intake holds the upper lift");
            Assert.That(sorting.Active || lift.Moving, Is.False);

            // Start after the surface briefing. Only travel between interactions is shortened;
            // verdicts, tie points, quarantine slots, interlocks and the lift use their real commands.
            var host = NetworkManager.Singleton.LocalClientId;
            ((NetworkVariable<byte>)typeof(FarmSheepRound).GetField("stage", PrivateInstance).GetValue(round)).Value = 3;
            typeof(FarmSheepRound).GetField("party", PrivateInstance).SetValue(round, new[] {host});
            var posts = yard.FindProperty("healthyTiePosts");
            var cages = yard.FindProperty("quarantine");
            int healthy = 0, sick = 0;
            for (int i = 0; i < round.Animals.Count; i++)
            {
                var waiting = Ground(new Vector3(-22.9f, 0, 76.8f));
                PositionSheep(i, waiting);
                PositionPlayer(waiting + Vector3.forward * 1.15f);
                yield return null;
                round.Act(FarmSheepRound.Command.Inspect, i);
                yield return WaitFor(() => round.Sheep(i).Status == FarmSheepRound.Step.Inspecting, 6, $"Surface inspection {i}");
                yield return WaitFor(() => !round.Sheep(i).Coaching && !round.Sheep(i).AwaitingCoaching, 25, "Private coaching releases the inspection");
                bool anomaly = round.Animals[i].IsAnomalous;
                round.Act(anomaly ? FarmSheepRound.Command.Anomaly : FarmSheepRound.Command.Normal, i);
                yield return WaitFor(() => round.Sheep(i).Status == FarmSheepRound.Step.Leading, 5, $"Surface verdict {i}");
                if (anomaly)
                {
                    var opening = (Transform)cages.GetArrayElementAtIndex(sick).FindPropertyRelative("opening").objectReferenceValue;
                    PositionPlayer(Ground(opening.position + opening.forward * .95f));
                    PositionSheep(i, Ground(opening.position + opening.forward * 1.6f + opening.right * .45f));
                    yield return null;
                    round.Act(FarmSheepRound.Command.Cage, i, sick++);
                }
                else
                {
                    var post = (BoxCollider)posts.GetArrayElementAtIndex(healthy).objectReferenceValue;
                    var inward = Vector3.ProjectOnPlane(enclosure.bounds.center - post.bounds.center, Vector3.up).normalized;
                    PositionPlayer(Ground(post.bounds.center + inward * .85f));
                    PositionSheep(i, Ground(post.bounds.center + inward * 1.65f));
                    yield return null;
                    round.Act(FarmSheepRound.Command.Tie, i, healthy++);
                }
                yield return WaitFor(() => round.Sheep(i).Status == FarmSheepRound.Step.Delivered, 6, $"Farm accepts surface animal {i}");
            }
            Board();
            yield return WaitFor(() => round.Ready && level.CanUseSurfaceLift && lift.CanRequest(button, actor), 18, "Settled surface intake unlocks the ordinary descent");
            float upperY = actor.transform.position.y;
            button.Use(actor);
            yield return WaitFor(() => lift.Moving, 4, "Upper lever starts the shared trip");
            yield return WaitFor(() => !lift.Moving && !lift.Lift.AtUpper, 18, "Upper party reached the ordinary lower landing");
            Assert.That(upperY - actor.transform.position.y, Is.GreaterThan(12f));
            Assert.That(story.State.SpokenLines & (1 << (int)LowerShiftCue.Welcome), Is.Zero);
            PositionPlayer(new Vector3(worker.transform.position.x, -25.95f, worker.transform.position.z + 1.1f));
            yield return WaitFor(() => (story.State.SpokenLines & (1 << (int)LowerShiftCue.Welcome)) != 0, 10, "Worker welcomes an ordinary first descent");
            PositionPlayer(new Vector3(bell.transform.position.x, -25.95f, bell.transform.position.z - 1.03f));
            yield return null;
            bell.Use(actor);
            yield return WaitFor(() => level.Phase == ConveyorPhase.DayDelivery && sorting.Active && sorting.Index == 0,
                8, "The ordinary surface entry starts the same first delivery");
        }

        private static IEnumerator WaitFor(Func<bool> ready, float seconds, string failure)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(ready(), Is.True, failure);
        }

        [UnityTearDown]
        public IEnumerator RestoreEditor()
        {
            SessionState.EraseString(ProfileKey);
            if (Application.isPlaying)
            {
                if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening) NetworkManager.Singleton.Shutdown();
                yield return new ExitPlayMode();
            }
            if (previousScenes != null && previousScenes.Any(scene => !string.IsNullOrEmpty(scene.path) && scene.isLoaded && scene.isActive))
                EditorSceneManager.RestoreSceneManagerSetup(previousScenes);
            previousScenes = null;
        }
    }
}
