using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Skeleton
{
    /// <summary>Isolated diagnostic harness; never installed in the shared player prefab.</summary>
    public sealed class SkeletonAssemblyLab : NetworkBehaviour
    {
        [SerializeField] private SkeletonBody[] players;
        [SerializeField, Tooltip("Skeleton placed ahead of the players for assembly practice.")]
        private SkeletonBody assemblyTarget;
        private bool targetPrepared;
        private NetworkManager subscribedManager;
        private string address = "127.0.0.1";
        private void Awake()
        {
            Application.runInBackground = true;
            // Input readers run before this harness's Update; establish control before their first frame.
            for (int i = 0; i < players.Length; i++) players[i].SetLocalControl(i == 0);
            if (assemblyTarget) assemblyTarget.SetLocalControl(false);
        }
        private void Start()
        {
            var flow = FindFirstObjectByType<DarkFantasy.Net.PortalSessionFlow>(); if (flow) flow.enabled = false;
            var lobby = FindFirstObjectByType<DarkFantasy.Net.LobbyState>(); if (lobby) lobby.gameObject.SetActive(false);
            var voice = FindFirstObjectByType<DarkFantasy.Voice.VoiceRuntime>(); if (voice) voice.gameObject.SetActive(false);
            var manager = Unity.Netcode.NetworkManager.Singleton;
            manager.NetworkConfig.ConnectionApproval = false;
            manager.OnClientConnectedCallback += Connected;
            subscribedManager = manager;
        }
        public override void OnDestroy()
        {
            if (subscribedManager) subscribedManager.OnClientConnectedCallback -= Connected;
            base.OnDestroy();
        }
        private void Connected(ulong client)
        {
            var manager = Unity.Netcode.NetworkManager.Singleton;
            if (!manager.IsServer) return;
            if (client != manager.LocalClientId && players.Length > 1) players[1].NetworkObject.ChangeOwnership(client);
        }
        private void Update()
        {
            var manager = Unity.Netcode.NetworkManager.Singleton;
            var world = GetComponent<SkeletonWorld>();
            if (assemblyTarget)
            {
                assemblyTarget.SetLocalControl(false);
                var targetMover = assemblyTarget.GetComponent<PlayerZombieMover>(); if (targetMover) targetMover.enabled = false;
                var targetHands = assemblyTarget.GetComponent<ItemHands>(); if (targetHands) targetHands.enabled = false;
                foreach (var camera in assemblyTarget.GetComponentsInChildren<Camera>(true)) camera.gameObject.SetActive(false);
                if (!targetPrepared && world.Authority && assemblyTarget.IsSpawned && world.Body(assemblyTarget.BodyId))
                    targetPrepared = world.Disassemble(assemblyTarget.BodyId);
            }
            for (int i = 0; i < players.Length; i++)
            {
                bool local = manager.IsListening ? players[i].IsSpawned && players[i].OwnerClientId == manager.LocalClientId
                    && (i == 0 ? manager.IsHost : !manager.IsHost) : i == 0;
                players[i].SetLocalControl(local);
                var mover = players[i].GetComponent<PlayerZombieMover>(); if (mover) mover.enabled = local;
                var hands = players[i].GetComponent<ItemHands>(); if (hands) hands.enabled = local;
                foreach (var camera in players[i].GetComponentsInChildren<Camera>(true)) camera.gameObject.SetActive(local);
            }
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            { Cursor.lockState = Cursor.lockState == CursorLockMode.Locked ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = Cursor.lockState != CursorLockMode.Locked; }
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                DisassembleLocalPlayer();
            }
        }
        public override void OnNetworkDespawn() { targetPrepared = false; }
        public void DisassembleLocalPlayer()
        {
            if (!IsSpawned) return;
            foreach (var player in players)
                if (player.Local && player.IsOwner)
                {
                    DisassembleSelfRpc(player.BodyId);
                    return;
                }
        }
        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void DisassembleSelfRpc(ulong bodyId, RpcParams rpc = default)
        {
            foreach (var player in players)
                if (player.IsSpawned && player.BodyId == bodyId && player.OwnerClientId == rpc.Receive.SenderClientId)
                {
                    var world = GetComponent<SkeletonWorld>();
                    var skull = world.Part(bodyId * 3);
                    if (skull && skull.Location == PartLocation.Installed && skull.Target != bodyId)
                        world.Detach(skull.Target, SkeletonSlot.Skull);
                    else world.Disassemble(bodyId);
                    return;
                }
        }
        private void OnGUI()
        {
            var manager = Unity.Netcode.NetworkManager.Singleton; var world = FindFirstObjectByType<SkeletonWorld>();
            GUILayout.BeginArea(new Rect(Screen.width - 330, 15, 315, 310), GUI.skin.box);
            GUILayout.Label("R — разобрать себя / Esc — курсор");
            if (!manager.IsListening)
            {
                address = GUILayout.TextField(address);
                GUILayout.Label("Сеть запускайте после перезапуска Play: офлайн-состояние не переносится.");
                if (GUILayout.Button("Host")) { manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7795, "0.0.0.0"); manager.StartHost(); }
                if (GUILayout.Button("Client")) { manager.GetComponent<UnityTransport>().SetConnectionData(address, 7795); manager.StartClient(); }
            }
            if (world && world.Authority)
            {
                for (int i = 0; i < players.Length; i++)
                {
                    if (GUILayout.Button("Разобрать " + players[i].name)) world.Disassemble(players[i].BodyId);
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Левая рука " + (i + 1))) world.Detach(players[i].BodyId, SkeletonSlot.LeftArm);
                    if (GUILayout.Button("Правая рука " + (i + 1))) world.Detach(players[i].BodyId, SkeletonSlot.RightArm);
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.Label("E — взять часть / установить на тело / отпустить\nСвободный череп: WASD + пробел, E на тело");
            if (GUILayout.Button("Играть")) { if (!manager.IsListening) { manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7795, "0.0.0.0"); manager.StartHost(); } Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            GUILayout.EndArea();
        }
    }
}
