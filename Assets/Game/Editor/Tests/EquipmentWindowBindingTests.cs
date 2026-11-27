using System.Collections;
using DarkFantasy.Equipment;
using DarkFantasy.EditorTools;
using DarkFantasy.UI;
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
    public sealed class EquipmentWindowBindingTests
    {
        private NetworkManager manager;
        private GameObject entryFlow;

        [Test] public void MissingNetworkStateCannotProduceLocalEquipmentMutations()
        {
            var binding = new EquipmentWindowBinding(null, null);
            Assert.That(binding.Read(0).Ready, Is.False);
            Assert.That(binding.Equip(1, 0, 1), Is.False);
            Assert.That(binding.Unequip(EquipmentSlot.Head, 0, 1), Is.False);
            Assert.That(binding.Pending, Is.False);
        }

        [UnityTest] public IEnumerator WindowUsesConfirmedHostStateAndExistingEquipmentCommands()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            var scene = SceneManager.CreateScene("NetworkEquipmentLab");
            SceneManager.SetActiveScene(scene);
            var root = new GameObject("Equipment UI Test Host");
            manager = root.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig { EnableSceneManagement = false };
            var transport = root.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 17996, "127.0.0.1");
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.PlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkEquipmentSetup.TestPlayerPath);
            manager.AddNetworkPrefab(manager.NetworkConfig.PlayerPrefab);
            foreach (var existing in Object.FindObjectsByType<DarkFantasy.Net.PortalSessionFlow>(FindObjectsInactive.Include))
                existing.enabled = false;
            manager.NetworkConfig.ConnectionData = DarkFantasy.Net.EntryClassPayload.Encode(2);
            entryFlow = new GameObject("Pre-entry class approval");
            var flow = entryFlow.AddComponent<DarkFantasy.Net.PortalSessionFlow>();
            typeof(DarkFantasy.Net.PortalSessionFlow).GetMethod("Bind",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(flow, new object[] { manager });
            flow.enabled = false;
            Assert.That(manager.StartHost(), Is.True);
            float deadline = Time.realtimeSinceStartup + 10f;
            while (manager.LocalClient.PlayerObject == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(manager.LocalClient.PlayerObject, Is.Not.Null);
            var network = manager.LocalClient.PlayerObject.GetComponent<NetworkEquipment>();
            Assert.That(network.Ready, Is.True);
            var binding = new EquipmentWindowBinding(network, network.GetComponent<PlayerCharacteristics>());
            Assert.That(network.Snapshot.ClassId, Is.EqualTo(2), "Class is seeded before the player spawns");
            Assert.That(network.ServerGrant(1), Is.True);
            Assert.That(binding.Equip(1, 0, 5), Is.True);
            var data = binding.Read(0);
            Assert.That(data.Slots[(int)EquipmentSlot.Head].Id, Is.EqualTo(1));
            Assert.That(data.Owned.Length, Is.EqualTo(1));
            Assert.That(data.Pending, Is.False, "Host confirmation is immediate; no optimistic UI copy");
            Assert.That(binding.Equip(2, 0, 5), Is.False, "Unowned item is unavailable to UI");
            Assert.That(network.Snapshot.Head, Is.EqualTo(1));
            Assert.That(binding.Unequip(EquipmentSlot.Head, 0, 5), Is.True);
            Assert.That(binding.Read(0).Slots[(int)EquipmentSlot.Head].Id, Is.Zero);
            var panel = network.GetComponent<PlayerEquipmentPanel>();
            if (panel == null) panel = network.gameObject.AddComponent<PlayerEquipmentPanel>();
            Assert.That(panel, Is.Not.Null);
            Assert.That(panel.OpenWindow(), Is.True);
            Assert.That(WindowRouter.IsTop(panel), Is.True);
            Assert.That(network.GetComponent<PlayerCharacteristics>().Get(Characteristic.Intelligence),
                Is.EqualTo(panel.GetComponent<PlayerEquipment>().State.Get(Characteristic.Intelligence)));
            panel.CloseWindow();
            Assert.That(WindowRouter.HasOpenWindows, Is.False);
            manager.Shutdown();
            Object.Destroy(entryFlow); entryFlow = null;
            Object.Destroy(root);
            manager = null;
            yield return null;
            yield return new ExitPlayMode();
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (manager != null) { manager.Shutdown(); Object.Destroy(manager.gameObject); manager = null; }
            if (entryFlow != null) { Object.Destroy(entryFlow); entryFlow = null; }
            if (Application.isPlaying) { yield return null; yield return new ExitPlayMode(); }
        }
    }
}
