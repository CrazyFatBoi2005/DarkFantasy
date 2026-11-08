using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.TestTools;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using DarkFantasy.Locomotion;
using Object=UnityEngine.Object;
namespace DarkFantasy.EditorTests
{
    public sealed class PigNetworkTests
    {
        const string Path="Assets/Game/Art/PigArtifact/NetworkTestTarget.prefab";
        readonly List<NetworkManager> managers=new List<NetworkManager>();GameObject prefab;
        NetworkManager Manager(string name)
        {
            var go=new GameObject(name);var nm=go.AddComponent<NetworkManager>();managers.Add(nm);
            nm.NetworkConfig=new NetworkConfig{EnableSceneManagement=false,ConnectionApproval=false};var transport=go.AddComponent<UnityTransport>();transport.SetConnectionData("127.0.0.1",18779,"127.0.0.1");nm.NetworkConfig.NetworkTransport=transport;nm.AddNetworkPrefab(prefab);return nm;
        }
        static IEnumerator Until(Func<bool> predicate,string message){double until=Time.realtimeSinceStartupAsDouble+12;while(!predicate()&&Time.realtimeSinceStartupAsDouble<until)yield return null;Assert.IsTrue(predicate(),message);}
        [UnityTest] public IEnumerator FormReplicatesToClientAndLateJoinThenExpires()
        {
            var go=new GameObject("Pig test target");go.AddComponent<NetworkObject>();var cc=go.AddComponent<CharacterController>();cc.height=1.8f;cc.center=Vector3.up*.9f;go.AddComponent<PlayerZombieMover>().enabled=false;go.AddComponent<PigTransformation>();prefab=PrefabUtility.SaveAsPrefabAsset(go,Path);Object.DestroyImmediate(go);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);yield return new EnterPlayMode();
            foreach(var flow in Object.FindObjectsByType<DarkFantasy.Net.PortalSessionFlow>(FindObjectsInactive.Include))flow.enabled=false;
            foreach(var lobby in Object.FindObjectsByType<DarkFantasy.Net.LobbyState>(FindObjectsInactive.Include))lobby.enabled=false;
            foreach(var voice in Object.FindObjectsByType<DarkFantasy.Voice.VoiceRuntime>(FindObjectsSortMode.None))voice.enabled=false;
            var host=Manager("Pig Host");Assert.IsTrue(host.StartHost());
            var instance=Object.Instantiate(prefab);var net=instance.GetComponent<NetworkObject>();net.Spawn();ulong id=net.NetworkObjectId;var server=instance.GetComponent<PigTransformation>();
            var client=Manager("Pig Client");Assert.IsTrue(client.StartClient());yield return Until(()=>client.IsConnectedClient&&client.SpawnManager.SpawnedObjects.ContainsKey(id),"Client receives target");
            var remote=client.SpawnManager.SpawnedObjects[id].GetComponent<PigTransformation>();Assert.IsFalse(remote.TryTransform(5),"Client cannot authorize own form");Assert.IsTrue(server.TryTransform(5));
            yield return Until(()=>remote.Active,"Client sees pig form");Assert.AreEqual(3,remote.StealthBonus);Assert.That(remote.GetComponent<CharacterController>().height,Is.EqualTo(.55f).Within(.001));
            var late=Manager("Pig Late Join");Assert.IsTrue(late.StartClient());yield return Until(()=>late.IsConnectedClient&&late.SpawnManager.SpawnedObjects.ContainsKey(id),"Late join receives target");var lateForm=late.SpawnManager.SpawnedObjects[id].GetComponent<PigTransformation>();yield return Until(()=>lateForm.Active,"Late join receives active form");
            yield return Until(()=>!server.Active&&!remote.Active&&!lateForm.Active,"All peers restore after expiry");Assert.That(remote.GetComponent<CharacterController>().height,Is.EqualTo(1.8f).Within(.001));Assert.AreEqual(0,remote.StealthBonus);
        }
        [UnityTearDown] public IEnumerator Cleanup(){foreach(var nm in managers)if(nm){nm.Shutdown();Object.Destroy(nm.gameObject);}managers.Clear();yield return null;if(Application.isPlaying)yield return new ExitPlayMode();AssetDatabase.DeleteAsset(Path);}
    }
}
