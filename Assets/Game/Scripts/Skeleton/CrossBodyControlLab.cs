using System.Linq;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Skeleton
{
    [DefaultExecutionOrder(-250)]
    public sealed class CrossBodyControlLab : MonoBehaviour
    {
        [SerializeField] private SkeletonBody[] players;
        private int selected;
        private NetworkManager manager;
        private SkeletonWorld world;
        private SkeletonControlRouter router;
        private bool CanSelect => manager && manager.IsHost && manager.ConnectedClients.Count == 1;
        private void Awake()
        {
            world = GetComponent<SkeletonWorld>(); router = GetComponent<SkeletonControlRouter>();
            for (int i = 0; i < players.Length; i++) ApplyLocal(players[i], i == 0);
        }
        private void Start()
        {
            manager = NetworkManager.Singleton;
            manager.NetworkConfig.ConnectionApproval = false;
            manager.OnClientConnectedCallback += Connected;
            var flow = FindAnyObjectByType<DarkFantasy.Net.PortalSessionFlow>(); if (flow) flow.enabled = false;
            var lobby = FindAnyObjectByType<DarkFantasy.Net.LobbyState>(); if (lobby) lobby.gameObject.SetActive(false);
            var voice = FindAnyObjectByType<DarkFantasy.Voice.VoiceRuntime>(); if (voice) voice.gameObject.SetActive(false);
        }
        private void Connected(ulong client)
        {
            if (!manager.IsServer || client == manager.LocalClientId) return;
            var player = players.Skip(1).FirstOrDefault(p => p.OwnerClientId == manager.LocalClientId);
            if (!player) return;
            player.NetworkObject.ChangeOwnership(client); router.BindParticipant(player);
        }
        private void OnDestroy() { if (manager) manager.OnClientConnectedCallback -= Connected; }
        private void ApplyLocal(SkeletonBody body, bool local)
        {
            body.SetLocalControl(local);
            var mover = body.GetComponent<PlayerZombieMover>(); if (mover) mover.enabled = local;
            var hands = body.GetComponent<ItemHands>(); if (hands) hands.enabled = local;
            foreach (var camera in body.GetComponentsInChildren<Camera>(true))
                if (camera.gameObject.name != "Original body action view") camera.gameObject.SetActive(local);
        }
        private void Update()
        {
            if (!manager) return;
            for (int i = 0; i < players.Length; i++)
            {
                bool local = !manager.IsListening ? i == selected : CanSelect ? i == selected
                    : players[i].IsSpawned && players[i].IsOwner && (manager.IsHost ? i == 0 : i != 0);
                if (players[i].Local != local) { router.SelectionChanged(); ApplyLocal(players[i], local); }
            }
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = Cursor.lockState == CursorLockMode.Locked ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
            }
        }
        private void Arrange(int shift)
        {
            if (!world.Authority || !world.IsSpawned || players.Any(p => !p.IsSpawned)) return;
            // Trusted lab fixture only. Gameplay still uses SkeletonWorld's revision-checked requests.
            foreach (var player in players)
            {
                var skull = world.State.Get(player.BodyId * 3); if (skull == null) return;
                if (skull.Location == PartLocation.Installed) world.Detach(skull.Target, SkeletonSlot.Skull);
                else if (skull.Location == PartLocation.Carried) world.State.Drop(skull.Id, skull.Revision, skull.Target);
            }
            for (int i = 0; i < players.Length; i++)
            {
                var skull = world.State.Get(players[i].BodyId * 3);
                int target = shift == -1 ? (i < 2 ? 1 - i : i) : (i + shift) % players.Length;
                world.State.Install(skull.Id, skull.Revision, players[i].BodyId, players[target].BodyId, true);
            }
            router.SelectionChanged();
        }
        private void OnGUI()
        {
            if (!manager) return;
            GUILayout.BeginArea(new Rect(Screen.width - 340, 15, 325, 350), GUI.skin.box);
            GUILayout.Label("Перекрёстное управление · Esc — курсор");
            if (!manager.IsListening && GUILayout.Button("Играть одному (локальный Host)"))
            {
                manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7796, "0.0.0.0"); manager.StartHost();
                Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            }
            if (CanSelect)
            {
                GUILayout.Label("Один участник за раз; это демонстрация маршрутов, не сетевой тест.");
                for (int i = 0; i < players.Length; i++)
                    if (GUILayout.Button("Управлять " + players[i].name)) { selected = i; router.SelectionChanged(); }
            }
            if (manager.IsHost)
            {
                if (GUILayout.Button("Обмен голов A ↔ B")) Arrange(-1);
                if (GUILayout.Button("Цикл голов A → B → C")) Arrange(1);
                if (GUILayout.Button("Каждому своя голова")) Arrange(0);
            }
            GUILayout.Label("WASD / Space / Ctrl / E — исходное тело.\nНаправление задаёт голова на нём.\nR — отсоединить собственную голову.");
            if (GUILayout.Button("Вернуть мышь в игру")) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            GUILayout.EndArea();
        }
    }
}
