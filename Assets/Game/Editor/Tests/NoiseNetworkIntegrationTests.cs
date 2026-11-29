using UnityEditor.TestTools;
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Unity.Netcode;
using DarkFantasy.Noise;

namespace DarkFantasy.EditorTests
{
    public class NoiseNetworkIntegrationTests
    {
        private NetworkManager manager;
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (manager && manager.IsListening) manager.Shutdown();
            if (Application.isPlaying) { yield return null; yield return new ExitPlayMode(); }
            manager = null;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator HostReceivesSyntheticNoiseThroughTransport()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/NoiseLab.unity");
            yield return new EnterPlayMode();
            Assert.IsTrue(Application.isPlaying, "The integration fixture must run in Play Mode.");
            // This test owns only noise transport; voice authentication would outlive teardown.
            foreach (var voice in Object.FindObjectsByType<DarkFantasy.Voice.VoiceRuntime>(FindObjectsSortMode.None)) voice.enabled = false;
            foreach (var flow in Object.FindObjectsByType<DarkFantasy.Net.PortalSessionFlow>(FindObjectsSortMode.None)) flow.enabled = false;
            foreach (var lobby in Object.FindObjectsByType<DarkFantasy.Net.LobbyState>(FindObjectsSortMode.None)) lobby.enabled = false;
            manager = Object.FindFirstObjectByType<NetworkManager>();
            Assert.IsNotNull(manager);
            Assert.IsTrue(manager.StartHost());
            var startupRelay = Object.FindFirstObjectByType<NoiseNetworkRelay>();
            var startupChannel = startupRelay.GetComponent<NoiseChannel>();
            startupChannel.Submit(new NoiseEvent("startup", Vector3.zero, 0, .8f, NoiseKind.Mechanism));
            Assert.AreEqual(1, startupRelay.AcceptedCount, "World event emitted before first Update must not be lost");
            float deadline = Time.realtimeSinceStartup + 10;
            while ((!manager.IsConnectedClient || manager.LocalClient.PlayerObject == null) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(manager.IsConnectedClient);
            yield return null;
            var lab = Object.FindFirstObjectByType<NoiseLab>();
            var relay = Object.FindFirstObjectByType<NoiseNetworkRelay>();
            NoiseEvent received = default;
            Vector3 positionAtReceipt = default;
            relay.ServerNoiseRaised += value =>
            {
                received = value;
                positionAtReceipt = manager.LocalClient.PlayerObject.transform.position;
            };
            lab.SetSynthetic(1);
            deadline = Time.realtimeSinceStartup + 5;
            while (relay.AcceptedCount < 2 && Time.realtimeSinceStartup < deadline) yield return null;
            lab.SetSynthetic(0);
            Assert.AreEqual(2, relay.AcceptedCount);
            Assert.AreEqual("player:0", received.Source);
            // The player can move again before the coroutine observes AcceptedCount.
            Assert.AreEqual(positionAtReceipt, received.Position);
            Assert.Greater(received.Intensity, 0);
            var channel = lab.GetComponent<NoiseChannel>();
            int confirmed = 0;
            channel.Confirmed += _ => confirmed++;
            foreach (var source in Object.FindObjectsByType<NoiseEmitter>(FindObjectsSortMode.None))
                Assert.IsTrue(source.Emit());
            Assert.AreEqual(4, confirmed);
            Assert.AreEqual(6, relay.AcceptedCount);
            var observers = Object.FindObjectsByType<NoiseListener>(FindObjectsSortMode.None);
            Assert.AreEqual(3, observers.Length);
            foreach (var observer in observers)
                if (observer.name == "Impacts only") Assert.AreEqual(1, observer.Count);
            manager.Shutdown();
            yield return new ExitPlayMode();
        }
    }
}
