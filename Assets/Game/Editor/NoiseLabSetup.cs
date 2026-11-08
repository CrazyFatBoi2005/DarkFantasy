using UnityEditor;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor.SceneManagement;
using UnityEngine;
using DarkFantasy.Noise;

namespace DarkFantasy.EditorTools
{
    public static class NoiseLabSetup
    {
        [MenuItem("Dark Fantasy/Labs/New Noise Lab")]
        public static void Create()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var lab = new GameObject("Noise Lab");
            lab.AddComponent<NoiseLab>();
            lab.AddComponent<NoiseNetworkRelay>();
            var channel = lab.GetComponent<NoiseChannel>();
            var kinds = new[] { NoiseKind.Footstep, NoiseKind.Impact, NoiseKind.Creature, NoiseKind.Mechanism };
            var sources = new NoiseEmitter[kinds.Length];
            for (int i = 0; i < kinds.Length; i++)
            {
                var source = new GameObject(kinds[i].ToString());
                source.transform.position = new Vector3(i * 2, 0, 0);
                sources[i] = source.AddComponent<NoiseEmitter>();
                sources[i].Configure(channel, kinds[i]);
            }
            var listeners = new NoiseListener[3];
            string[] names = { "All events journal", "Impacts only", "Loud events monitor" };
            for (int i = 0; i < listeners.Length; i++)
            {
                listeners[i] = new GameObject(names[i]).AddComponent<NoiseListener>();
                listeners[i].Configure(channel, i != 1, NoiseKind.Impact, i == 2 ? .7f : 0);
            }
            lab.AddComponent<NoiseSourcesHud>().Configure(sources, listeners);
            var player = new GameObject("Noise Lab Player");
            player.AddComponent<NetworkObject>();
            const string prefabPath = "Assets/Game/Scenes/Tests/NoiseLabPlayer.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(player, prefabPath);
            Object.DestroyImmediate(player);
            var network = new GameObject("Noise Lab Network");
            var transport = network.AddComponent<UnityTransport>();
            var manager = network.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = prefab, EnableSceneManagement = false };
            network.AddComponent<NoiseLabNetworkControls>();
            EditorSceneManager.SaveScene(scene, "Assets/Game/Scenes/Tests/NoiseLab.unity");
            Debug.Log("[DarkFantasy] Created 1 isolated noise laboratory.");
        }
    }
}
