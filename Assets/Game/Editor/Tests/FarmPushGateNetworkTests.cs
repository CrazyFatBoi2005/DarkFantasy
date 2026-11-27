using System;
using System.Collections;
using DarkFantasy.EditorTools;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Net;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class FarmPushGateNetworkTests
    {
        private SceneSetup[] previous;
        private NetworkManager host, client;

        [UnityTest]
        public IEnumerator RemotePlayerPushesBothLeavesAndTheHostAndClientSeeTheSameState()
        {
            previous = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            foreach (var flow in Object.FindObjectsByType<PortalSessionFlow>()) flow.enabled = false;
            foreach (var lobby in Object.FindObjectsByType<LobbyState>()) lobby.enabled = false;
            foreach (var voice in Object.FindObjectsByType<DarkFantasy.Voice.VoiceRuntime>()) voice.enabled = false;
            SceneManager.SetActiveScene(SceneManager.CreateScene("Isolated farm gate network test"));

            var gatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/FarmSheepIntake/FarmTimberGate.prefab");
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NecromancerHintsTestAssets.PlayerPath);
            NetworkManager Make(string name)
            {
                var go = new GameObject(name);
                var manager = go.AddComponent<NetworkManager>();
                var transport = go.AddComponent<UnityTransport>();
                transport.SetConnectionData("127.0.0.1", 18137, "127.0.0.1");
                manager.NetworkConfig = new NetworkConfig
                {
                    NetworkTransport = transport,
                    EnableSceneManagement = false,
                    ConnectionApproval = false,
                    PlayerPrefab = playerPrefab
                };
                manager.AddNetworkPrefab(playerPrefab);
                manager.AddNetworkPrefab(gatePrefab);
                return manager;
            }

            host = Make("Gate test host");
            Assert.That(host.StartHost(), Is.True);
            var gate = Object.Instantiate(gatePrefab, new Vector3(8, 0, 8), Quaternion.identity).GetComponent<FarmPushGate>();
            gate.NetworkObject.Spawn();
            ulong gateId = gate.NetworkObjectId;
            client = Make("Gate test client");
            Assert.That(client.StartClient(), Is.True);
            yield return Until(() => client.IsConnectedClient && client.LocalClient.PlayerObject &&
                client.SpawnManager.SpawnedObjects.ContainsKey(gateId), "Remote peer received its own gate.");
            var observer = client.SpawnManager.SpawnedObjects[gateId].GetComponent<FarmPushGate>();
            Assert.That(observer, Is.Not.SameAs(gate));
            var owner = client.LocalClient.PlayerObject.transform;
            var serverPlayer = host.ConnectedClients[client.LocalClientId].PlayerObject.transform;
            Assert.That(observer.Open, Is.False);

            var start = gate.transform.TransformPoint(1.59f, 0, 1.4f);
            owner.position = start;
            yield return Until(() => Vector3.Distance(serverPlayer.position, start) < .06f, "Owner's starting point replicates.");
            for (int i = 0; i < 15 && !gate.Open; i++)
            {
                var next = owner.position - new Vector3(0, 0, .075f);
                owner.position = next;
                yield return Until(() => Vector3.Distance(serverPlayer.position, next) < .025f, "The next approach step reaches the host.");
                yield return null;
            }
            yield return Until(() => gate.Open && observer.Open && Yaw(gate, "Left leaf") > 75 &&
                Yaw(observer, "Left leaf") > 75 && Yaw(observer, "Right leaf") < -75,
                "Both peers see both leaves open in the direction of the remote player's push.",
                () => $"Host player: {serverPlayer.position}, host: {gate.Open}/{Yaw(gate, "Left leaf")}, client: {observer.Open}/{Yaw(observer, "Left leaf")}");

            var flank = gate.transform.TransformPoint(-.92f, 0, -1.25f);
            owner.position = flank;
            yield return Until(() => Vector3.Distance(serverPlayer.position, flank) < .06f, "Remote player can walk behind a leaf.");
            for (int i = 0; i < 14 && gate.Open; i++)
            {
                var next = owner.position + new Vector3(.055f, 0, 0);
                owner.position = next;
                yield return Until(() => Vector3.Distance(serverPlayer.position, next) < .025f, "The closing push reaches the host.");
                yield return null;
            }
            yield return Until(() => !gate.Open && !observer.Open && gate.IsClosed && observer.IsClosed,
                "The remote sideways push closes both replicas, without a key or custom request.");

        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (Application.isPlaying)
            {
                if (client) client.Shutdown();
                if (host) host.Shutdown();
                yield return null;
                yield return null;
                if (client) Object.Destroy(client.gameObject);
                if (host) Object.Destroy(host.gameObject);
                yield return null;
                yield return new ExitPlayMode();
            }
            if (previous != null && Array.Exists(previous, scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(previous);
        }

        private static float Yaw(FarmPushGate gate, string leaf)
            => Mathf.DeltaAngle(0, gate.transform.Find(leaf).localEulerAngles.y);

        private static IEnumerator Until(Func<bool> check, string reason, Func<string> diagnostic = null)
        {
            double end = Time.realtimeSinceStartupAsDouble + 8;
            while (!check() && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.That(check(), Is.True, () => reason + (diagnostic == null ? "" : " " + diagnostic()));
        }
    }
}
