using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;
using DarkFantasy.Inspection;
using DarkFantasy.Net;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Session-level scene object of the castle tutorial. The server is the only writer: it assigns corridors, evaluates the
    /// obstacles of every player against real game systems (see <see cref="TutorialObstacle"/> and its subclasses), pays one-time
    /// rewards, returns players to the start of an obstacle after a mistake, sells items through
    /// <see cref="NetworkEquipment.ServerGrant"/>, runs the orb occupancy and opens the gates. The economy itself lives in
    /// <see cref="CastleSessionState"/> inside <see cref="CastleSessionRuntime"/>.
    ///
    /// The tutorial quests are hidden: nothing here produces a task list. The only player feedback is the reward amount.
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
        [SerializeField] private TutorialObstacle[] obstacles = Array.Empty<TutorialObstacle>();
        [SerializeField] private TutorialItemDisplay[] displays = Array.Empty<TutorialItemDisplay>();
        [SerializeField] private Transform orbPoint;
        [SerializeField, Min(.5f)] private float orbInteractRadius = 2.5f;
        [Tooltip("Meeting hall volume. Used only when no dialogue anchor is set.")]
        [SerializeField] private TutorialVolume meetingHall;
        [Tooltip("The table the group conversation is held at: when every training player is within CastleLayout.DialogueRadius of it, GroupDialogueStageReached fires once.")]
        [SerializeField] private Transform dialogueAnchor;
        [Header("Rules")]
        [Tooltip("Off by default so an unfinished dialogue system can never soft-lock the exit.")]
        [SerializeField] private bool requireGroupDialogue;
        [SerializeField, Min(0f)] private float spawnGraceSeconds = 1.2f;
        [SerializeField, Min(.2f)] private float mistakeCooldownSeconds = 1.2f;
        [SerializeField, Min(.5f)] private float unavailableGraceSeconds = 3f;
        [SerializeField, Min(1f)] private float inspectReach = 6f;
        [SerializeField] private UnityEvent groupDialogueStageReachedEvent;

        private readonly NetworkList<CastleEntry> entries = new NetworkList<CastleEntry>();
        private readonly NetworkList<ulong> orbInside = new NetworkList<ulong>();
        private readonly NetworkVariable<bool> gateOpen = new NetworkVariable<bool>();
        private readonly NetworkVariable<bool> dialogueDone = new NetworkVariable<bool>();

        private CastleSessionRuntime runtime;
        private CorridorAllocator allocator;
        private readonly Dictionary<ulong, double> placedAt = new Dictionary<ulong, double>();
        private readonly Dictionary<ulong, double> lastMistakeAt = new Dictionary<ulong, double>();
        private readonly Dictionary<ulong, double> lastRescue = new Dictionary<ulong, double>();
        /// <summary>A training body this far below its corridor spawn has fallen out of the world and is put back.</summary>
        public const float FallRescueMetres = 40f;
        private readonly Dictionary<(ulong, TutorialStep), double> unavailableSince = new Dictionary<(ulong, TutorialStep), double>();
        private readonly Dictionary<ulong, byte> skipped = new Dictionary<ulong, byte>();
        private readonly Dictionary<(ulong, TutorialStep), int> stageSeen = new Dictionary<(ulong, TutorialStep), int>();
        private readonly List<ulong> scratchIds = new List<ulong>();
        private bool dirty = true, hallReached, exitExternal, hallExternal;
        private float nextPublish;

        // ------------------------------------------------------------------ events for the hints system (server)

        /// <summary>Server. A player's step was confirmed and rewarded. Once per player per step.</summary>
        public event Action<ulong, TutorialStep> ServerStepCompleted;
        /// <summary>Server. A player made a mistake and was returned to the start of the obstacle.</summary>
        public event Action<ulong, TutorialStep> ServerMistake;
        /// <summary>Server. A player reached the start of an obstacle for the first time.</summary>
        public event Action<ulong, TutorialStep> ServerObstacleEntered;
        /// <summary>Server. Every training player is within the meeting circle; the dialogue system starts from here (not fired once the dialogue is done).</summary>
        public event Action GroupDialogueStageReached;
        /// <summary>Server. A player's obstacle moved to another stage (the pick-up lesson: 0 take, 1 put down, 2 throw; the skeleton lesson: 1 = skull off). Also raised when a mistake sets it back.</summary>
        public event Action<ulong, TutorialStep, int> ServerStageChanged;
        /// <summary>Server. An obstacle was skipped for a player because the body lacks the real system it teaches. No reward is paid.</summary>
        public event Action<ulong, TutorialStep> ServerStepSkipped;
        /// <summary>Server. Client id, step, amount (kept from the first build).</summary>
        public event Action<ulong, TutorialStep, int> StepRewarded;
        /// <summary>Every peer. Orb occupancy or economy rows changed.</summary>
        public event Action StateChanged;
        /// <summary>Owner side: result of the latest purchase request.</summary>
        public event Action<PurchaseStatus, ushort, int> PurchaseResultReceived;

        public string CurrencyName => tuning != null ? tuning.CurrencyName : CastleText.DefaultCurrency;
        public float PullSeconds => tuning != null ? tuning.PullSeconds : .8f;
        public CastleRules Rules => CastleTuning.RulesOrDefault(tuning);
        public Vector3 OrbPosition => orbPoint != null ? orbPoint.position : transform.position;
        public float OrbInteractRadius => orbInteractRadius;
        public bool GateOpen => gateOpen.Value;
        public bool GroupDialogueDone => dialogueDone.Value;
        public bool RequireGroupDialogue => requireGroupDialogue;
        /// <summary>The hall exit is open: no dialogue is required, or it is done.</summary>
        public bool HallGateOpen => !requireGroupDialogue || dialogueDone.Value;
        /// <summary>Centre of the meeting circle: the dialogue anchor, else the hall volume, else this object.</summary>
        public Vector3 DialogueCenter => dialogueAnchor != null ? dialogueAnchor.position : meetingHall != null ? meetingHall.WorldCenter : transform.position;
        /// <summary>Whether a position is inside the meeting circle (the one radius the dialogue, the floor ring and the hall raven all use).</summary>
        public bool InDialogueRange(Vector3 world) =>
            dialogueAnchor == null && meetingHall != null ? meetingHall.Contains(world) : CastleLayout.InDialogueRange(DialogueCenter, world);
        public int StateVersion { get; private set; }
        public int OrbCount => orbInside.Count;
        public ulong OrbAt(int index) => orbInside[index];
        public bool OrbContains(ulong id) { for (int i = 0; i < orbInside.Count; i++) if (orbInside[i] == id) return true; return false; }
        public bool ExitGateExternal => exitExternal;
        public bool HallGateExternal => hallExternal;

        /// <summary>The equipment catalog of the local player (the same one the server uses), for item names in the menu and on pedestals.</summary>
        public EquipmentCatalog Catalog
        {
            get
            {
                var manager = NetworkManager;
                var player = manager != null && manager.LocalClient != null ? manager.LocalClient.PlayerObject : null;
                var equipment = player != null ? player.GetComponent<NetworkEquipment>() : null;
                return equipment != null ? equipment.Catalog : null;
            }
        }

        private void Awake() => Instance = this;
        public override void OnDestroy() { if (Instance == this) Instance = null; base.OnDestroy(); }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            runtime = CastleSessionRuntime.For(NetworkManager);
            entries.OnListChanged += ListChanged;
            orbInside.OnListChanged += OrbChanged;
            CastlePlayerKit.LocalInspected += OnLocalInspected;
            if (!IsServer) return;
            var state = runtime.EnsureState(Rules, tuning);
            runtime.TutorialPresent = true;
            allocator = new CorridorAllocator(Mathf.Max(1, corridorSpawns.Length));
            dialogueDone.Value = state.Progress.GroupDialogueDone;
            dirty = true;
        }

        public override void OnNetworkDespawn()
        {
            entries.OnListChanged -= ListChanged;
            orbInside.OnListChanged -= OrbChanged;
            CastlePlayerKit.LocalInspected -= OnLocalInspected;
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
        public bool TryOwnerEntry(int corridor, out CastleEntry entry)
        {
            for (int i = 0; i < entries.Count; i++) if (entries[i].Corridor == corridor) { entry = entries[i]; return true; }
            entry = default; return false;
        }
        public int Balance(ulong id) => TryEntry(id, out var e) ? e.Balance : 0;
        public bool HasFirstPick(ulong id) => TryEntry(id, out var e) && e.FirstPick;
        public ushort FirstItem(ulong id) => TryEntry(id, out var e) ? e.FirstItem : (ushort)0;

        /// <summary>True once the player's step is confirmed and paid.</summary>
        public bool StepDone(ulong clientId, TutorialStep step)
        {
            if (IsServer && runtime != null && runtime.State != null) return runtime.State.Progress.HasStep(clientId, step);
            return TryEntry(clientId, out var e) && e.HasStep(step);
        }

        /// <summary>Corridor index of a player, or -1 when they have none (a trained player who is free in the hub).</summary>
        public int CorridorOf(ulong clientId)
        {
            if (IsServer && allocator != null) return allocator.TryGet(clientId, out int corridor) ? corridor : -1;
            return TryEntry(clientId, out var e) ? e.Corridor : -1;
        }

        /// <summary>Every connected player has actually received an item (opening the menu does not count).</summary>
        public bool EveryoneHasFirstPick
        {
            get
            {
                if (IsServer && runtime != null && runtime.State != null && NetworkManager != null)
                    return runtime.State.Progress.Check(NetworkManager.ConnectedClientsIds).Ready;
                if (entries.Count == 0) return false;
                for (int i = 0; i < entries.Count; i++) if (!entries[i].FirstPick) return false;
                return true;
            }
        }

        /// <summary>Whether the plain collider at the end of an obstacle lets the corridor owner pass (step done or skipped).</summary>
        public bool PassOpen(int corridor, TutorialStep step) => TryOwnerEntry(corridor, out var e) && (e.HasStep(step) || e.IsSkipped(step));

        /// <summary>Readable reason the exit is closed, empty when it is open.</summary>
        public string GateReason()
        {
            if (gateOpen.Value) return string.Empty;
            var missing = new List<ulong>();
            for (int i = 0; i < entries.Count; i++) if (!entries[i].FirstPick) missing.Add(entries[i].ClientId);
            return CastleText.GateReason(missing, requireGroupDialogue && !dialogueDone.Value, CastleText.PlayerLabel);
        }

        // ------------------------------------------------------------------ authoring anchors and gate handover

        public TutorialObstacle FindObstacle(int corridor, TutorialStep step)
        {
            if (obstacles != null)
                for (int i = 0; i < obstacles.Length; i++)
                    if (obstacles[i] != null && obstacles[i].Corridor == corridor && obstacles[i].Step == step) return obstacles[i];
            for (int i = 0; i < TutorialObstacle.All.Count; i++)
                if (TutorialObstacle.All[i] != null && TutorialObstacle.All[i].Corridor == corridor && TutorialObstacle.All[i].Step == step) return TutorialObstacle.All[i];
            return null;
        }

        /// <summary>Start anchor of an obstacle (corridor index from 0), or null if that obstacle does not exist.</summary>
        public Transform ObstacleStart(int corridor, TutorialStep step) { var o = FindObstacle(corridor, step); return o != null ? o.Start : null; }
        /// <summary>End anchor of an obstacle, or null.</summary>
        public Transform ObstacleEnd(int corridor, TutorialStep step) { var o = FindObstacle(corridor, step); return o != null ? o.End : null; }

        /// <summary>
        /// Hands the end barrier of one obstacle to an external system (the hints system): the plain collider of this tutorial stays off, so
        /// there is no double gating. <see cref="PassOpen"/> still tells when the tutorial itself would let the player pass.
        /// </summary>
        public void UseExternalGate(TutorialStep step, int corridor) { var o = FindObstacle(corridor, step); if (o != null) o.SetExternalGate(true); }
        public void ReleaseExternalGate(TutorialStep step, int corridor) { var o = FindObstacle(corridor, step); if (o != null) o.SetExternalGate(false); }
        /// <summary>Hands the exit gate (end of the equip area, before the way back to the hub) to an external barrier. <see cref="GateOpen"/> still reports when it would open.</summary>
        public void UseExternalExitGate() => exitExternal = true;
        public void ReleaseExternalExitGate() => exitExternal = false;
        /// <summary>Hands the gate between the meeting hall and the orb room to an external barrier. <see cref="HallGateOpen"/> still reports when it would open.</summary>
        public void UseExternalHallGate() => hallExternal = true;
        public void ReleaseExternalHallGate() => hallExternal = false;

        // ------------------------------------------------------------------ server API

        /// <summary>Server. Pays a step once per player and announces it. Obstacle evaluation calls this; clients cannot.</summary>
        public bool ServerReportStep(ulong clientId, TutorialStep step)
        {
            if (!IsServer || !IsSpawned || runtime == null || runtime.State == null) return false;
            if (!NetworkManager.ConnectedClients.ContainsKey(clientId)) return false;
            var state = runtime.State;
            if (!state.Rules.TryStep(step, out var rule)) return false;
            if (rule.AfterShop && !state.Progress.HasFirstPick(clientId)) return false;
            if (!state.TryReward(clientId, step, out int amount)) return false;
            dirty = true;
            RewardRpc(amount, RpcTarget.Single(clientId, RpcTargetUse.Temp));
            StepRewarded?.Invoke(clientId, step, amount);
            ServerStepCompleted?.Invoke(clientId, step);
            return true;
        }

        public bool ServerHasStep(ulong clientId, TutorialStep step) =>
            runtime != null && runtime.State != null && runtime.State.Progress.HasStep(clientId, step);
        public ushort ServerFirstItem(ulong clientId) => runtime != null && runtime.State != null ? runtime.State.FirstItem(clientId) : (ushort)0;
        public bool ServerHasInspected(ulong clientId) => runtime != null && runtime.State != null && runtime.State.Progress.HasInspected(clientId);
        public int ServerMistakes(ulong clientId, TutorialStep step) => runtime != null && runtime.State != null ? runtime.State.Mistakes(clientId, step) : 0;

        /// <summary>Server. Stage of the obstacle this player is working on (0 when the obstacle is not bound to the player).</summary>
        public int ServerStage(ulong clientId, TutorialStep step)
        {
            if (allocator == null || !allocator.TryGet(clientId, out int corridor)) return 0;
            var obstacle = FindObstacle(corridor, step);
            return obstacle != null && obstacle.BoundClient == clientId ? obstacle.ProgressStage : 0;
        }

        /// <summary>Server. The latest mistake of this player at this obstacle was a timeout and not a real failure.</summary>
        public bool ServerMistakeTimedOut(ulong clientId, TutorialStep step)
        {
            if (allocator == null || !allocator.TryGet(clientId, out int corridor)) return false;
            var obstacle = FindObstacle(corridor, step);
            return obstacle != null && obstacle.LastMistakeTimedOut;
        }

        /// <summary>
        /// Server. A mistake: the player returns to the obstacle's retry point. Currency, completed steps and rewards stay untouched
        /// (the state only counts the mistake). A repeat inside the cooldown is ignored while the owner applies the teleport.
        /// </summary>
        public bool ReportMistake(ulong clientId, TutorialStep step)
        {
            if (!IsServer || !IsSpawned || runtime == null || runtime.State == null) return false;
            var state = runtime.State;
            if (state.Progress.HasStep(clientId, step) || !allocator.TryGet(clientId, out int corridor)) return false;
            double now = Time.unscaledTimeAsDouble;
            if (lastMistakeAt.TryGetValue(clientId, out double last) && now - last < mistakeCooldownSeconds) return false;
            var obstacle = FindObstacle(corridor, step);
            var player = CastleBody.PlayerOf(NetworkManager, clientId);
            if (obstacle == null || player == null) return false;
            lastMistakeAt[clientId] = now;
            state.RecordMistake(clientId, step);
            var net = player.GetComponent<NetPlayer>();
            Transform retry = obstacle.RetryPoint;
            if (net != null && net.IsSpawned)
                net.Teleport(retry.position, retry.rotation, resetMotion: obstacle is JumpObstacle);
            obstacle.ServerRetry(player);
            dirty = true;
            ServerMistake?.Invoke(clientId, step);
            return true;
        }

        /// <summary>Server. The group dialogue system calls this when the teaching conversation has finished. With <c>requireGroupDialogue</c> on, the hall exit and the final exit wait for it.</summary>
        public bool ServerCompleteGroupDialogueStage()
        {
            if (!IsServer || !IsSpawned || runtime == null || runtime.State == null || dialogueDone.Value) return false;
            runtime.State.Progress.GroupDialogueDone = true;
            dialogueDone.Value = true;
            return true;
        }

        /// <summary>Server. The step the player is working on in the linear corridor sequence (null when all are done or skipped).</summary>
        public TutorialObstacle ServerCurrentObstacle(ulong clientId)
        {
            if (runtime == null || runtime.State == null || allocator == null || !allocator.TryGet(clientId, out int corridor)) return null;
            return CurrentLinear(clientId, corridor, runtime.State);
        }

        private TutorialObstacle CurrentLinear(ulong clientId, int corridor, CastleSessionState state)
        {
            skipped.TryGetValue(clientId, out byte skipMask);
            foreach (var step in CastleLayout.CorridorOrder)
            {
                if (state.Progress.HasStep(clientId, step) || (skipMask & (1 << (int)step)) != 0) continue;
                var obstacle = FindObstacle(corridor, step);
                if (obstacle != null) return obstacle;
            }
            return null;
        }

        // ------------------------------------------------------------------ server loop

        private void Update()
        {
            if (!IsServer || !IsSpawned || runtime == null || runtime.State == null) return;
            var state = runtime.State;
            var ids = NetworkManager.ConnectedClientsIds;
            allocator.Reconcile(ids);
            CleanupGone(ids);
            PlaceNewcomers(ids, state);
            TickObstacles(ids, state);
            DropGoneFromOrb(ids);
            CheckHall(ids);
            bool open = state.Progress.Check(ids).Ready && HallGateOpen;
            if (gateOpen.Value != open) gateOpen.Value = open;
            // Publish on a timer, not only when this controller marked itself dirty: the economy also changes through the session runtime
            // (checkpoint restores, level awards) and the replicated rows must follow. Unchanged rows are not written.
            if (Time.unscaledTime >= nextPublish) { dirty = false; nextPublish = Time.unscaledTime + .15f; Publish(ids, state); }
        }

        private void CleanupGone(IReadOnlyList<ulong> ids)
        {
            scratchIds.Clear();
            foreach (var pair in placedAt) if (!Contains(ids, pair.Key)) scratchIds.Add(pair.Key);
            foreach (var pair in lastMistakeAt) if (!Contains(ids, pair.Key) && !scratchIds.Contains(pair.Key)) scratchIds.Add(pair.Key);
            foreach (var pair in skipped) if (!Contains(ids, pair.Key) && !scratchIds.Contains(pair.Key)) scratchIds.Add(pair.Key);
            for (int i = 0; i < scratchIds.Count; i++) { placedAt.Remove(scratchIds[i]); lastMistakeAt.Remove(scratchIds[i]); lastRescue.Remove(scratchIds[i]); skipped.Remove(scratchIds[i]); }
            if (stageSeen.Count > 0)
            {
                var gone = new List<(ulong, TutorialStep)>();
                foreach (var pair in stageSeen) if (!Contains(ids, pair.Key.Item1)) gone.Add(pair.Key);
                for (int i = 0; i < gone.Count; i++) stageSeen.Remove(gone[i]);
            }
            if (obstacles == null) return;
            for (int i = 0; i < obstacles.Length; i++)
            {
                var o = obstacles[i];
                if (o == null || o.BoundClient == TutorialObstacle.Unbound) continue;
                if (!Contains(ids, o.BoundClient) || !allocator.TryGet(o.BoundClient, out int c) || c != o.Corridor) o.Unbind();
            }
        }

        private static bool Contains(IReadOnlyList<ulong> ids, ulong id) { for (int i = 0; i < ids.Count; i++) if (ids[i] == id) return true; return false; }

        private void PlaceNewcomers(IReadOnlyList<ulong> ids, CastleSessionState state)
        {
            if (corridorSpawns.Length == 0) return;
            // The session flow bootstraps itself in EVERY scene, but only a hub that it loaded tracks "scene synchronized" per player. In another
            // scene (the test lab, started with a plain StartHost) waiting for it would wait forever, so it is consulted in the hub only.
            var flow = gameObject.scene.name == PortalSessionFlow.HubScene ? PortalSessionFlow.Instance : null;
            double now = Time.unscaledTimeAsDouble;
            for (int i = 0; i < ids.Count; i++)
            {
                ulong id = ids[i];
                // A player who already bought their first item has been through the tutorial: they stay free in the hub.
                if (state.Progress.HasFirstPick(id)) continue;
                var playerObject = CastleBody.PlayerOf(NetworkManager, id);
                if (playerObject == null) continue;
                var player = playerObject.GetComponent<NetPlayer>();
                if (player == null || !player.IsSpawned) continue;
                if (flow != null && !flow.IsSynchronized(id)) continue;
                var spawn = corridorSpawns[allocator.GetOrAssign(id) % corridorSpawns.Length];
                if (spawn == null) continue;
                if (!placedAt.TryGetValue(id, out double at))
                {
                    placedAt[id] = now; dirty = true;
                    player.Teleport(spawn.position, spawn.rotation);
                    // The player starts AT the first obstacle: announce it now, whatever the distance to its start anchor, so the first lesson
                    // (the raven greeting) never depends on walking onto a volume.
                    var first = CurrentLinear(id, allocator.GetOrAssign(id), state);
                    if (first != null && CastleLayout.IsCorridorObstacle(first.Step) && state.MarkObstacleEntered(id, first.Step)) ServerObstacleEntered?.Invoke(id, first.Step);
                }
                else if ((now - at < spawnGraceSeconds && (player.transform.position - spawn.position).sqrMagnitude > 9f)
                    || player.transform.position.y < spawn.position.y - FallRescueMetres)
                {
                    // Another system placed it after us, or the body fell out of the world: put it back (at most four times a second).
                    RescueAt(player, id, spawn, now);
                }
            }
        }

        private void RescueAt(NetPlayer player, ulong id, Transform target, double now, bool resetMotion = false)
        {
            if (lastRescue.TryGetValue(id, out double last) && now - last <= .25) return;
            lastRescue[id] = now;
            player.Teleport(target.position, target.rotation, resetMotion);
        }

        private void TickObstacles(IReadOnlyList<ulong> ids, CastleSessionState state)
        {
            if (obstacles == null || obstacles.Length == 0) return;
            double now = Time.unscaledTimeAsDouble;
            float dt = Time.deltaTime;
            for (int i = 0; i < ids.Count; i++)
            {
                ulong id = ids[i];
                if (!allocator.TryGet(id, out int corridor)) continue;
                var playerObject = CastleBody.PlayerOf(NetworkManager, id);
                if (playerObject == null || !playerObject.IsSpawned || !placedAt.ContainsKey(id)) continue;
                var current = CurrentLinear(id, corridor, state);
                for (int k = 0; k < obstacles.Length; k++)
                {
                    var obstacle = obstacles[k];
                    if (obstacle == null || obstacle.Corridor != corridor) continue;
                    obstacle.Bind(id, playerObject);
                    if (obstacle.Flow == ObstacleFlow.Linear && obstacle != current)
                    {
                        if (obstacle is JumpObstacle jump && state.Progress.HasStep(id, jump.Step)
                            && jump.HasFallen(playerObject.transform.position) && playerObject.TryGetComponent(out NetPlayer player))
                            RescueAt(player, id, jump.RetryPoint, now, resetMotion: true);
                        continue;
                    }
                    if (obstacle.Flow == ObstacleFlow.Side && obstacle.Step == TutorialStep.InspectEquip && !state.Progress.HasFirstPick(id)) continue;
                    Evaluate(obstacle, id, playerObject, state, now, dt);
                }
            }
        }

        private void Evaluate(TutorialObstacle obstacle, ulong id, NetworkObject player, CastleSessionState state, double now, float dt)
        {
            var step = obstacle.Step;
            if (state.Progress.HasStep(id, step)) return;
            var key = (id, step);
            if (!obstacle.ServerAvailable(player))
            {
                // The real system may still be registering right after spawn; skip only if it stays missing.
                if (!unavailableSince.TryGetValue(key, out double since)) unavailableSince[key] = now;
                else if (now - since >= unavailableGraceSeconds) MarkSkipped(id, step);
                return;
            }
            unavailableSince.Remove(key);
            if (obstacle.StartReached(player.transform.position) && state.MarkObstacleEntered(id, step)) ServerObstacleEntered?.Invoke(id, step);
            switch (obstacle.ServerTick(this, id, player, dt))
            {
                case ObstacleResult.Completed: ServerReportStep(id, step); break;
                case ObstacleResult.Mistake: ReportMistake(id, step); break;
            }
            int stage = obstacle.ProgressStage;
            stageSeen.TryGetValue(key, out int seen);
            if (stage != seen)
            {
                stageSeen[key] = stage;
                // Reaching the ledge proves the player is already on their own route.
                // The spawn correction must no longer pull them back from the moat run-up.
                if (step == TutorialStep.Jump && stage > 0)
                    placedAt[id] = Math.Min(placedAt[id], now - spawnGraceSeconds);
                if (!state.Progress.HasStep(id, step)) ServerStageChanged?.Invoke(id, step, stage);
            }
        }

        private void MarkSkipped(ulong id, TutorialStep step)
        {
            skipped.TryGetValue(id, out byte mask);
            byte bit = (byte)(1 << (int)step);
            if ((mask & bit) != 0) return;
            skipped[id] = (byte)(mask | bit);
            dirty = true;
            Debug.LogWarning($"[Castle] Obstacle {step} skipped for client {id}: the real system it teaches is not present on this player body (no skeleton system / item). No reward is paid for it.");
            ServerStepSkipped?.Invoke(id, step);
        }

        private void CheckHall(IReadOnlyList<ulong> ids)
        {
            if (hallReached || (dialogueAnchor == null && meetingHall == null) || ids.Count == 0 || runtime.State == null) return;
            int training = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                if (!allocator.TryGet(ids[i], out _)) continue;     // trained players stay free in the hub
                training++;
                var player = CastleBody.PlayerOf(NetworkManager, ids[i]);
                if (player == null || !InDialogueRange(player.transform.position)) return;
            }
            if (training == 0) return;
            hallReached = true;
            if (dialogueDone.Value) return;
            GroupDialogueStageReached?.Invoke();
            groupDialogueStageReachedEvent?.Invoke();
        }

        private void Publish(IReadOnlyList<ulong> ids, CastleSessionState state)
        {
            var wanted = new List<CastleEntry>(ids.Count);
            for (int i = 0; i < ids.Count; i++)
            {
                ulong id = ids[i];
                skipped.TryGetValue(id, out byte skipMask);
                byte flags = 0;
                if (state.Progress.HasFirstPick(id)) flags |= CastleEntry.FirstPickFlag;
                if (state.Progress.HasInspected(id)) flags |= CastleEntry.InspectedFlag;
                wanted.Add(new CastleEntry
                {
                    ClientId = id, Balance = state.Wallet.Balance(id), Steps = state.Progress.StepMask(id), Flags = flags,
                    Skipped = skipMask, CorridorPlusOne = (byte)(allocator.TryGet(id, out int c) ? c + 1 : 0), FirstItem = state.FirstItem(id),
                });
            }
            bool sameIds = entries.Count == wanted.Count;
            for (int i = 0; sameIds && i < wanted.Count; i++) sameIds = entries[i].ClientId == wanted[i].ClientId;
            if (!sameIds)
            {
                entries.Clear();
                for (int i = 0; i < wanted.Count; i++) entries.Add(wanted[i]);
                return;
            }
            for (int i = 0; i < wanted.Count; i++) if (!entries[i].Equals(wanted[i])) entries[i] = wanted[i];
        }

        private void DropGoneFromOrb(IReadOnlyList<ulong> ids)
        {
            for (int i = orbInside.Count - 1; i >= 0; i--)
                if (!Contains(ids, orbInside[i])) orbInside.RemoveAt(i);
        }

        // ------------------------------------------------------------------ client requests (RPCs, all validated on the server)

        /// <summary>Owner side: ask to be pulled into the orb.</summary>
        public void RequestEnterOrb() { if (IsSpawned) EnterOrbRpc(); }
        public void RequestExitOrb() { if (IsSpawned) ExitOrbRpc(); }
        public void RequestPurchase(ushort itemId) { if (IsSpawned) PurchaseRpc(itemId); }

        private void OnLocalInspected(InspectableItem item)
        {
            if (!IsSpawned || item == null) return;
            var display = item.GetComponentInParent<TutorialItemDisplay>();
            if (display != null) InspectedRpc(display.Corridor);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void EnterOrbRpc(RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            if (!IsServer || OrbContains(sender)) return;
            var flow = PortalSessionFlow.Instance;
            if (flow != null && flow.Departing) return;
            var player = CastleBody.PlayerOf(NetworkManager, sender);
            if (player == null) return;
            var net = player.GetComponent<NetPlayer>();
            if (net != null && (net.Caught || net.Escaped)) return;
            if (CastleBody.IsAshDead(player, out _)) return;
            // Generous slack: the client decides when to press F, the server only rejects the clearly distant.
            float limit = orbInteractRadius + 1.5f;
            if ((player.transform.position - OrbPosition).sqrMagnitude > limit * limit) return;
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
            var state = runtime.State;
            bool hadFirst = state.Progress.HasFirstPick(sender);
            var result = state.Shop.Purchase(sender, itemId, equipment.Snapshot, equipment.ServerGrant);
            if (result.Ok && !hadFirst) state.SetFirstItem(sender, itemId);
            dirty = true;
            PurchaseResultRpc((byte)result.Status, itemId, result.BalanceAfter, target);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void InspectedRpc(int displayCorridor, RpcParams rpc = default)
        {
            if (!IsServer || runtime == null || runtime.State == null || allocator == null) return;
            ulong sender = rpc.Receive.SenderClientId;
            if (!allocator.TryGet(sender, out int corridor) || corridor != displayCorridor) return;
            var state = runtime.State;
            if (!state.Progress.HasFirstPick(sender) || state.FirstItem(sender) == 0 || state.Progress.HasInspected(sender)) return;
            var player = CastleBody.PlayerOf(NetworkManager, sender);
            TutorialItemDisplay display = null;
            for (int i = 0; displays != null && i < displays.Length; i++) if (displays[i] != null && displays[i].Corridor == corridor) { display = displays[i]; break; }
            if (player == null || display == null) return;
            if ((player.transform.position - display.ItemPosition).sqrMagnitude > inspectReach * inspectReach) return;   // the item itself, not the display's root
            if (state.Progress.MarkInspected(sender)) dirty = true;
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void RewardRpc(int amount, RpcParams rpc) =>
            CastleHud.Show(CastleText.Reward(amount, CurrencyName));

        [Rpc(SendTo.SpecifiedInParams)]
        private void PurchaseResultRpc(byte status, ushort itemId, int balance, RpcParams rpc) =>
            PurchaseResultReceived?.Invoke((PurchaseStatus)status, itemId, balance);

        private NetworkEquipment EquipmentOf(ulong id)
        {
            var player = CastleBody.PlayerOf(NetworkManager, id);
            return player != null ? player.GetComponent<NetworkEquipment>() : null;
        }
    }
}
