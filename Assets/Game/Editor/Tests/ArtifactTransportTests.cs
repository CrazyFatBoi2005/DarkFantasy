using System;
using System.Collections;
using System.Collections.Generic;
using DarkFantasy.Items;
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
    public sealed class ArtifactTransportTests
    {
        private const string Directory = "Assets/Game/Scenes/Tests/ArtifactTransportGenerated";
        private readonly List<NetworkManager> managers = new List<NetworkManager>();
        private GameObject prefab, playerPrefab;
        private string root;
        private NetworkManager Manager(string label)
        {
            var gameObject = new GameObject(label); var manager = gameObject.AddComponent<NetworkManager>(); managers.Add(manager);
            manager.NetworkConfig = new NetworkConfig { EnableSceneManagement = false, ConnectionApproval = false };
            var transport = gameObject.AddComponent<UnityTransport>(); transport.SetConnectionData("127.0.0.1", 18764, "127.0.0.1");
            manager.NetworkConfig.NetworkTransport = transport; manager.NetworkConfig.PlayerPrefab = playerPrefab; manager.AddNetworkPrefab(prefab); manager.AddNetworkPrefab(playerPrefab); return manager;
        }
        private static IEnumerator Until(Func<bool> predicate, string message)
        {
            double end = Time.realtimeSinceStartupAsDouble + 10;
            while (!predicate() && Time.realtimeSinceStartupAsDouble < end) yield return null;
            Assert.IsTrue(predicate(), message);
        }
        [UnityTest] public IEnumerator HostClientAndLateJoinReceiveIndependentResourceSnapshot()
        {
            root = Directory + "-" + Guid.NewGuid().ToString("N");
            System.IO.Directory.CreateDirectory(root); AssetDatabase.Refresh();
            var definition = ScriptableObject.CreateInstance<ArtifactDefinition>();
            definition.Configure("transport-test", new ArtifactUseProfile(false, 3, 1, 5, true), new ArtifactUseProfile(false, 7, 2, 0, true), true, true);
            var effect = ScriptableObject.CreateInstance<ArtifactTransportProbeEffect>(); AssetDatabase.CreateAsset(effect, root + "/Effect.asset");
            var serializedDefinition = new SerializedObject(definition);
            foreach (string field in new[] { "primary.effects", "self.effects" }) { var effects = serializedDefinition.FindProperty(field); effects.arraySize = 1; effects.GetArrayElementAtIndex(0).objectReferenceValue = effect; }
            serializedDefinition.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(definition, root + "/Definition.asset");
            var player = new GameObject("Artifact Player Fixture"); player.AddComponent<NetworkObject>(); player.AddComponent<Unity.Netcode.Components.NetworkTransform>(); player.AddComponent<ArtifactTarget>();
            var socket = new GameObject("Grip"); socket.transform.SetParent(player.transform); socket.transform.localPosition = new Vector3(0,1.2f,.3f);
            var hands = player.AddComponent<ItemHands>(); var handsData = new SerializedObject(hands); handsData.FindProperty("rightSocket").objectReferenceValue = socket.transform; handsData.ApplyModifiedPropertiesWithoutUndo();
            playerPrefab = PrefabUtility.SaveAsPrefabAsset(player, root + "/Player.prefab"); Object.DestroyImmediate(player);
            ArtifactTransportProbeEffect.Allowed = true; ArtifactTransportProbeEffect.ServerApplications = 0;
            var temporary = new GameObject("Artifact Transport Fixture"); temporary.AddComponent<NetworkObject>(); temporary.AddComponent<Rigidbody>().useGravity = false; temporary.AddComponent<BoxCollider>();
            temporary.AddComponent<HeldItem>(); temporary.AddComponent<NetworkArtifactCarry>(); var artifact = temporary.AddComponent<NetworkArtifact>(); artifact.Configure(definition);
            prefab = PrefabUtility.SaveAsPrefabAsset(temporary, root + "/Artifact.prefab"); Object.DestroyImmediate(temporary); AssetDatabase.SaveAssets();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            foreach (var voice in Object.FindObjectsByType<DarkFantasy.Voice.VoiceRuntime>(FindObjectsSortMode.None)) voice.enabled = false;
            SceneManager.SetActiveScene(SceneManager.CreateScene("ArtifactTransportTest"));
            // Runtime bootstraps belong to the real session and must not claim the test's first manager.
            foreach (var flow in Object.FindObjectsByType<DarkFantasy.Net.PortalSessionFlow>(FindObjectsInactive.Include)) flow.enabled = false;
            foreach (var lobby in Object.FindObjectsByType<DarkFantasy.Net.LobbyState>(FindObjectsInactive.Include)) lobby.enabled = false;
            var host = Manager("Artifact Host"); Assert.IsTrue(host.StartHost());
            var instance = Object.Instantiate(prefab, new Vector3(0,1.2f,1), Quaternion.identity); var networkObject = instance.GetComponent<NetworkObject>(); networkObject.Spawn();
            var server = instance.GetComponent<NetworkArtifact>();
            Assert.AreEqual(3, server.State.Charges(ArtifactUseMode.Primary)); Assert.AreEqual(7, server.State.Charges(ArtifactUseMode.Self));
            var client = Manager("Artifact Client"); Assert.IsTrue(client.StartClient());
            yield return Until(() => client.IsConnectedClient && client.LocalClient.PlayerObject != null && client.SpawnManager.SpawnedObjects.ContainsKey(networkObject.NetworkObjectId), "Client receives artifact");
            var remote = client.SpawnManager.SpawnedObjects[networkObject.NetworkObjectId].GetComponent<NetworkArtifact>();
            yield return Until(() => remote.State != null && remote.Snapshot.PrimaryCharges == 3 && remote.Snapshot.SelfCharges == 7, "Independent charge pools replicated");
            Assert.AreEqual(0, remote.ServerRecharge(ArtifactUseMode.Primary, 1), "Client cannot call server recharge");
            // Multiple managers share one physics world in this harness; observer copies must not occlude authoritative rays.
            foreach (var collider in remote.GetComponentsInChildren<Collider>()) collider.enabled = false;
            var ownerHands = client.LocalClient.PlayerObject.GetComponent<ItemHands>();
            var ownerCarry = remote.GetComponent<NetworkArtifactCarry>();
            Assert.IsTrue(ownerCarry.RequestTake(ownerHands));
            yield return Until(() => server.GetComponent<NetworkArtifactCarry>().Snapshot.Carrier == client.LocalClient.PlayerObject.NetworkObjectId && ownerHands.Held != null, "Server reserves item and owner hand adopts it");
            var useAim = new Ray(ownerHands.transform.position + Vector3.up * 1.2f, Vector3.forward);
            remote.BeginUse(ArtifactUseMode.Self, useAim);
            yield return Until(() => server.State.Charges(ArtifactUseMode.Self) == 5, "Remote owner applies once");
            Assert.AreEqual(1, ArtifactTransportProbeEffect.ServerApplications); Assert.AreEqual(3, server.State.Charges(ArtifactUseMode.Primary));
            yield return new WaitForSeconds(.1f);
            ArtifactTransportProbeEffect.Allowed = false; remote.BeginUse(ArtifactUseMode.Self, useAim);
            yield return new WaitForSeconds(.2f); Assert.AreEqual(5, server.State.Charges(ArtifactUseMode.Self), "Rejected target has no cost");
            Assert.AreEqual(1, ArtifactTransportProbeEffect.ServerApplications);
            ArtifactTransportProbeEffect.Allowed = true;
            var late = Manager("Artifact Late Client"); Assert.IsTrue(late.StartClient());
            yield return Until(() => late.IsConnectedClient && late.SpawnManager.SpawnedObjects.ContainsKey(networkObject.NetworkObjectId), "Late client receives artifact");
            var lateArtifact = late.SpawnManager.SpawnedObjects[networkObject.NetworkObjectId].GetComponent<NetworkArtifact>();
            int oldEffects = 0; lateArtifact.UseConfirmed += _ => oldEffects++;
            yield return Until(() => lateArtifact.Snapshot.SelfCharges == 5, "Late independent snapshot");
            yield return new WaitForSeconds(.2f); Assert.AreEqual(0, oldEffects, "Snapshot does not replay historical effects");
            Assert.AreEqual(client.LocalClient.PlayerObject.NetworkObjectId, lateArtifact.GetComponent<NetworkArtifactCarry>().Snapshot.Carrier);
            var spoof = typeof(NetworkArtifact).GetMethod("BeginRpc", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            spoof.Invoke(lateArtifact, new object[] { 100UL, lateArtifact.Snapshot.DefinitionHash, (byte)ArtifactUseMode.Self, lateArtifact.GetComponent<NetworkArtifactCarry>().Snapshot.Revision, default(DarkFantasy.Skeleton.SkeletonRouteStamp), useAim.origin, useAim.direction, default(RpcParams) });
            yield return new WaitForSeconds(.2f); Assert.AreEqual(5, server.State.Charges(ArtifactUseMode.Self), "Non-holder sender cannot use item");
            spoof.Invoke(remote, new object[] { 1UL, remote.Snapshot.DefinitionHash, (byte)ArtifactUseMode.Self, ownerCarry.Snapshot.Revision, default(DarkFantasy.Skeleton.SkeletonRouteStamp), useAim.origin, useAim.direction, default(RpcParams) });
            yield return new WaitForSeconds(.15f); Assert.AreEqual(5, server.State.Charges(ArtifactUseMode.Self), "Old request sequence cannot replay after later rejected request");
            Assert.AreEqual(1, ArtifactTransportProbeEffect.ServerApplications);
            var serverPlayer = host.ConnectedClients[client.LocalClientId].PlayerObject;
            serverPlayer.transform.position += Vector3.right;
            yield return new WaitForSeconds(.25f);
            Assert.Less(Vector3.Distance(remote.transform.position, ownerHands.RightSocket.position), .2f, "Item follows replicated holder grip");
            Assert.IsTrue(ownerCarry.RequestRelease(ownerHands, Vector3.zero));
            yield return Until(() => server.GetComponent<NetworkArtifactCarry>().Snapshot.Carrier == ArtifactCarryRegistry.Nobody && ownerHands.Held == null, "Authoritative release clears hand and holder");
            Assert.AreEqual(5, server.State.Charges(ArtifactUseMode.Self), "Release preserves resource pool");
            foreach (var manager in managers) manager.Shutdown();
            yield return null;
            foreach (var manager in managers) if (manager) Object.Destroy(manager.gameObject);
            managers.Clear();
            yield return new ExitPlayMode();
            AssetDatabase.DeleteAsset(root); root = null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            foreach (var manager in managers) if (manager) { manager.Shutdown(); Object.Destroy(manager.gameObject); }
            managers.Clear();
            if (Application.isPlaying) yield return new ExitPlayMode();
            if (!string.IsNullOrEmpty(root)) AssetDatabase.DeleteAsset(root);
        }
    }
}
