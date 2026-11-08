using UnityEditor.TestTools;
using System;
using System.Collections;
using System.Collections.Generic;
using DarkFantasy.Equipment;
using DarkFantasy.EditorTools;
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
    public class NetworkEquipmentTests
    {
        private readonly List<NetworkManager> managers = new List<NetworkManager>();
        private const ushort Port = 17991;
        private NetworkManager MakeManager(string name)
        {
            var go = new GameObject(name); var manager = go.AddComponent<NetworkManager>(); managers.Add(manager);
            manager.NetworkConfig = new NetworkConfig();
            var transport = go.AddComponent<UnityTransport>(); transport.SetConnectionData("127.0.0.1",Port,"127.0.0.1");
            manager.NetworkConfig.NetworkTransport=transport; manager.NetworkConfig.EnableSceneManagement=false;
            manager.NetworkConfig.PlayerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(NetworkEquipmentSetup.TestPlayerPath);
            manager.NetworkConfig.ConnectionApproval=false;
            foreach(string path in new[]{NetworkEquipmentSetup.TestPlayerPath,NetworkEquipmentSetup.TargetPath,NetworkEquipmentSetup.PickupPath})
                manager.AddNetworkPrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            return manager;
        }
        private static IEnumerator Until(Func<bool> predicate,string description,float timeout=10)
        {
            float end=Time.realtimeSinceStartup+timeout;
            while(!predicate() && Time.realtimeSinceStartup<end) yield return null;
            Assert.IsTrue(predicate(),description);
        }
        [UnityTest]
        public IEnumerator HostClientLateJoinAuthorityChecksAndRespawn()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            yield return new EnterPlayMode();
            Assert.IsTrue(Application.isPlaying, "The integration fixture must run in Play Mode.");
            // Equipment transport tests must not start the unrelated online voice service.
            foreach(var voice in Object.FindObjectsByType<DarkFantasy.Voice.VoiceRuntime>(FindObjectsSortMode.None)) voice.enabled=false;
            var testScene=SceneManager.CreateScene("NetworkEquipmentLab"); SceneManager.SetActiveScene(testScene);
            foreach(var flow in Object.FindObjectsByType<DarkFantasy.Net.PortalSessionFlow>(FindObjectsSortMode.None)) flow.enabled=false;
            foreach(var lobby in Object.FindObjectsByType<DarkFantasy.Net.LobbyState>(FindObjectsSortMode.None)) lobby.enabled=false;
            var host=MakeManager("Equipment Test Host"); Assert.IsTrue(host.StartHost());
            var client=MakeManager("Equipment Test Client"); Assert.IsTrue(client.StartClient());
            yield return Until(()=>client.IsConnectedClient && client.LocalClient.PlayerObject!=null,"Client connected");
            var local=client.LocalClient.PlayerObject.GetComponent<NetworkEquipment>();
            yield return Until(()=>local.Ready,"Initial snapshot applied");
            var server=host.ConnectedClients[client.LocalClientId].PlayerObject.GetComponent<NetworkEquipment>();
            yield return new WaitForSeconds(.2f);
            Assert.IsTrue(local.RequestClass(2));
            yield return Until(()=>server.Snapshot.ClassId==2,"Owner class RPC accepted");
            Assert.IsTrue(server.ServerGrant(1)); Assert.IsTrue(server.ServerGrant(3));
            yield return Until(()=>local.Snapshot.Owns(1) && local.Snapshot.Owns(3),"Grant replicated");
            Assert.IsTrue(local.RequestEquip(1));
            yield return Until(()=>server.Snapshot.Head==1 && local.Snapshot.Head==1,"Equip replicated");
            Assert.AreEqual(4,server.GetComponent<PlayerCharacteristics>().Get(Characteristic.Intelligence));
            Assert.IsFalse(local.GetComponent<PlayerEquipment>().Equip(local.Catalog.Item(2)), "Network-bound state rejects offline mutation");
            var invalidRestore=server.Snapshot; invalidRestore.Owned=0;
            Assert.IsFalse(server.ServerRestore(invalidRestore), "Invalid restore cannot remove ownership underneath equipped items");
            Assert.AreEqual(0,host.LocalClient.PlayerObject.GetComponent<NetworkEquipment>().Snapshot.Head);
            yield return new WaitForSeconds(.1f); local.RequestEquip(2);
            yield return new WaitForSeconds(.2f);
            Assert.AreEqual(1,server.Snapshot.Head,"Unowned replacement rejected");
            Assert.IsFalse(server.ServerEquip(host.LocalClientId,3),"Wrong sender rejected");
            var hostOnClient=client.SpawnManager.SpawnedObjects[host.LocalClient.PlayerObject.NetworkObjectId].GetComponent<NetworkEquipment>();
            Assert.IsFalse(hostOnClient.RequestEquip(1),"Client cannot request another player's loadout");
            var late=MakeManager("Late Equipment Client"); Assert.IsTrue(late.StartClient());
            ulong tracked=server.NetworkObjectId;
            yield return Until(()=>late.IsConnectedClient && late.SpawnManager.SpawnedObjects.ContainsKey(tracked),"Late join sees existing player");
            var lateView=late.SpawnManager.SpawnedObjects[tracked].GetComponent<NetworkEquipment>();
            yield return Until(()=>lateView.Snapshot.Head==1 && lateView.Snapshot.ClassId==2,"Late snapshot contains equipment and class");
            Assert.AreEqual(4,lateView.GetComponent<PlayerCharacteristics>().Get(Characteristic.Intelligence));
            int privateResults=0,observerResults=0,publicRolls=0;
            local.CheckCompleted += _=>privateResults++; lateView.CheckCompleted += _=>observerResults++; lateView.PublicRoll += _=>publicRolls++;
            var target=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(NetworkEquipmentSetup.TargetPath));
            target.transform.position=Vector3.zero; target.GetComponent<NetworkObject>().Spawn();
            ulong targetId=target.GetComponent<NetworkObject>().NetworkObjectId;
            yield return Until(()=>client.SpawnManager.SpawnedObjects.ContainsKey(targetId),"Target replicated");
            Assert.IsTrue(local.RequestCheck(client.SpawnManager.SpawnedObjects[targetId].GetComponent<NetworkCheckTarget>()));
            yield return Until(()=>privateResults==1 && publicRolls==1,"Owner gets result, observer gets public die");
            Assert.AreEqual(0,observerResults,"Private totals not sent to observer");
            target.transform.position=Vector3.one*50;
            yield return new WaitForSeconds(.6f);
            local.RequestCheck(client.SpawnManager.SpawnedObjects[targetId].GetComponent<NetworkCheckTarget>());
            yield return new WaitForSeconds(.2f); Assert.AreEqual(1,privateResults,"Server rejects distant target");
            var pickup=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(NetworkEquipmentSetup.PickupPath));
            pickup.transform.position=Vector3.zero; pickup.GetComponent<NetworkObject>().Spawn();
            ulong pickupId=pickup.GetComponent<NetworkObject>().NetworkObjectId;
            yield return Until(()=>late.SpawnManager.SpawnedObjects.ContainsKey(pickupId),"Pickup replicated");
            var lateOwner=late.LocalClient.PlayerObject.GetComponent<NetworkEquipment>();
            var latePickup=late.SpawnManager.SpawnedObjects[pickupId].GetComponent<EquipmentPickup>();
            var hostOwner=host.LocalClient.PlayerObject.GetComponent<NetworkEquipment>();
            Assert.IsTrue(hostOwner.RequestPickup(pickup.GetComponent<EquipmentPickup>()));
            lateOwner.RequestPickup(latePickup);
            yield return Until(()=>hostOwner.Snapshot.Owns(1) && !late.SpawnManager.SpawnedObjects.ContainsKey(pickupId),"Pickup granted once and despawned");
            Assert.IsFalse(lateOwner.Snapshot.Owns(1),"Second claimant gets no duplicate grant");
            var snapshot=server.Snapshot; ulong owner=server.OwnerClientId;
            server.NetworkObject.Despawn(); yield return null;
            var replacement=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(NetworkEquipmentSetup.TestPlayerPath));
            replacement.GetComponent<NetworkObject>().SpawnAsPlayerObject(owner);
            var restored=replacement.GetComponent<NetworkEquipment>();
            yield return Until(()=>restored.Ready && restored.Snapshot.Head==snapshot.Head && restored.Snapshot.ClassId==snapshot.ClassId,"Respawn restores server state");
            // Disconnect must revoke the session record, even though scene teardown may despawn later.
            client.Shutdown();
            yield return Until(()=>!host.ConnectedClients.ContainsKey(owner),"Disconnect received");
            Assert.IsFalse(EquipmentSessionStore.For(host).TryGet(owner,out _));
            target.GetComponent<NetworkObject>().Despawn();
            Debug.Log("[EquipmentNetwork] Verified host + 2 clients: ownership, late join, private roll, range rejection, single pickup grant, respawn restore and disconnect cleanup.");
        }
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            foreach(var manager in managers) if(manager!=null) manager.Shutdown();
            yield return null; yield return null;
            for(int i=managers.Count-1;i>=0;i--) if(managers[i]!=null) Object.Destroy(managers[i].gameObject);
            managers.Clear(); yield return null;
            if(Application.isPlaying) yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        }
    }
}
