using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;
using DarkFantasy.EventFocus;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Dialogue
{
    /// <summary>
    /// Server-authoritative runner for Group and Solo dialogues. A session-level scene object (placed in the scene,
    /// not on the player prefab). The server owns rosters, votes, the wheel result, checkpoints and effects;
    /// clients only send requests and render the snapshots they receive.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkObject))]
    public sealed partial class DialogueDirector : NetworkBehaviour
    {
        /// <summary>Local instance on this peer (null until the scene object exists).</summary>
        public static DialogueDirector Instance { get; private set; }
        /// <summary>
        /// Optional hook for a future death/downed system: return false for a client that cannot take part.
        /// A false answer during a Group run cancels it for everyone.
        /// </summary>
        public static Func<ulong, bool> AliveCheck;

        [Header("Checkpoints")]
        [SerializeField, Tooltip("Committed answers are keyed by this id; change it for an explicit story reset.")] private string playthroughId = "default";

        [Header("Group timing (hypotheses until playtested)")]
        [SerializeField, Min(.2f), Tooltip("Shortest time the node line is shown before voting opens.")] private float minLineSeconds = 1.2f;
        [SerializeField, Min(0f), Tooltip("Agreement banner before the chosen line is spoken.")] private float unanimousHold = 1.2f;
        [SerializeField, Min(0f), Tooltip("Pause between the result being known and the wheel starting to move.")] private float wheelLeadIn = .6f;
        [SerializeField, Range(1.5f, 4f), Tooltip("Spin duration; the design target is 2-3 seconds.")] private float spinSeconds = 2.6f;
        [SerializeField, Range(.3f, 2f), Tooltip("How long the winner stays highlighted; the design target is 0.6-1 second.")] private float resultHoldSeconds = .9f;

        [Header("Reading time (no audio)")]
        [SerializeField, Min(.5f)] private float minReadingSeconds = 2f;
        [SerializeField, Min(1f)] private float charsPerSecond = 16f;
        [SerializeField, Min(1f)] private float maxReadingSeconds = 14f;

        [Header("Requests")]
        [SerializeField, Min(0f), Tooltip("Minimum seconds between start requests from one client.")] private float startCooldown = .3f;

        private readonly DialogueSessionRegistry registry = new DialogueSessionRegistry();
        private readonly GroupCheckpointStore checkpoints = new GroupCheckpointStore();
        private readonly Dictionary<int, GroupRun> groups = new Dictionary<int, GroupRun>();
        private readonly Dictionary<string, HashSet<string>> flagSets = new Dictionary<string, HashSet<string>>();
        private readonly Dictionary<ulong, double> lastStart = new Dictionary<ulong, double>();
        private readonly List<GroupRun> scratch = new List<GroupRun>();
        private IVoteRandom random = new SystemVoteRandom();

        // Client-facing events (raised on every peer that receives the message, including the host).
        public event Action<GroupSnapshot> GroupSnapshotReceived;
        public event Action<string> StartRefused;
        public event Action<int, DialogueVoteStatus> VoteRejected;
        public event Action<SoloNodeMsg> SoloNodeReceived;
        public event Action<SoloLineMsg> SoloLineReceived;
        public event Action ClientReset;
        /// <summary>Server only: any Group effect, with the id of the source it belongs to.</summary>
        public event Action<string, DialogueEffect> EffectApplied;

        public string PlaythroughId { get => playthroughId; set => playthroughId = value; }
        public GroupCheckpointStore Checkpoints => checkpoints;
        public int ActiveGroupCount => groups.Count;
        public int ActiveSoloCount => solos.Count;
        public float SpinSeconds => spinSeconds;
        /// <summary>Test seam: replace the generator with a deterministic one.</summary>
        public void UseRandom(IVoteRandom value) { random = value ?? new SystemVoteRandom(); }

        private sealed class GroupRun
        {
            public GroupDialogueMachine Machine;
            public string SourceId, SourceSpeaker;
            public DialogueSource Source;
            public DialogueMode Mode;
            public int Version;
            public double Deadline, WheelStart;
            public string Notice;
            public readonly Dictionary<ulong, string> Names = new Dictionary<ulong, string>();
            public readonly Dictionary<ulong, IDisposable> Leases = new Dictionary<ulong, IDisposable>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; AliveCheck = null; }

        private void Awake()
        {
            Instance = this;
            // The director is the only thing a scene has to contain; its client-side views come with it.
            if (GetComponent<DialoguePresenter>() == null) gameObject.AddComponent<DialoguePresenter>();
            if (GetComponent<SoloObserverLabels>() == null) gameObject.AddComponent<SoloObserverLabels>();
            if (GetComponent<DialogueInteractor>() == null) gameObject.AddComponent<DialogueInteractor>();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer) NetworkManager.OnClientDisconnectCallback += OnClientGone;
            if (IsClient) RequestSnapshotRpc();
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                if (NetworkManager != null) NetworkManager.OnClientDisconnectCallback -= OnClientGone;
                CancelEverything(DialogueTexts.SourceLost);
            }
            ClientReset?.Invoke();
            if (Instance == this) Instance = null;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned) return;
            double now = NetworkManager.ServerTime.Time;
            scratch.Clear(); foreach (var run in groups.Values) scratch.Add(run);
            foreach (var run in scratch)
            {
                if (run.Machine.IsFinished) continue;
                string problem = GroupProblem(run);
                if (problem != null) { CancelGroup(run, problem); continue; }
                if (now >= run.Deadline) AdvanceGroup(run, now);
            }
            TickSolos(now);
        }

        // ------------------------------------------------------------------ client API

        /// <summary>Local player asks to start the dialogue of a source. The server answers with snapshots or a refusal.</summary>
        public bool RequestStart(string sourceId)
        {
            if (!IsSpawned || string.IsNullOrEmpty(sourceId)) return false;
            RequestStartRpc(sourceId); return true;
        }
        public bool SendVote(int sessionId, string nodeId, int revision, string choiceId)
        {
            if (!IsSpawned) return false;
            VoteRpc(sessionId, nodeId ?? "", revision, choiceId ?? ""); return true;
        }
        public void RequestCancel(int sessionId) { if (IsSpawned) CancelRpc(sessionId); }
        public bool SendSoloChoice(int runId, int revision, string choiceId)
        {
            if (!IsSpawned) return false;
            SoloChoiceRpc(runId, revision, choiceId ?? ""); return true;
        }
        public void RequestSnapshot() { if (IsSpawned) RequestSnapshotRpc(); }

        // ------------------------------------------------------------------ server API

        /// <summary>
        /// Server only. Atomic start check and creation; on refusal the readable reason is returned. Used by the
        /// request RPC and callable directly by scenario code (for example the tutorial).
        /// </summary>
        public bool TryStart(ulong initiator, DialogueSource source, out string refusal)
        {
            refusal = null;
            if (!IsServer || !IsSpawned) { refusal = DialogueTexts.NoDialogue; return false; }
            var graph = source != null ? source.Graph : null;
            if (graph == null) { refusal = DialogueTexts.NoDialogue; return false; }
            var roster = BuildPresence(source);
            var decision = GroupStartCheck.Evaluate(graph.Mode, source.AllowSoloFallback, initiator, roster, source.StartRadius,
                registry.IsPlayerBusy, registry.IsSourceBusy(source.SourceId));
            if (!decision.Allowed) { refusal = decision.Message; return false; }
            bool ok = decision.AsSolo ? StartSolo(initiator, source, graph) : StartGroup(initiator, source, graph, roster);
            if (!ok) refusal = DialogueTexts.SourceBusy;
            return ok;
        }

        /// <summary>Explicit story reset: forgets committed answers and dialogue flags of one playthrough.</summary>
        public void ResetPlaythrough(string id)
        {
            checkpoints.Clear(id);
            var doomed = new List<string>();
            foreach (var key in flagSets.Keys) if (key.StartsWith(id + "|", StringComparison.Ordinal)) doomed.Add(key);
            foreach (var key in doomed) flagSets.Remove(key);
        }

        // ------------------------------------------------------------------ group sessions

        private bool StartGroup(ulong initiator, DialogueSource source, DialogueGraph graph, List<PlayerPresence> roster)
        {
            var ids = new List<ulong>(roster.Count); foreach (var p in roster) ids.Add(p.ClientId);
            if (!registry.TryReserve(source.SourceId, ids, out int sessionId)) return false;
            var run = new GroupRun { Source = source, SourceId = source.SourceId, SourceSpeaker = source.SpeakerName, Mode = DialogueMode.Group };
            foreach (var p in roster) run.Names[p.ClientId] = p.Name;
            var src = source;
            run.Machine = new GroupDialogueMachine(sessionId, graph, FlagsFor(source), playthroughId, source.DialogueId, initiator, ids,
                WeightOf, checkpoints, random, effect => { if (src != null) src.RaiseEffect(effect); EffectApplied?.Invoke(run.SourceId, effect); });
            if (!run.Machine.Begin(source.EntryPhase)) { registry.Release(sessionId); return false; }
            groups[sessionId] = run;
            foreach (var id in ids) { var lease = AcquireLease(id); if (lease != null) run.Leases[id] = lease; }
            Schedule(run, NetworkManager.ServerTime.Time);
            Broadcast(run);
            return true;
        }

        private void AdvanceGroup(GroupRun run, double now)
        {
            var m = run.Machine;
            switch (m.Phase)
            {
                case GroupPhase.Line: m.OpenVoting(); break;
                case GroupPhase.Unanimous: case GroupPhase.Wheel: m.FinishResult(); break;
                case GroupPhase.ChosenLine: m.FinishChosenLine(); break;
                default: return;
            }
            AfterPhaseChange(run, now);
        }

        private void AfterPhaseChange(GroupRun run, double now)
        {
            if (run.Machine.IsFinished) { FinishGroup(run, DialogueEndReason.Completed, null); return; }
            Schedule(run, now); Broadcast(run);
        }

        private void Schedule(GroupRun run, double now)
        {
            var m = run.Machine; run.WheelStart = 0;
            switch (m.Phase)
            {
                case GroupPhase.Line: run.Deadline = now + Math.Max(minLineSeconds, Reading(m.Current.Text)); break;
                case GroupPhase.Voting: run.Deadline = double.MaxValue; break;
                case GroupPhase.Unanimous: run.Deadline = now + unanimousHold; break;
                case GroupPhase.Wheel: run.WheelStart = now + wheelLeadIn; run.Deadline = run.WheelStart + spinSeconds + resultHoldSeconds; break;
                case GroupPhase.ChosenLine: run.Deadline = now + Reading(m.Current.Choices[m.Result.ChoiceIndex].Text); break;
            }
        }

        private void CancelGroup(GroupRun run, string notice)
        {
            run.Machine.Cancel();
            FinishGroup(run, DialogueEndReason.Cancelled, notice);
        }

        private void FinishGroup(GroupRun run, DialogueEndReason reason, string notice)
        {
            run.Notice = notice ?? "";
            Broadcast(run);
            foreach (var lease in run.Leases.Values) lease.Dispose(); // only leases this run acquired
            run.Leases.Clear();
            registry.Release(run.Machine.SessionId);
            groups.Remove(run.Machine.SessionId);
            if (run.Source != null)
                run.Source.RaiseCompleted(new DialogueCompletion
                {
                    SourceId = run.SourceId, DialogueId = run.Source.DialogueId, Mode = DialogueMode.Group, Reason = reason,
                    Notice = run.Notice, Participants = new List<ulong>(run.Machine.Participants)
                });
        }

        private string GroupProblem(GroupRun run)
        {
            if (run.Source == null) return DialogueTexts.SourceLost;
            var parts = run.Machine.Participants;
            if (NetworkManager.ConnectedClientsIds.Count != parts.Count) return DialogueTexts.RosterChanged;
            foreach (var p in parts) if (!NetworkManager.ConnectedClients.ContainsKey(p)) return DialogueTexts.RosterChanged;
            foreach (var p in parts)
            {
                var body = NetworkManager.ConnectedClients[p].PlayerObject;
                if (body == null || !body.IsSpawned || (AliveCheck != null && !AliveCheck(p))) return DialogueTexts.ParticipantLost;
            }
            return null;
        }

        private GroupSnapshot Snapshot(GroupRun run)
        {
            var m = run.Machine;
            var s = new GroupSnapshot
            {
                SessionId = m.SessionId, Version = ++run.Version, Revision = m.Revision, Phase = (byte)m.Phase, SourceId = run.SourceId,
                NodeId = m.Current != null ? m.Current.Id : "", Line = m.Current != null ? m.Current.Text : "", Notice = run.Notice ?? "",
                NodeSpeaker = m.Current != null && !string.IsNullOrEmpty(m.Current.Speaker) ? m.Current.Speaker : run.SourceSpeaker,
                InitiatorId = m.Initiator, ChosenIndex = -1, WheelStart = run.WheelStart, SpinSeconds = spinSeconds, HoldSeconds = resultHoldSeconds
            };
            if (m.Current != null)
            {
                s.Choices = new ChoiceMsg[m.Current.Choices.Count];
                for (int i = 0; i < s.Choices.Length; i++) s.Choices[i] = new ChoiceMsg { Id = m.Current.Choices[i].Id, Text = m.Current.Choices[i].Text };
            }
            if (m.Round != null)
            {
                s.Voters = new VoterMsg[m.Round.VoterCount];
                for (int i = 0; i < s.Voters.Length; i++)
                {
                    var v = m.Round.VoterAt(i);
                    s.Voters[i] = new VoterMsg { ClientId = v.ClientId, Name = NameIn(run, v.ClientId), Weight = v.Weight, Pick = m.Round.PickOfVoter(i) };
                }
                s.TotalWeight = m.Round.TotalWeight;
            }
            else
            {
                s.Voters = new VoterMsg[m.Participants.Count];
                for (int i = 0; i < s.Voters.Length; i++) s.Voters[i] = new VoterMsg { ClientId = m.Participants[i], Name = NameIn(run, m.Participants[i]), Pick = -1 };
            }
            if (m.Result != null)
            {
                s.ChosenIndex = m.Result.ChoiceIndex; s.Unanimous = m.Result.Unanimous; s.Replayed = m.Result.Replayed;
                s.ResultSpeakerId = m.Result.SpeakerClientId; s.ResultSpeakerName = NameIn(run, m.Result.SpeakerClientId);
                if (m.Result.Wheel != null)
                {
                    var w = m.Result.Wheel;
                    s.TotalWeight = w.TotalWeight; s.WinningUnit = w.WinningUnit; s.WinnerSector = w.WinnerSector;
                    s.Sectors = new SectorMsg[w.Sectors.Count];
                    for (int i = 0; i < s.Sectors.Length; i++)
                        s.Sectors[i] = new SectorMsg { ClientId = w.Sectors[i].ClientId, ChoiceIndex = w.Sectors[i].ChoiceIndex, Weight = w.Sectors[i].Weight, StartUnit = w.Sectors[i].StartUnit };
                }
            }
            return s;
        }

        private static string NameIn(GroupRun run, ulong id) => run.Names.TryGetValue(id, out var name) ? name : "Игрок " + (id + 1);

        private void Broadcast(GroupRun run)
        {
            // During despawn the RPC channel may already be gone; a lost final snapshot is cleaned up by ClientReset.
            if (!IsSpawned) return;
            var targets = Connected(run.Machine.Participants);
            if (targets.Length == 0) return;
            try { GroupSnapshotRpc(Snapshot(run), RpcTarget.Group(targets, RpcTargetUse.Temp)); }
            catch (Exception e) { Debug.LogWarning("[DarkFantasy] Dialogue snapshot not delivered: " + e.Message, this); }
        }

        private ulong[] Connected(IReadOnlyList<ulong> ids)
        {
            var list = new List<ulong>(ids.Count);
            foreach (var id in ids) if (NetworkManager.ConnectedClients.ContainsKey(id)) list.Add(id);
            return list.ToArray();
        }

        // ------------------------------------------------------------------ shared helpers

        private void OnClientGone(ulong clientId)
        {
            scratch.Clear(); foreach (var run in groups.Values) scratch.Add(run);
            foreach (var run in scratch)
                if (run.Machine.IsParticipant(clientId) && !run.Machine.IsFinished) CancelGroup(run, DialogueTexts.RosterChanged);
            DropSoloOf(clientId);
            lastStart.Remove(clientId);
        }

        private void CancelEverything(string notice)
        {
            scratch.Clear(); foreach (var run in groups.Values) scratch.Add(run);
            foreach (var run in scratch) if (!run.Machine.IsFinished) CancelGroup(run, notice);
            CancelAllSolos();
        }

        private float Reading(string text) => DialogueTiming.ReadingSeconds(text, minReadingSeconds, charsPerSecond, maxReadingSeconds);

        private HashSet<string> FlagsFor(DialogueSource source)
        {
            string key = playthroughId + "|" + source.DialogueId;
            if (!flagSets.TryGetValue(key, out var set)) flagSets[key] = set = new HashSet<string>();
            return set;
        }

        /// <summary>Read once per participant when a round opens. Only an equipped amulet counts; see CharismaRule.</summary>
        private int WeightOf(ulong clientId)
        {
            if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out var client) || client.PlayerObject == null) return CharismaRule.NormalWeight;
            var equipment = client.PlayerObject.GetComponent<NetworkEquipment>();
            return equipment != null && equipment.Ready ? CharismaRule.VoteWeight(equipment.Snapshot) : CharismaRule.NormalWeight;
        }

        private List<PlayerPresence> BuildPresence(DialogueSource source)
        {
            var ids = new List<ulong>(NetworkManager.ConnectedClientsIds); ids.Sort();
            var list = new List<PlayerPresence>(ids.Count);
            foreach (var id in ids)
            {
                var body = NetworkManager.ConnectedClients.TryGetValue(id, out var client) ? client.PlayerObject : null;
                bool has = body != null && body.IsSpawned;
                list.Add(new PlayerPresence
                {
                    ClientId = id, Name = DialogueNames.Of(id), HasBody = has, Alive = AliveCheck == null || AliveCheck(id),
                    Distance = has ? Vector3.Distance(source.CenterPosition, body.transform.position) : float.PositiveInfinity
                });
            }
            return list;
        }

        private IDisposable AcquireLease(ulong clientId)
        {
            if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out var client) || client.PlayerObject == null) return null;
            var locks = client.PlayerObject.GetComponent<PlayerActionLocks>();
            if (locks == null) locks = client.PlayerObject.gameObject.AddComponent<PlayerActionLocks>();
            return locks.Acquire();
        }

        // ------------------------------------------------------------------ RPCs: client -> server

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestStartRpc(string sourceId, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            if (!NetworkManager.ConnectedClients.ContainsKey(sender)) return;
            double now = Time.unscaledTimeAsDouble;
            if (lastStart.TryGetValue(sender, out var last) && now - last < startCooldown) return;
            lastStart[sender] = now;
            if (!TryStart(sender, DialogueSource.Find(sourceId), out string refusal))
                StartRefusedRpc(refusal ?? DialogueTexts.NoDialogue, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void VoteRpc(int sessionId, string nodeId, int revision, string choiceId, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            DialogueVoteStatus status = DialogueVoteStatus.StaleSession;
            if (groups.TryGetValue(sessionId, out var run) && !run.Machine.IsFinished)
            {
                var before = run.Machine.Phase;
                status = run.Machine.Vote(sender, sessionId, nodeId, revision, choiceId);
                if (status == DialogueVoteStatus.Accepted)
                {
                    if (run.Machine.Phase != before) AfterPhaseChange(run, NetworkManager.ServerTime.Time); else Broadcast(run);
                    return;
                }
            }
            VoteRejectedRpc(sessionId, (byte)status, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void CancelRpc(int sessionId, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            if (groups.TryGetValue(sessionId, out var run) && !run.Machine.IsFinished && run.Machine.IsParticipant(sender))
            { CancelGroup(run, DialogueTexts.Cancelled); return; }
            if (solos.TryGetValue(sessionId, out var solo) && solo.Player == sender) CancelSolo(solo, DialogueTexts.Cancelled);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestSnapshotRpc(RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            foreach (var run in groups.Values)
                if (run.Machine.IsParticipant(sender)) GroupSnapshotRpc(Snapshot(run), RpcTarget.Single(sender, RpcTargetUse.Temp));
            SendSoloCatchUp(sender);
        }

        // ------------------------------------------------------------------ RPCs: server -> client

        [Rpc(SendTo.SpecifiedInParams)]
        private void GroupSnapshotRpc(GroupSnapshot snapshot, RpcParams rpc)
        {
            if (rpc.Receive.SenderClientId == NetworkManager.ServerClientId) GroupSnapshotReceived?.Invoke(snapshot);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void StartRefusedRpc(string reason, RpcParams rpc)
        {
            if (rpc.Receive.SenderClientId == NetworkManager.ServerClientId) StartRefused?.Invoke(reason);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void VoteRejectedRpc(int sessionId, byte status, RpcParams rpc)
        {
            if (rpc.Receive.SenderClientId == NetworkManager.ServerClientId) VoteRejected?.Invoke(sessionId, (DialogueVoteStatus)status);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void SoloNodeRpc(SoloNodeMsg message, RpcParams rpc)
        {
            if (rpc.Receive.SenderClientId == NetworkManager.ServerClientId) SoloNodeReceived?.Invoke(message);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void SoloLineRpc(SoloLineMsg message, RpcParams rpc)
        {
            if (rpc.Receive.SenderClientId == NetworkManager.ServerClientId) SoloLineReceived?.Invoke(message);
        }
    }
}
