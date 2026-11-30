using DarkFantasy.Net;
using DarkFantasy.UI;
using DarkFantasy.Items;
using System.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(NetworkManager))]
    public sealed partial class FarmSheepPlaytest : MonoBehaviour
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
        private const int FarmPacketQueueCapacity = 512;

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
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            ReadLowerLaunch();
#endif
        }

        private void OnDestroy()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            ClearLowerWarmup();
#endif
            if (!manager) return;
            manager.OnClientConnectedCallback -= Connected;
            manager.OnClientDisconnectCallback -= Disconnected;
        }

        private void Disconnected(ulong id)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            lowerSpawns.Remove(id);
#endif
            if (id != manager.LocalClientId) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (InLowerSession) EndLowerSession();
#endif
            starting = false;
            if (previewCamera) previewCamera.gameObject.SetActive(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public bool Launch(bool host, bool solo = false)
        {
            if (starting || manager.IsListening) return false;
            if (solo && !host) return false;
            var round = FindAnyObjectByType<FarmSheepRound>();
            if (round) round.AllowSoloPlaytest(solo);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!ConfigureLowerSession(host, solo)) return false;
#endif
            RavenArrivalLook.VisibleRaven?.ExpectArrivalParty(solo);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!lowerHost && !lowerGuest)
#endif
            {
                manager.NetworkConfig.ConnectionApproval = solo;
                manager.ConnectionApprovalCallback = solo ? ApproveSolo : null;
            }
            var transport = GetComponent<UnityTransport>();
            // Late join receives the authored scene and all player replicas together.
            transport.MaxPacketQueueSize = Mathf.Max(transport.MaxPacketQueueSize, FarmPacketQueueCapacity);
            ushort port = 17843;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            var args = System.Environment.GetCommandLineArgs();
            int arg = System.Array.IndexOf(args, "-farm-test-port");
            if (arg >= 0 && arg + 1 < args.Length && ushort.TryParse(args[arg + 1], out var testPort) && testPort > 0)
                port = testPort;
#endif
            transport.SetConnectionData(solo ? "127.0.0.1" : address, port, solo ? "127.0.0.1" : "0.0.0.0");
            starting = host ? manager.StartHost() : manager.StartClient();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!starting) ClearLowerWarmup();
#endif
            return starting;
        }

        private static void ApproveSolo(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.Approved = request.ClientNetworkId == NetworkManager.ServerClientId;
            response.CreatePlayerObject = response.Approved;
        }

        private void Connected(ulong id)
        {
            if (manager.IsServer && manager.ConnectedClients.TryGetValue(id,out var member) && member.PlayerObject)
            {
                Pose spawn;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (lowerHost)
                {
                    if (!TryLowerSpawn(id, out spawn))
                    {
                        if (id != NetworkManager.ServerClientId) manager.DisconnectClient(id);
                        return;
                    }
                }
                else
#endif
                    spawn = new Pose(start.position + start.rotation * Vector3.right * (nextSpawn++ * .9f), start.rotation);
                member.PlayerObject.GetComponent<NetPlayer>().Teleport(spawn.position, spawn.rotation);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (lowerHost) level.RecordLowerJoiningSpawn(member.PlayerObject.transform, spawn);
                else
#endif
                    level.RecordArrivalSpawn(member.PlayerObject.transform, spawn);
                if (networkLantern) StartCoroutine(GiveLantern(member.PlayerObject));
            }
            if (id != manager.LocalClientId) return;
            var player = manager.LocalClient?.PlayerObject;
            if (!player) return;
            level.SetSessionPlayer(player.transform);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (lowerHost) StartCoroutine(StartLowerShift(player));
#endif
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
                if (!player || !player.IsSpawned || !carry || !carry.IsSpawned || !carry.ServerGive(player)) yield break;
            }
            level.RecordStartingEquipment(player.transform);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (lowerHost && player.OwnerClientId == NetworkManager.ServerClientId) lowerEquipmentReady = true;
#endif
        }

        private void OnGUI()
        {
            if (manager.IsConnectedClient)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (InLowerSession)
                    GUI.Label(new Rect(Screen.width - 148, 15, 136, 26), "F10 · End lower test");
#endif
                return;
            }
            GUILayout.BeginArea(new Rect(24,24,380,170), GUI.skin.box);
            string title = UiLanguage.Text("Ферма Фрэнка", "Frank’s Farm");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (lowerGuest)
                title = UiLanguage.Text("Нижний конвейер · Гость", "Lower conveyor · Guest");
            else if (lowerProfile == LowerProfile.Day)
                title = UiLanguage.Text("Нижний конвейер · До колокола", "Lower conveyor · Day / Before Bell");
            else if (lowerProfile == LowerProfile.Night)
                title = UiLanguage.Text("Нижний конвейер · Ночная овца", "Lower conveyor · Night / Target Sheep");
#endif
            GUILayout.Label(title);
            if (starting && !manager.IsListening) starting = false;
            if (!starting)
            {
                address = GUILayout.TextField(address, 45);
                if (GUILayout.Button(UiLanguage.Text("Создать игру", "Host game"))) Launch(true);
                if (GUILayout.Button(UiLanguage.Text("Присоединиться", "Join game"))) Launch(false);
                if (GUILayout.Button(UiLanguage.Text("Играть одному", "Play solo"))) Launch(true, true);
            }
            else GUILayout.Label(UiLanguage.Text("Подключение…", "Connecting…"));
            GUILayout.EndArea();
        }
    }
}
