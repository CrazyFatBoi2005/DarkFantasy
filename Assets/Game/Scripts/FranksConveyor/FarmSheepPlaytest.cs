using DarkFantasy.Net;
using DarkFantasy.Items;
using System.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(NetworkManager))]
    public sealed class FarmSheepPlaytest : MonoBehaviour
    {
        [SerializeField] private ConveyorLevel level;
        [SerializeField] private GameObject preview;
        [SerializeField] private Camera previewCamera;
        [SerializeField] private GameObject networkLantern;
        private NetworkManager manager;
        private Pose start;
        private int nextSpawn;
        private string address = "127.0.0.1";
        private bool starting;

        public void Configure(ConveyorLevel farm, GameObject offline, Camera camera)
        { level = farm; preview = offline; previewCamera = camera; }

        private void Awake()
        {
            manager = GetComponent<NetworkManager>();
            manager.AddNetworkPrefab(manager.NetworkConfig.PlayerPrefab);
            if (networkLantern) manager.AddNetworkPrefab(networkLantern);
            start = new Pose(preview.transform.position, preview.transform.rotation);
            foreach (var behaviour in preview.GetComponents<Behaviour>()) behaviour.enabled = false;
            // Disable the local preview body before NGO collects authored scene NetworkObjects.
            preview.SetActive(false);
            var view = new GameObject("Farm lobby preview camera").AddComponent<Camera>();
            view.transform.SetPositionAndRotation(previewCamera.transform.position, previewCamera.transform.rotation);
            previewCamera = view;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            manager.OnClientConnectedCallback += Connected;
            manager.OnClientDisconnectCallback += Disconnected;
        }

        private void OnDestroy()
        {
            if (!manager) return;
            manager.OnClientConnectedCallback -= Connected;
            manager.OnClientDisconnectCallback -= Disconnected;
        }

        private void Disconnected(ulong id)
        {
            if (id != manager.LocalClientId) return;
            starting = false;
            if (previewCamera) previewCamera.gameObject.SetActive(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public bool Launch(bool host)
        {
            if (starting || manager.IsListening) return false;
            var transport = GetComponent<UnityTransport>();
            transport.SetConnectionData(address, 17843, "0.0.0.0");
            starting = host ? manager.StartHost() : manager.StartClient();
            return starting;
        }

        private void Connected(ulong id)
        {
            if (manager.IsServer && manager.ConnectedClients.TryGetValue(id,out var member) && member.PlayerObject)
            {
                var p = start.position + start.rotation * Vector3.right * (nextSpawn++ * .9f);
                member.PlayerObject.GetComponent<NetPlayer>().Teleport(p, start.rotation);
                if (networkLantern) StartCoroutine(GiveLantern(member.PlayerObject));
            }
            if (id != manager.LocalClientId) return;
            var player = manager.LocalClient?.PlayerObject;
            if (!player) return;
            level.SetSessionPlayer(player.transform);
            previewCamera.gameObject.SetActive(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private IEnumerator GiveLantern(NetworkObject player)
        {
            yield return null;
            if (!player || !player.IsSpawned) yield break;
            var instance = Instantiate(networkLantern,player.transform.position + Vector3.up,player.transform.rotation);
            var carry = instance.GetComponent<NetworkArtifactCarry>();
            instance.GetComponent<NetworkObject>().Spawn();
            if (!carry.ServerGive(player))
            {
                yield return null;
                if (player && player.IsSpawned && carry && carry.IsSpawned) carry.ServerGive(player);
            }
        }

        private void OnGUI()
        {
            if (manager.IsConnectedClient) return;
            GUILayout.BeginArea(new Rect(24,24,380,170), GUI.skin.box);
            GUILayout.Label("Ферма Фрэнка · проверка вдвоём");
            if (starting && !manager.IsListening) starting = false;
            if (!starting)
            {
                address = GUILayout.TextField(address, 45);
                if (GUILayout.Button("Создать игру")) Launch(true);
                if (GUILayout.Button("Подключиться")) Launch(false);
            }
            else GUILayout.Label("Подключение…");
            GUILayout.EndArea();
        }
    }
}
