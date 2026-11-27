using Bindings = DarkFantasy.UI.ControlBindings;
using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Hints
{
    /// <summary>
    /// The one hint director of a scene (a NetworkObject placed in the scene or spawned from a prefab).
    ///
    /// Server: owns the run scheduler (<see cref="HintRunManager"/>), the replicated state of barriers, world texts and signals, the server-side
    /// barrier enforcement and the public scenario API (ServerTrigger and friends). Clients: play only what is addressed to them (ravens, subtitles,
    /// focus, skip votes, shield effects) and draw barriers, texts and signals from the replicated state.
    ///
    /// Files: HintDirector.cs (API, state), HintDirector.Server.cs (scheduler wiring, enforcement), HintDirector.Net.cs (replication, RPC),
    /// HintDirector.Client.cs (presentation).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class HintDirector : NetworkBehaviour
    {
        /// <summary>The director of this machine. In a host it is the host's one. Null before spawn and after despawn.</summary>
        public static HintDirector Instance { get; private set; }

        [Header("Art slots")]
        [Tooltip("Raven prefab from art. Needs an Animator with parameters Fly, Idle, Talk (bool) and Land, TakeOff, PushFlap (trigger); all optional. Empty uses the primitive placeholder.")]
        [SerializeField] private GameObject ravenPrefab;
        [Tooltip("Shield effect prefab. Optionally implements IHintShieldEffect; otherwise it is enabled at the hit point.")]
        [SerializeField] private GameObject shieldPrefab;
        [Header("Limits")]
        [Tooltip("Largest number of shield effects alive at once. More hits restart the oldest. A starting value until profiled.")]
        [SerializeField, Range(1, 24)] private int maxLiveShields = 6;
        [Header("Input")]
        [Tooltip("Key that votes to skip the current raven speech. Not a magic window: a small hint line only.")]
        [SerializeField] private Key skipKey = Key.X;
        [Header("Server")]
        [Tooltip("Put held players back when they cross a physical barrier (owner-authoritative movement can be wrong or modified).")]
        [SerializeField] private bool enforceBarriers = true;

        private HintStateModel model;
        public HintStateModel Model => model ?? (model = new HintStateModel());
        public ulong LocalClientId => NetworkManager != null ? NetworkManager.LocalClientId : 0UL;
        public bool IsServerActive => IsSpawned && IsServer;
        public int MaxLiveShields => maxLiveShields;
        public Key SkipKey { get => Bindings.KeyFor(Bindings.Action.SkipHint, skipKey); set => skipKey = value; }
        public bool EnforceBarriers { get => enforceBarriers; set => enforceBarriers = value; }

        /// <summary>The scheduler. Server only; null on a pure client.</summary>
        public HintRunManager Runs { get; private set; }

        /// <summary>A run ended: encounter id, run id, recipients, reason. Server only. Fires once per run.</summary>
        public event Action<HintRunEnded> RunEnded;
        /// <summary>The taught action was reported for the first time for this encounter and player. Server only.</summary>
        public event Action<string, ulong> TaskDone;
        /// <summary>A listener reported a hit on a raven: run, sender, world point. Server only. For scenario use; the shield itself does nothing to anyone.</summary>
        public event Action<uint, ulong, Vector3> RavenHit;
        /// <summary>Server corrected a held player: barrier id, client. Server only.</summary>
        public event Action<string, ulong> BarrierCorrected;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; }

        // ------------------------------------------------------------------ definitions

        private readonly Dictionary<string, HintEncounterDef> codeDefs = new Dictionary<string, HintEncounterDef>();

        /// <summary>
        /// Registers an encounter defined in code (no scene component). Server only. A scene <see cref="HintEncounter"/> with the same id is used
        /// when no code definition exists.
        /// </summary>
        public void ServerRegisterDefinition(HintEncounterDef def)
        {
            if (def == null || !HintIds.IsValid(def.Id)) throw new ArgumentException("Encounter id is missing or too long.");
            codeDefs[def.Id] = def;
            Runs?.Register(def);
        }

        private bool TryResolveDef(string encounterId, out HintEncounterDef def)
        {
            def = null;
            if (!HintIds.IsValid(encounterId)) return false;
            if (!codeDefs.TryGetValue(encounterId, out def))
            {
                var component = HintEncounter.Find(encounterId);
                if (component == null) { Debug.LogWarning("[Hints] Unknown encounter '" + encounterId + "'.", this); return false; }
                def = component.ToDef();
            }
            Runs.Register(def);
            return true;
        }

        // ------------------------------------------------------------------ public scenario API (server)

        /// <summary>Starts the encounter for its configured recipients (Team: one run for all; Personal: one run per recipient). True if a run was accepted.</summary>
        public bool ServerTrigger(string encounterId)
        {
            if (!IsServerActive || !TryResolveDef(encounterId, out var def)) return false;
            var recipients = ResolveRecipients(def);
            return Runs.Trigger(encounterId, recipients, ComputeTimings(def)) > 0;
        }

        /// <summary>Starts a personal run for one player. True if accepted (false: duplicate, already done, not connected).</summary>
        public bool ServerTriggerFor(string encounterId, ulong clientId)
        {
            if (!IsServerActive || !TryResolveDef(encounterId, out var def)) return false;
            return Runs.TriggerFor(encounterId, clientId, ComputeTimings(def));
        }

        /// <summary>Cancels all queued and running runs of the encounter.</summary>
        public void ServerCancel(string encounterId) { if (IsServerActive) Runs.Cancel(encounterId); }

        /// <summary>Cancels the encounter for one player only. A team run goes on for the others.</summary>
        public void ServerCancelFor(string encounterId, ulong clientId) { if (IsServerActive) Runs.CancelFor(encounterId, clientId); }

        /// <summary>
        /// The taught action was performed by the client. It may arrive at any time, also before the speech ends or even before it starts. The first report
        /// admits through linked barriers, hides linked texts and completes linked signals; a duplicate packet or stale repeat does nothing.
        /// </summary>
        public void ServerReportTaskDone(string encounterId, ulong clientId) { if (IsServerActive) Runs.ReportTaskDone(encounterId, clientId); }

        /// <summary>Reports the taught action for every connected player.</summary>
        public void ServerReportTaskDoneForAll(string encounterId)
        {
            if (!IsServerActive) return;
            var list = new List<ulong>(); GetServerPlayers(list);
            foreach (var c in list) Runs.ReportTaskDone(encounterId, c);
        }

        /// <summary>True once the taught action was reported for this encounter and player (until reset).</summary>
        public bool IsTaskDone(string encounterId, ulong clientId) => Runs != null && Runs.IsTaskDone(encounterId, clientId);

        /// <summary>Forgets that the action was done, so the encounter can run again. Server only.</summary>
        public void ServerResetEncounter(string encounterId) { if (IsServerActive) Runs.ResetEncounter(encounterId); }

        // ------------------------------------------------------------------ players

        /// <summary>Client ids of all connected players that have a body. Server only. No allocation if the list has capacity.</summary>
        public void GetServerPlayers(List<ulong> into)
        {
            into.Clear();
            if (NetworkManager == null) return;
            var clients = NetworkManager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++) into.Add(clients[i].ClientId);
        }

        public bool TryGetPlayerPosition(ulong clientId, out Vector3 position)
        {
            position = default;
            if (NetworkManager == null || !NetworkManager.ConnectedClients.TryGetValue(clientId, out var client) || client.PlayerObject == null) return false;
            position = client.PlayerObject.transform.position;
            return true;
        }

        /// <summary>This machine's own player body (null in a pure observer).</summary>
        public NetworkObject LocalPlayerObject => NetworkManager != null && NetworkManager.LocalClient != null ? NetworkManager.LocalClient.PlayerObject : null;

        private readonly List<ulong> recipientScratch = new List<ulong>();

        private List<ulong> ResolveRecipients(HintEncounterDef def)
        {
            recipientScratch.Clear();
            switch (def.Recipients)
            {
                case HintRecipientRule.HostOnly: recipientScratch.Add(NetworkManager.ServerClientId); break;
                case HintRecipientRule.ExplicitClientIds:
                    foreach (var c in def.ExplicitClients) if (NetworkManager.ConnectedClients.ContainsKey(c)) recipientScratch.Add(c);
                    break;
                default: GetServerPlayers(recipientScratch); break;
            }
            return recipientScratch;
        }

        // ------------------------------------------------------------------ timings

        private HintTimings ComputeTimings(HintEncounterDef def)
        {
            var timings = HintTimings.Default;
            var route = HintRavenRoute.Find(def.RouteId);
            if (route != null) { timings.Arrive = route.ArriveSeconds(def.Arrival); timings.Leave = route.LeaveSeconds(def.Arrival); }
            else { timings.Arrive = 2.5f; timings.Leave = 1.5f; }
            float speak = 0f;
            for (int i = 0; i < def.Lines.Length; i++) speak += HintAudio.LineSeconds(def.Lines[i], def.Speaker) + (i > 0 ? .25f : 0f);
            timings.Speak = def.Lines.Length == 0 ? 1f : speak + .25f;
            timings.Perch = .6f;
            return timings;
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            stateList = new NetworkList<HintStateEntry>(null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
            textList = new NetworkList<HintTextEntry>(null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        }

        public override void OnNetworkSpawn()
        {
            if (Instance == null || IsServer) Instance = this;
            HintSignal.Enabled += RegisterSignal;
            foreach (var s in HintSignal.All) RegisterSignal(s);
            if (IsServer)
            {
                Runs = new HintRunManager(clientId => NetworkManager != null && NetworkManager.ConnectedClients.ContainsKey(clientId));
                foreach (var def in codeDefs.Values) Runs.Register(def);
                WireServer();
                NetworkManager.OnClientDisconnectCallback += OnClientGone;
                FlushReplication();
            }
            else
            {
                stateList.OnListChanged += OnStateListChanged;
                textList.OnListChanged += OnTextListChanged;
                ApplyReplicated();
            }
            if (IsClient) InitializeClient();
        }

        public override void OnNetworkDespawn()
        {
            HintSignal.Enabled -= RegisterSignal;
            if (IsServer)
            {
                if (NetworkManager != null) NetworkManager.OnClientDisconnectCallback -= OnClientGone;
                // Everything that belongs to this scene's hints stops: runs are cancelled (clients tear down by message, the server by event).
                if (Runs != null) { Runs.CancelAll(); UnwireServer(); }
            }
            else
            {
                stateList.OnListChanged -= OnStateListChanged;
                textList.OnListChanged -= OnTextListChanged;
            }
            TeardownClient();
            if (Instance == this) Instance = null;
        }

        public override void OnDestroy()
        {
            skipUi?.Dispose();
            TeardownClient();
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        private void Update()
        {
            if (IsServerActive) ServerUpdate();
            if (IsClient && IsSpawned) ClientUpdate();
        }

        // ------------------------------------------------------------------ signals registration (both sides)

        private void RegisterSignal(HintSignal signal)
        {
            if (signal == null) return;
            Model.Signals.Register(signal.ToData());
            if (!IsServer && lastReplicatedCount >= 0) ApplyReplicated();
        }

        /// <summary>Registers signal data from code (no scene component). Call it on every machine, like a scene object would exist everywhere.</summary>
        public void RegisterSignalData(HintSignalData data)
        {
            Model.Signals.Register(data);
            if (IsServer && IsSpawned) FlushReplication();
            else if (IsSpawned) ApplyReplicated();
        }

        internal void UnregisterSignal(string id)
        {
            // A disabled scene component keeps its replicated state in the model; only its registration data stays too, so nothing to do.
        }

        /// <summary>Attaches a sink (for example the future map adapter, or the lab's test sink) for one client. It gets every signal once, then changes.</summary>
        public void AddSignalSink(IHintSignalSink sink, ulong clientId) => Model.Signals.AddSink(sink, clientId);
        /// <summary>Attaches a sink for the local client of this machine.</summary>
        public void AddLocalSignalSink(IHintSignalSink sink) => Model.Signals.AddSink(sink, LocalClientId);
        public void RemoveSignalSink(IHintSignalSink sink) => Model.Signals.RemoveSink(sink);
    }
}
