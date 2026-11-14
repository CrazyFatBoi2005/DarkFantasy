using System;
using System.Collections;
using System.Collections.Generic;
using DarkFantasy.Castle;
using DarkFantasy.EditorTools;
using DarkFantasy.Equipment;
using DarkFantasy.Net;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    /// <summary>
    /// In-process host and client NetworkManagers (the pattern of <c>NetworkEquipmentTests</c>) against the real castle controller and runtime.
    /// Movement of a body is driven by teleporting its server copy, which is exactly what the server reads from a replicated owner transform;
    /// real jumping and crouching on an owner are not simulated here. These tests were written without being run in this checkout.
    /// </summary>
    public class CastleNetworkTests
    {
        private readonly List<NetworkManager> managers = new List<NetworkManager>();
        private readonly List<GameObject> scratch = new List<GameObject>();
                private ushort port;

        private NetworkManager MakeManager(string name)
        {
            var go = new GameObject(name);
            var manager = go.AddComponent<NetworkManager>(); managers.Add(manager);
            manager.NetworkConfig = new NetworkConfig();
            var transport = go.AddComponent<UnityTransport>(); transport.SetConnectionData("127.0.0.1", port, "127.0.0.1");
            manager.NetworkConfig.NetworkTransport = transport; manager.NetworkConfig.EnableSceneManagement = false;
            manager.NetworkConfig.PlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CastleTestAssets.PlayerPath);
            manager.NetworkConfig.ConnectionApproval = false;
            manager.AddNetworkPrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CastleTestAssets.PlayerPath));
            manager.AddNetworkPrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CastleTestAssets.ControllerPath));
            // The HUD builds uGUI; keep it out of the network tests. The runtime itself is the real one.
            var hud = go.AddComponent<CastleHud>(); hud.enabled = false;
            return manager;
        }

        /// <summary>Waits on the UNSCALED clock, the one every castle timer uses (grace, duplicate window, cooldowns); scaled time can run at another speed.</summary>
        private static IEnumerator Pause(float seconds)
        {
            double end = Time.unscaledTimeAsDouble + seconds;
            while (Time.unscaledTimeAsDouble < end) yield return null;
        }

        private static IEnumerator Until(Func<bool> predicate, string description, float timeout = 25f)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!predicate() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(predicate(), description);
        }

        /// <summary>Everything that must run after Play Mode started. Edit-mode instructions (recompile, enter play) are yielded inline by each test body.</summary>
        private void InPlay(ushort testPort)
        {
            port = testPort;
            Application.runInBackground = true;   // the editor may be unfocused: nothing here may depend on focus
            Assert.IsTrue(Application.isPlaying, "The integration fixture must run in Play Mode.");
            foreach (var voice in Object.FindObjectsByType<DarkFantasy.Voice.VoiceRuntime>(FindObjectsSortMode.None)) voice.enabled = false;
            var scene = SceneManager.CreateScene("CastleTest"); SceneManager.SetActiveScene(scene);
            foreach (var flow in Object.FindObjectsByType<PortalSessionFlow>(FindObjectsSortMode.None)) flow.enabled = false;
            foreach (var lobby in Object.FindObjectsByType<LobbyState>(FindObjectsSortMode.None)) lobby.enabled = false;
        }

        private CastleTutorialController SpawnController(NetworkManager host, Action<CastleTutorialController> configure = null)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CastleTestAssets.ControllerPath));
            var controller = go.GetComponent<CastleTutorialController>();
            configure?.Invoke(controller);
            go.GetComponent<NetworkObject>().Spawn();
            return controller;
        }

        private static CastleTutorialController ControllerOf(NetworkManager manager)
        {
            foreach (var c in Object.FindObjectsByType<CastleTutorialController>(FindObjectsSortMode.None)) if (c.NetworkManager == manager) return c;
            return null;
        }

        private static void Wire(CastleTutorialController controller, Transform[] spawns, TutorialObstacle[] obstacles)
        {
            var so = new SerializedObject(controller);
            var array = so.FindProperty("corridorSpawns"); array.arraySize = spawns.Length;
            for (int i = 0; i < spawns.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = spawns[i];
            var list = so.FindProperty("obstacles"); list.arraySize = obstacles.Length;
            for (int i = 0; i < obstacles.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = obstacles[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private Transform Spawn(Vector3 position)
        {
            var go = new GameObject("Spawn"); go.transform.position = position; scratch.Add(go); return go.transform;
        }

        private static void Place(NetworkManager host, ulong client, Vector3 position)
        {
            var net = host.ConnectedClients[client].PlayerObject.GetComponent<NetPlayer>();
            net.Teleport(position, Quaternion.identity);
        }

        private NetworkManager hostManager, clientManager;

        private IEnumerator ConnectPair()
        {
            var host = hostManager = MakeManager("Castle Host"); Assert.IsTrue(host.StartHost());
            var client = clientManager = MakeManager("Castle Client"); Assert.IsTrue(client.StartClient());
            var h = host; var c = client;
            yield return Until(() => c.IsConnectedClient && c.LocalClient.PlayerObject != null, "Client connected");
            yield return Until(() => c.LocalClient.PlayerObject.GetComponent<NetworkEquipment>().Ready && h.LocalClient.PlayerObject.GetComponent<NetworkEquipment>().Ready, "Equipment ready");
        }

        // ------------------------------------------------------------------ purchase authority

        [UnityTest]
        public IEnumerator PurchaseIsServerAuthoritative()
        {
            CastleTestAssets.Ensure(); AssetDatabase.Refresh();
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            InPlay(18101);
            yield return ConnectPair();
            var host = hostManager; var client = clientManager;
            var hostController = SpawnController(host);
            yield return Until(() => ControllerOf(client) != null && ControllerOf(client).IsSpawned, "Controller replicated to the client");
            var clientController = ControllerOf(client);
            ulong clientId = client.LocalClientId;
            var runtime = CastleSessionRuntime.Find(host);

            Assert.IsFalse(clientController.ServerReportStep(clientId, TutorialStep.Jump), "A client cannot pay itself a step");
            Assert.AreEqual(0, runtime.State.Wallet.Balance(clientId));

            var results = new List<PurchaseStatus>();
            clientController.PurchaseResultReceived += (status, item, balance) => results.Add(status);
            clientController.RequestPurchase(1);
            yield return Until(() => results.Count == 1, "Answer to a purchase outside the orb");
            Assert.AreEqual(PurchaseStatus.NotAllowed, results[0], "Not inside the orb: refused");

            foreach (var step in new[] { TutorialStep.Jump, TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton })
                Assert.IsTrue(hostController.ServerReportStep(clientId, step));
            yield return Until(() => clientController.Balance(clientId) == 50, "Server paid 50, the client sees it");

            Place(host, clientId, hostController.OrbPosition);
            clientController.RequestEnterOrb();
            yield return Until(() => hostController.OrbContains(clientId) && clientController.OrbContains(clientId), "Server accepted the orb entry, everybody sees it");
            clientController.RequestPurchase(1);
            yield return Until(() => results.Count == 2, "Answer to the purchase");
            Assert.AreEqual(PurchaseStatus.Ok, results[1]);
            var serverEquipment = host.ConnectedClients[clientId].PlayerObject.GetComponent<NetworkEquipment>();
            Assert.IsTrue(serverEquipment.Snapshot.Owns(1), "The item was granted by the server");
            yield return Until(() => clientController.HasFirstPick(clientId) && clientController.Balance(clientId) == 0, "First pick and balance replicated");
            Assert.AreEqual(1, runtime.State.FirstItem(clientId));

            clientController.RequestPurchase(1);
            yield return Until(() => results.Count == 3, "Answer to a second purchase of the same item");
            Assert.AreEqual(PurchaseStatus.AlreadyOwned, results[2]);
            clientController.RequestPurchase(2);
            yield return Until(() => results.Count == 4, "Answer to an unaffordable purchase");
            Assert.AreEqual(PurchaseStatus.Insufficient, results[3]);
            Assert.AreEqual(0, runtime.State.Wallet.Balance(clientId), "Nothing was taken");
            Assert.IsFalse(serverEquipment.Snapshot.Owns(2));

            clientController.RequestExitOrb();
            yield return Until(() => !hostController.OrbContains(clientId), "Server removed the player from the orb");
            clientController.RequestPurchase(3);
            yield return Until(() => results.Count == 5, "Answer after leaving the orb");
            Assert.AreEqual(PurchaseStatus.NotAllowed, results[4]);
        }

        // ------------------------------------------------------------------ step authority, mistakes, corridors

        [UnityTest]
        public IEnumerator StepsComeOnlyFromServerObstaclesAndAMistakeCostsNothing()
        {
            CastleTestAssets.Ensure(); AssetDatabase.Refresh();
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            InPlay(18102);
            yield return ConnectPair();
            var host = hostManager; var client = clientManager;
            var spawn0 = Spawn(new Vector3(0f, 0f, 10f)); var spawn1 = Spawn(new Vector3(50f, 0f, 0f));
            var pit = CastleTestAssets.Volume("Pit", new Vector3(0f, 0f, 0f), new Vector3(4f, 4f, 4f));
            var landing = CastleTestAssets.Volume("Landing", new Vector3(0f, 0f, 20f), new Vector3(4f, 4f, 4f));
            var crouchLanding = CastleTestAssets.Volume("Crouch landing", new Vector3(0f, 0f, 40f), new Vector3(4f, 4f, 4f));
            var jump = CastleTestAssets.Obstacle<JumpObstacle>("Jump", TutorialStep.Jump, 0, new Vector3(0f, 0f, 10f), ("pit", pit), ("landing", landing));
            var crouch = CastleTestAssets.Obstacle<CrouchObstacle>("Crouch", TutorialStep.Crouch, 0, new Vector3(0f, 0f, 30f), ("landing", crouchLanding));
            scratch.AddRange(new[] { pit.gameObject, landing.gameObject, crouchLanding.gameObject, jump.gameObject, crouch.gameObject });

            var hostController = SpawnController(host, c => Wire(c, new[] { spawn0, spawn1 }, new TutorialObstacle[] { jump, crouch }));
            // Subscribe BEFORE the first yield: the controller places the host and announces the first obstacle on its very next Update.
            ulong hostId = host.LocalClientId, clientId = client.LocalClientId;
            var completed = new List<(ulong, TutorialStep)>(); var mistakes = new List<(ulong, TutorialStep)>(); var entered = new List<(ulong, TutorialStep)>();
            hostController.ServerStepCompleted += (id, step) => completed.Add((id, step));
            hostController.ServerMistake += (id, step) => mistakes.Add((id, step));
            hostController.ServerObstacleEntered += (id, step) => entered.Add((id, step));
            yield return Until(() => ControllerOf(client) != null && ControllerOf(client).IsSpawned, "Controller replicated");
            var clientController = ControllerOf(client);
            var runtime = CastleSessionRuntime.Find(host);

            // The host body is placed in corridor 0 on the start of the jump. Wait for the placement grace of the controller to pass,
            // then put the server copy into the pit: the server calls it a mistake, once, and returns it to the start.
            yield return Until(() => entered.Contains((hostId, TutorialStep.Jump)), "Start of the obstacle reached");
            yield return Pause(1.6f);
            Place(host, hostId, pit.transform.position);
            yield return Until(() => mistakes.Count == 1, "Pit volume caused one mistake");
            Assert.AreEqual((hostId, TutorialStep.Jump), mistakes[0]);
            Assert.AreEqual(0, hostController.CorridorOf(hostId));
            Assert.AreEqual(1, hostController.CorridorOf(clientId), "The second player has their own corridor");
            Assert.AreEqual(0, runtime.State.Wallet.Balance(hostId), "A mistake costs no currency");
            Assert.AreEqual(0, runtime.State.Progress.StepMask(hostId), "A mistake loses no stage");
            Assert.AreEqual(1, hostController.ServerMistakes(hostId, TutorialStep.Jump));
            var hostBody = host.ConnectedClients[hostId].PlayerObject.transform;
            Assert.Less(Vector3.Distance(hostBody.position, jump.Start.position), 1.5f, "Back at the start of the current obstacle");
            yield return Pause(1.5f);
            Assert.AreEqual(1, mistakes.Count, "No repeated mistake after the return");
            Assert.IsFalse(clientController.ReportMistake(hostId, TutorialStep.Jump), "A client cannot trigger a mistake");

            Place(host, hostId, landing.transform.position);
            yield return Until(() => completed.Contains((hostId, TutorialStep.Jump)), "Landing completes the jump step");
            yield return Until(() => clientController.StepDone(hostId, TutorialStep.Jump) && clientController.Balance(hostId) == 10, "Reward replicated to the client");
            Place(host, hostId, pit.transform.position); yield return Pause(.4f);
            Place(host, hostId, landing.transform.position); yield return Pause(.4f);
            Assert.AreEqual(1, completed.FindAll(e => e.Item1 == hostId && e.Item2 == TutorialStep.Jump).Count, "Reward once per quest per player");
            Assert.AreEqual(10, runtime.State.Wallet.Balance(hostId));
            Assert.AreEqual(1, mistakes.Count, "A finished obstacle cannot be failed any more");

            Place(host, hostId, crouchLanding.transform.position);
            yield return Until(() => completed.Contains((hostId, TutorialStep.Crouch)), "Next obstacle in the order");
            Assert.AreEqual(20, runtime.State.Wallet.Balance(hostId));
            Assert.AreEqual(0, runtime.State.Wallet.Balance(clientId), "The other player's corridor stays untouched");
        }

        [UnityTest]
        public IEnumerator DisconnectInsideTheOrbCleansUp()
        {
            CastleTestAssets.Ensure(); AssetDatabase.Refresh();
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            InPlay(18103);
            yield return ConnectPair();
            var host = hostManager; var client = clientManager;
            var spawn0 = Spawn(Vector3.zero); var spawn1 = Spawn(new Vector3(50f, 0f, 0f));
            var hostController = SpawnController(host, c => Wire(c, new[] { spawn0, spawn1 }, new TutorialObstacle[0]));
            yield return Until(() => ControllerOf(client) != null && ControllerOf(client).IsSpawned, "Controller replicated");
            var clientController = ControllerOf(client);
            ulong clientId = client.LocalClientId;
            var state = CastleSessionRuntime.Find(host).State;
            yield return Until(() => hostController.CorridorOf(clientId) == 1, "Corridor assigned");
            yield return Pause(1.6f);   // past the placement grace, so the controller does not move the body back
            hostController.ServerReportStep(clientId, TutorialStep.Jump);
            Place(host, clientId, hostController.OrbPosition);
            clientController.RequestEnterOrb();
            yield return Until(() => hostController.OrbContains(clientId), "Inside the orb");
            client.Shutdown();
            yield return Until(() => !hostController.OrbContains(clientId), "The server removed the disconnected player from the orb");
            yield return Until(() => !host.ConnectedClients.ContainsKey(clientId), "Disconnect processed");
            yield return Until(() => hostController.CorridorOf(clientId) == -1, "The corridor is free again");
            Assert.AreEqual(0, state.Wallet.Balance(clientId), "Wallet of a leaver is dropped");
            Assert.AreEqual(0, state.FirstItem(clientId));
            Assert.AreEqual(0, state.Progress.StepMask(clientId));
        }

        // ------------------------------------------------------------------ late join

        [UnityTest]
        public IEnumerator LateJoinerSeesTheStateAndGetsItsOwnCorridor()
        {
            CastleTestAssets.Ensure(); AssetDatabase.Refresh();
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            InPlay(18104);
            var host = MakeManager("Castle Host"); Assert.IsTrue(host.StartHost());
            var spawn0 = Spawn(Vector3.zero); var spawn1 = Spawn(new Vector3(50f, 0f, 0f));
            var hostController = SpawnController(host, c => Wire(c, new[] { spawn0, spawn1 }, new TutorialObstacle[0]));
            ulong hostId = host.LocalClientId;
            yield return Until(() => hostController.CorridorOf(hostId) == 0, "Host has corridor 0");
            Assert.IsTrue(hostController.ServerReportStep(hostId, TutorialStep.Jump));
            Assert.IsTrue(hostController.ServerReportStep(hostId, TutorialStep.Secret));
            var late = MakeManager("Late Client"); Assert.IsTrue(late.StartClient());
            yield return Until(() => late.IsConnectedClient && ControllerOf(late) != null && ControllerOf(late).IsSpawned, "Late client sees the controller");
            var view = ControllerOf(late);
            yield return Until(() => view.Balance(hostId) == 90 && view.StepDone(hostId, TutorialStep.Jump) && view.StepDone(hostId, TutorialStep.Secret), "Late client receives the host's steps and balance");
            ulong lateId = late.LocalClientId;
            yield return Until(() => view.CorridorOf(lateId) == 1, "The newcomer runs their own corridor");
            Assert.AreEqual(0, view.CorridorOf(hostId), "The first player keeps theirs");
            Assert.IsFalse(view.EveryoneHasFirstPick, "The exit waits for the newcomer");
            Assert.IsFalse(view.StepDone(lateId, TutorialStep.Jump), "The newcomer starts with nothing done");
            Assert.IsTrue(view.PassOpen(0, TutorialStep.Jump), "The gate of a finished obstacle is open for its owner");
            Assert.IsFalse(view.PassOpen(1, TutorialStep.Jump), "The newcomer's gate is still closed");
        }

        // ------------------------------------------------------------------ checkpoints, wipe and success on every peer

        [UnityTest]
        public IEnumerator WipeRestoresTheEconomyToTheLastCheckpointOnAllPeers()
        {
            CastleTestAssets.Ensure(); AssetDatabase.Refresh();
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            InPlay(18105);
            yield return ConnectPair();
            var host = hostManager; var client = clientManager;
            var hostController = SpawnController(host);
            yield return Until(() => ControllerOf(client) != null && ControllerOf(client).IsSpawned, "Controller replicated");
            var clientController = ControllerOf(client);
            var runtime = CastleSessionRuntime.Find(host);
            var state = runtime.State;
            ulong hostId = host.LocalClientId, clientId = client.LocalClientId;
            var hostEquipment = host.ConnectedClients[hostId].PlayerObject.GetComponent<NetworkEquipment>();
            var clientEquipment = host.ConnectedClients[clientId].PlayerObject.GetComponent<NetworkEquipment>();
            var clientView = client.LocalClient.PlayerObject.GetComponent<NetworkEquipment>();
            foreach (ulong id in new[] { hostId, clientId })
            {
                foreach (var step in new[] { TutorialStep.Jump, TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton }) hostController.ServerReportStep(id, step);
                var equipment = id == hostId ? hostEquipment : clientEquipment;
                Assert.IsTrue(state.Shop.Purchase(id, (ushort)(id == hostId ? 1 : 2), equipment.Snapshot, equipment.ServerGrant).Ok);
            }
            Assert.IsTrue(CastleHooks.DepartureAllowed(host), "Everybody has an item");
            runtime.ReturnHandler = () => true;   // no scene flow in this test: "returning" is instant
            CastleHooks.Departed(host);
            Assert.IsTrue(state.InSortie);

            hostController.ServerReportStep(hostId, TutorialStep.Stealth);          // +20 inside the sortie
            Assert.IsTrue(clientEquipment.ServerGrant(3));
            Assert.IsTrue(CastleHooks.CheckpointSaved("test-1"), "A level checkpoint is captured");
            Assert.IsFalse(CastleHooks.CheckpointSaved("test-1"), "Duplicate id is a no-op");
            int balanceAtCheckpoint = state.Wallet.Balance(hostId);
            Assert.IsTrue(hostEquipment.ServerGrant(4));
            Assert.IsTrue(clientEquipment.ServerGrant(5));
            state.Wallet.Earn(hostId, 500, "found after the checkpoint");

            Assert.IsTrue(CastleHooks.CheckpointRestored(), "The level restored itself; the economy follows");
            Assert.IsFalse(CastleHooks.CheckpointRestored(), "The same signal again does nothing");
            Assert.AreEqual(balanceAtCheckpoint, state.Wallet.Balance(hostId));
            Assert.IsFalse(hostEquipment.Snapshot.Owns(4), "Found after the checkpoint: gone");
            Assert.IsTrue(clientEquipment.Snapshot.Owns(3) && !clientEquipment.Snapshot.Owns(5), "The checkpoint's items stay, later ones go");
            yield return Until(() => !clientView.Snapshot.Owns(5) && clientView.Snapshot.Owns(3) && clientView.Snapshot.Owns(2), "The client's own peer sees the restored equipment");
            yield return Until(() => clientController.Balance(hostId) == balanceAtCheckpoint, "Replicated balance of the other player is restored");
            Assert.AreEqual(1, state.Stats.Falls);
            Assert.AreEqual(1, state.Stats.CheckpointsSaved, "Statistics are not rolled back");

            Assert.IsFalse(CastleHooks.ReportTeamDown(), "A wipe signal right after the same restore is a duplicate");
            yield return Pause((float)CastleSessionState.DuplicateWindowSeconds + .3f);
            Assert.IsTrue(CastleHooks.ReportTeamDown(), "A later wipe is a new event; the level has checkpoints, so the last one is restored");
            Assert.AreEqual(2, state.Stats.Falls);
            yield return Until(() => !state.InSortie, "The team returned to the castle");

            CastleHooks.Departed(host);
            state.Wallet.Earn(hostId, 70, "loot");
            Assert.IsTrue(CastleHooks.ReportSortieSucceeded(), "Success commits the loot");
            Assert.IsFalse(CastleHooks.ReportTeamDown(), "A failure after the success is ignored");
            yield return Until(() => !state.InSortie, "Success returns the team to the castle");
            Assert.IsTrue(state.Committed);
        }

        [UnityTest]
        public IEnumerator VoluntaryReturnNeedsEveryPlayerAndRestoresTheDeparture()
        {
            CastleTestAssets.Ensure(); AssetDatabase.Refresh();
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            InPlay(18106);
            yield return ConnectPair();
            var host = hostManager; var client = clientManager;
            var hostController = SpawnController(host);
            yield return Until(() => ControllerOf(client) != null && ControllerOf(client).IsSpawned, "Controller replicated");
            var runtime = CastleSessionRuntime.Find(host); var clientRuntime = CastleSessionRuntime.Find(client);
            var state = runtime.State;
            ulong hostId = host.LocalClientId, clientId = client.LocalClientId;
            foreach (ulong id in new[] { hostId, clientId })
            {
                var equipment = host.ConnectedClients[id].PlayerObject.GetComponent<NetworkEquipment>();
                foreach (var step in new[] { TutorialStep.Jump, TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton }) hostController.ServerReportStep(id, step);
                Assert.IsTrue(state.Shop.Purchase(id, (ushort)(id == hostId ? 1 : 2), equipment.Snapshot, equipment.ServerGrant).Ok);
            }
            runtime.ReturnHandler = () => true;
            CastleHooks.Departed(host);
            yield return Until(() => clientRuntime.ViewInSortie, "The client's HUD mirror knows the sortie started");
            state.Wallet.Earn(hostId, 40, "found");
            runtime.RequestVote(true);
            yield return Until(() => clientRuntime.ViewVote == VoteStatus.Pending && clientRuntime.ViewYes == 1 && clientRuntime.ViewTotal == 2, "Everybody sees who has voted");
            Assert.IsTrue(clientRuntime.ViewVoters.Exists(v => v.Key == hostId && v.Value == true), "Votes of others are visible by name");
            Assert.IsTrue(state.InSortie, "A missing vote keeps the sortie going");
            clientRuntime.RequestVote(true);
            yield return Until(() => !state.InSortie, "Unanimous: the team returns");
            Assert.AreEqual(1, state.Stats.Returns);
            Assert.AreEqual(0, state.Stats.Falls, "A voluntary return is not a fall");
        }

        [UnityTest]
        public IEnumerator PlainStartHostPlacesTheHostAndALateJoinerInTheirCorridors()
        {
            CastleTestAssets.Ensure(); AssetDatabase.Refresh();
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            InPlay(18107);
            // The lab case: no lobby flow drives this scene. The session flow object exists anyway (it bootstraps in every scene) and must not hold placement back.
            Assert.IsNotNull(PortalSessionFlow.Instance, "the flow object exists, as in the lab");
            var host = MakeManager("Castle Host"); Assert.IsTrue(host.StartHost());
            var spawns = new[] { Spawn(new Vector3(30f, 0f, 0f)), Spawn(new Vector3(60f, 0f, 0f)), Spawn(new Vector3(90f, 0f, 0f)), Spawn(new Vector3(120f, 0f, 0f)) };
            var farJump = CastleTestAssets.Obstacle<JumpObstacle>("Far jump", TutorialStep.Jump, 0, new Vector3(500f, 0f, 500f));
            scratch.Add(farJump.gameObject);
            var controller = SpawnController(host, c => Wire(c, spawns, new TutorialObstacle[] { farJump }));
            ulong hostId = host.LocalClientId;
            var enteredEvents = new List<(ulong, TutorialStep)>();
            controller.ServerObstacleEntered += (id, step) => enteredEvents.Add((id, step));
            Transform Body(NetworkManager m, ulong id) => m.ConnectedClients[id].PlayerObject.transform;
            yield return Until(() => controller.CorridorOf(hostId) >= 0 && controller.CorridorOf(hostId) <= 3, "The host is given a corridor");
            int hostCorridor = controller.CorridorOf(hostId);
            yield return Until(() => enteredEvents.Contains((hostId, TutorialStep.Jump)), "The first obstacle is announced at placement, far from its start anchor");
            yield return Pause(.5f);
            Assert.AreEqual(1, enteredEvents.FindAll(e => e.Item1 == hostId && e.Item2 == TutorialStep.Jump).Count, "Announced exactly once");
            yield return Until(() => Vector3.Distance(Body(host, hostId).position, spawns[hostCorridor].position) < 1f, "The host body is at its corridor spawn", 10f);
            var late = MakeManager("Late Client"); Assert.IsTrue(late.StartClient());
            yield return Until(() => late.IsConnectedClient && late.LocalClient != null && late.LocalClient.PlayerObject != null, "Late client connected");
            ulong lateId = late.LocalClientId;
            yield return Until(() => controller.CorridorOf(lateId) >= 0, "The late joiner is given a corridor");
            Assert.AreNotEqual(hostCorridor, controller.CorridorOf(lateId), "Each player has their own corridor");
            yield return Until(() => Vector3.Distance(Body(host, lateId).position, spawns[controller.CorridorOf(lateId)].position) < 1f, "The late joiner is at its spawn", 10f);
            Body(host, hostId).position = new Vector3(0f, -200f, 0f);
            yield return Until(() => Vector3.Distance(Body(host, hostId).position, spawns[hostCorridor].position) < 1f, "A body that fell out of the world is put back");
        }

        [UnityTest]
        public IEnumerator LeavingTheOrbRestoresOnceAndNeverMovesTheBodyAfterwards()
        {
            CastleTestAssets.Ensure(); AssetDatabase.Refresh();
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            InPlay(18108);
            var host = MakeManager("Castle Host"); Assert.IsTrue(host.StartHost());
            var spawn = Spawn(new Vector3(30f, 0f, 0f));
            var controller = SpawnController(host, c => Wire(c, new[] { spawn }, new TutorialObstacle[0]));
            ulong hostId = host.LocalClientId;
            var body = host.ConnectedClients[hostId].PlayerObject.transform;
            yield return Until(() => controller.CorridorOf(hostId) == 0, "Placed");
            yield return Pause(1.6f);
            foreach (var step in new[] { TutorialStep.Jump, TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton }) controller.ServerReportStep(hostId, step);
            var results = new List<PurchaseStatus>();
            controller.PurchaseResultReceived += (s, i, b) => results.Add(s);
            Place(host, hostId, controller.OrbPosition + new Vector3(.2f, 0f, 0f));
            controller.RequestEnterOrb();
            yield return Until(() => controller.OrbContains(hostId), "Inside");
            controller.RequestPurchase(1);
            yield return Until(() => results.Count == 1 && results[0] == PurchaseStatus.Ok, "Bought");
            controller.RequestExitOrb();       // in the same frame the result is read
            yield return Until(() => !controller.OrbContains(hostId), "Out of the orb");
            for (int attempt = 0; attempt < 3; attempt++)
            {
                var target = new Vector3(60f + attempt * 5f, 0f, 20f);
                Place(host, hostId, target);
                yield return Pause(.7f);
                Assert.Less(Vector3.Distance(body.position, target), .5f, "Nothing of the castle puts the body back after leaving the orb (attempt " + attempt + ")");
            }
            Assert.IsFalse(controller.OrbContains(hostId));
            Assert.AreEqual(0, controller.OrbCount);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            foreach (var manager in managers) if (manager != null) manager.Shutdown();
            yield return null; yield return null;
            for (int i = managers.Count - 1; i >= 0; i--) if (managers[i] != null) Object.Destroy(managers[i].gameObject);
            managers.Clear();
            foreach (var go in scratch) if (go != null) Object.Destroy(go);
            scratch.Clear();
            yield return null;
            if (Application.isPlaying) yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }
}
