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
        public IEnumerator NightStartsAtDockTwoWithARealLowerCheckpoint() =>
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
                Assert.That(cargo.Dock, Is.EqualTo(1), "The night preview places the target at dock 2.");
                Assert.That(cargo.Released, Is.EqualTo(0b0111_1111));
                Assert.That(sorting.Docked, Is.True);
            }
            else
            {
                Assert.That(cargo.Index, Is.EqualTo(-1));
                Assert.That(cargo.Released, Is.Zero);
            }

            if (!verifyReset) yield break;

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
