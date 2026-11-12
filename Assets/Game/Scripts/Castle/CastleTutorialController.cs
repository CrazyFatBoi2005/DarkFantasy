using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;
using DarkFantasy.Net;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Session-level scene object of the castle tutorial. The server is the only writer: it replicates
    /// balances, steps and first-pick flags, pays step rewards reported by server-side triggers, sells items
    /// through <see cref="NetworkEquipment.ServerGrant"/>, runs the orb occupancy and opens the exit gate.
    /// The economy itself lives in <see cref="CastleSessionState"/> inside <see cref="CastleSessionRuntime"/>.
    /// </summary>
    // Runs after HubPortal so the corridor teleport is the last placement of a newcomer in a frame.
    [DefaultExecutionOrder(100), DisallowMultipleComponent]
    public sealed class CastleTutorialController : NetworkBehaviour
    {
        public static CastleTutorialController Instance { get; private set; }

        [Header("Data")]
        [SerializeField] private CastleTuning tuning;
        [Header("Scene")]
        [Tooltip("One spawn per corridor, in corridor order.")]
        [SerializeField] private Transform[] corridorSpawns = Array.Empty<Transform>();
        [SerializeField] private Transform orbPoint;
        [SerializeField, Min(.5f)] private float orbInteractRadius = 2.5f;
        [Tooltip("Meeting hall volume: when every player is inside, GroupDialogueStageReached fires once.")]
        [SerializeField] private TutorialVolume meetingHall;
        [Header("Rules")]
        [Tooltip("Off by default so an unfinished dialogue system can never soft-lock the exit.")]
        [SerializeField] private bool requireGroupDialogue;
        [SerializeField, Min(0f)] private float spawnGraceSeconds = .4f;
        [SerializeField] private UnityEvent groupDialogueStageReachedEvent;

        private readonly NetworkList<CastleEntry> entries = new NetworkList<CastleEntry>();
        private readonly NetworkList<ulong> orbInside = new NetworkList<ulong>();
        private readonly NetworkVariable<bool> gateOpen = new NetworkVariable<bool>();
        private readonly NetworkVariable<bool> dialogueDone = new NetworkVariable<bool>();

        private CastleSessionRuntime runtime;
        private CorridorAllocator allocator;
        private readonly Dictionary<ulong, double> placedAt = new Dictionary<ulong, double>();
        private bool dirty = true, hallReached;
        private float nextPublish;

        /// <summary>Server only. Team assembled in the meeting hall; the dialogue system starts from here.</summary>
        public event Action GroupDialogueStageReached;
        /// <summary>Server only. Client id, step, amount.</summary>
        public event Action<ulong, TutorialStep, int> StepRewarded;
        /// <summary>Every peer. Orb occupancy or economy rows changed.</summary>
        public event Action StateChanged;

        public string CurrencyName => tuning != null ? tuning.CurrencyName : "Наставление Некроманта";
        public float PullSeconds => tuning != null ? tuning.PullSeconds : .6f;
        public CastleRules Rules => CastleTuning.RulesOrDefault(tuning);
        public Vector3 OrbPosition => orbPoint != null ? orbPoint.position : transform.position;
        public float OrbInteractRadius => orbInteractRadius;
        public bool GateOpen => gateOpen.Value;
        public bool DialogueDone => dialogueDone.Value;
        public bool RequireGroupDialogue => requireGroupDialogue;
        public int StateVersion { get; private set; }
        public int OrbCount => orbInside.Count;
        public ulong OrbAt(int index) => orbInside[index];
        public bool OrbContains(ulong id) { for (int i = 0; i < orbInside.Count; i++) if (orbInside[i] == id) return true; return false; }

        private void Awake() => Instance = this;
        public override void OnDestroy() { if (Instance == this) Instance = null; base.OnDestroy(); }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            runtime = CastleSessionRuntime.For(NetworkManager);
            entries.OnListChanged += ListChanged;
            orbInside.OnListChanged += OrbChanged;
            if (!IsServer) return;
            var state = runtime.EnsureState(Rules);
            runtime.TutorialPresent = true;
            allocator = new CorridorAllocator(Mathf.Max(1, corridorSpawns.Length));
            dialogueDone.Value = state.Progress.GroupDialogueDone;
            dirty = true;
        }

        public override void OnNetworkDespawn()
        {
            entries.OnListChanged -= ListChanged;
            orbInside.OnListChanged -= OrbChanged;
            if (IsServer && runtime != null) runtime.TutorialPresent = false;
            if (Instance == this) Instance = null;
        }

        private void ListChanged(NetworkListEvent<CastleEntry> _) { StateVersion++; StateChanged?.Invoke(); }
        private void OrbChanged(NetworkListEvent<ulong> _) { StateVersion++; StateChanged?.Invoke(); }

        // ------------------------------------------------------------------ views (every peer)

        public bool TryEntry(ulong id, out CastleEntry entry)
        {
            for (int i = 0; i < entries.Count; i++) if (entries[i].ClientId == id) { entry = entries[i]; return true; }
            entry = default; return false;
        }
        public int Balance(ulong id) => TryEntry(id, out var e) ? e.Balance : 0;
        public bool HasFirstPick(ulong id) => TryEntry(id, out var e) && e.FirstPick;
        public bool StepDone(ulong id, TutorialStep step) => TryEntry(id, out var e) && e.HasStep(step);

        /// <summary>Readable reason the exit is closed, empty when it is open.</summary>
        public string GateReason()
        {
            if (gateOpen.Value) return string.Empty;
            var missing = new List<ulong>();
            for (int i = 0; i < entries.Count; i++) if (!entries[i].FirstPick) missing.Add(entries[i].ClientId);
            return CastleText.GateReason(missing, requireGroupDialogue && !dialogueDone.Value, CastleText.PlayerLabel);
        }

        // ------------------------------------------------------------------ server API

        /// <summary>Server. Pays a tutorial step once per player. Triggers call this; clients cannot.</summary>
        public bool ServerReportStep(ulong clientId, TutorialStep step)
        {
            if (!IsServer || !IsSpawned || runtime == null || runtime.State == null) return false;
            if (!NetworkManager.ConnectedClients.ContainsKey(clientId)) return false;
            var state = runtime.State;
            if (!state.Rules.TryStep(step, out var rule)) return false;
            if (rule.AfterShop && !state.Progress.HasFirstPick(clientId)) return false;
            if (!state.TryReward(clientId, step, out int amount)) return false;
            dirty = true;
            RewardRpc((byte)step, amount, RpcTarget.Single(clientId, RpcTargetUse.Temp));
            StepRewarded?.Invoke(clientId, step, amount);
            return true;
        }

        public bool ServerHasStep(ulong clientId, TutorialStep step) =>
            runtime != null && runtime.State != null && runtime.State.Progress.HasStep(clientId, step);

        /// <summary>
        /// Server. The group dialogue system calls this when the teaching conversation has finished.
        /// With <c>requireGroupDialogue</c> on, the exit gate also waits for it.
        /// </summary>
        public bool ServerCompleteGroupDialogueStage()
        {
            if (!IsServer || !IsSpawned || runtime == null || runtime.State == null || dialogueDone.Value) return false;
            runtime.State.Progress.GroupDialogueDone = true;
            dialogueDone.Value = true;
            return true;
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned || runtime == null || runtime.State == null) return;
            var state = runtime.State;
            var ids = NetworkManager.ConnectedClientsIds;
            allocator.Reconcile(ids);
            PlaceNewcomers(ids, state);
            DropGoneFromOrb(ids);
            CheckHall(ids);
            bool open = state.Progress.Check(ids).Ready && (!requireGroupDialogue || state.Progress.GroupDialogueDone);
            if (gateOpen.Value != open) gateOpen.Value = open;
            if (dirty && Time.unscaledTime >= nextPublish) { dirty = false; nextPublish = Time.unscaledTime + .15f; Publish(ids, state); }
        }

        private void PlaceNewcomers(IReadOnlyList<ulong> ids, CastleSessionState state)
        {
            if (state.Progress.TeamComplete || corridorSpawns.Length == 0) return;
            var flow = PortalSessionFlow.Instance;
            double now = Time.unscaledTimeAsDouble;
            for (int i = 0; i < ids.Count; i++)
            {
                ulong id = ids[i];
                if (!NetworkManager.ConnectedClients.TryGetValue(id, out var client) || client.PlayerObject == null) continue;
                var player = client.PlayerObject.GetComponent<NetPlayer>();
                if (player == null || !player.IsSpawned) continue;
                if (flow != null && !flow.IsSynchronized(id)) continue;
                var spawn = corridorSpawns[allocator.GetOrAssign(id) % corridorSpawns.Length];
                if (spawn == null) continue;
                if (!placedAt.TryGetValue(id, out double at))
                {
                    placedAt[id] = now;
                    player.Teleport(spawn.position, spawn.rotation);
                }
                else if (now - at < spawnGraceSeconds && (player.transform.position - spawn.position).sqrMagnitude > 9f)
                    player.Teleport(spawn.position, spawn.rotation); // another system placed it after us
            }
        }

        private void CheckHall(IReadOnlyList<ulong> ids)
        {
            if (hallReached || meetingHall == null || ids.Count == 0) return;
            for (int i = 0; i < ids.Count; i++)
            {
                if (!NetworkManager.ConnectedClients.TryGetValue(ids[i], out var client) || client.PlayerObject == null) return;
                if (!meetingHall.Contains(client.PlayerObject.transform.position)) return;
            }
            hallReached = true;
            GroupDialogueStageReached?.Invoke();
            groupDialogueStageReachedEvent?.Invoke();
        }

        private void Publish(IReadOnlyList<ulong> ids, CastleSessionState state)
        {
            var wanted = new List<CastleEntry>(ids.Count);
            for (int i = 0; i < ids.Count; i++)
                wanted.Add(new CastleEntry
                {
                    ClientId = ids[i], Balance = state.Wallet.Balance(ids[i]), Steps = state.Progress.StepMask(ids[i]),
                    Flags = state.Progress.HasFirstPick(ids[i]) ? CastleEntry.FirstPickFlag : (byte)0,
                });
            bool same = entries.Count == wanted.Count;
            for (int i = 0; same && i < wanted.Count; i++) same = entries[i].Equals(wanted[i]);
            if (same) return;
            entries.Clear();
            for (int i = 0; i < wanted.Count; i++) entries.Add(wanted[i]);
        }

        private void DropGoneFromOrb(IReadOnlyList<ulong> ids)
        {
            for (int i = orbInside.Count - 1; i >= 0; i--)
            {
                bool present = false;
                for (int k = 0; k < ids.Count && !present; k++) present = ids[k] == orbInside[i];
                if (!present) orbInside.RemoveAt(i);
            }
        }

        // ------------------------------------------------------------------ orb RPCs

        /// <summary>Owner side: ask to be pulled into the orb.</summary>
        public void RequestEnterOrb() { if (IsSpawned) EnterOrbRpc(); }
        public void RequestExitOrb() { if (IsSpawned) ExitOrbRpc(); }
        public void RequestPurchase(ushort itemId) { if (IsSpawned) PurchaseRpc(itemId); }
        public void RequestThrowHit(int targetId) { if (IsSpawned) ThrowHitRpc(targetId); }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void EnterOrbRpc(RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            if (!IsServer || OrbContains(sender)) return;
            var flow = PortalSessionFlow.Instance;
            if (flow != null && flow.Departing) return;
            if (!NetworkManager.ConnectedClients.TryGetValue(sender, out var client) || client.PlayerObject == null) return;
            // Generous slack: the client decides when to press F, the server only rejects the clearly distant.
            float limit = orbInteractRadius + 1.5f;
            if ((client.PlayerObject.transform.position - OrbPosition).sqrMagnitude > limit * limit) return;
            orbInside.Add(sender);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void ExitOrbRpc(RpcParams rpc = default)
        {
            if (!IsServer) return;
            ulong sender = rpc.Receive.SenderClientId;
            for (int i = orbInside.Count - 1; i >= 0; i--) if (orbInside[i] == sender) orbInside.RemoveAt(i);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void PurchaseRpc(ushort itemId, RpcParams rpc = default)
        {
            if (!IsServer || runtime == null || runtime.State == null) return;
            ulong sender = rpc.Receive.SenderClientId;
            var target = RpcTarget.Single(sender, RpcTargetUse.Temp);
            var equipment = EquipmentOf(sender);
            if (!OrbContains(sender) || equipment == null || !equipment.Ready)
            {
                PurchaseResultRpc((byte)PurchaseStatus.NotAllowed, itemId, Balance(sender), target);
                return;
            }
            var result = runtime.State.Shop.Purchase(sender, itemId, equipment.Snapshot, equipment.ServerGrant);
            dirty = true;
            PurchaseResultRpc((byte)result.Status, itemId, result.BalanceAfter, target);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void ThrowHitRpc(int targetId, RpcParams rpc = default)
        {
            if (!IsServer) return;
            ulong sender = rpc.Receive.SenderClientId;
            var target = TutorialThrowTarget.Find(targetId);
            if (target == null || !NetworkManager.ConnectedClients.TryGetValue(sender, out var client) || client.PlayerObject == null) return;
            // Stones are client-simulated props, so the server can only sanity-check who may report which target.
            if (!target.AcceptsReportFrom(client.PlayerObject.transform.position)) return;
            ServerReportStep(sender, target.Step);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void RewardRpc(byte step, int amount, RpcParams rpc) =>
            CastleHud.Show(CastleText.Reward((TutorialStep)step, amount, CurrencyName));

        [Rpc(SendTo.SpecifiedInParams)]
        private void PurchaseResultRpc(byte status, ushort itemId, int balance, RpcParams rpc) =>
            PurchaseResultReceived?.Invoke((PurchaseStatus)status, itemId, balance);

        /// <summary>Owner side: result of the latest purchase request.</summary>
        public event Action<PurchaseStatus, ushort, int> PurchaseResultReceived;

        private NetworkEquipment EquipmentOf(ulong id) =>
            NetworkManager.ConnectedClients.TryGetValue(id, out var client) && client.PlayerObject != null
                ? client.PlayerObject.GetComponent<NetworkEquipment>() : null;
    }
}
