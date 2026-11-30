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
        /// <summary>
        /// Local instance on this peer (null until the scene object exists). With several NetworkManagers in one
        /// process (tests) the last spawned director wins; code that knows its manager should use the instance it holds.
        /// </summary>
        public static DialogueDirector Instance { get; private set; }
        /// <summary>
        /// Optional extra veto on top of the built-in death check (<see cref="DialogueDeath"/>): return false for a
        /// client that cannot take part. A false answer during a Group run cancels it for everyone.
        /// </summary>
        public static Func<ulong, bool> AliveCheck;

        [Header("Checkpoints")]
        [SerializeField, Tooltip("Committed answers are keyed by this id; change it for an explicit story reset.")] private string playthroughId = "default";

        [Header("Group timing (hypotheses until playtested)")]
        [SerializeField, Min(.2f), Tooltip("Minimum duration for a closing NPC line. Choices never wait for this timer.")] private float minLineSeconds = 1.2f;
        [SerializeField, Min(0f), Tooltip("Minimum agreement result visibility; the spoken answer overlaps this hold.")] private float unanimousHold = 1.2f;
        private float wheelLeadIn = 1f;
        private float spinSeconds = 7f;
        [SerializeField, Range(.3f, 2f), Tooltip("Minimum winner visibility; the result remains visible while its answer is spoken.")] private float resultHoldSeconds = .9f;

        [Header("Reading budget and synth ceiling")]
        [SerializeField, Min(.5f)] private float minReadingSeconds = 3f;
        [SerializeField, Min(1f)] private float charsPerSecond = 12f;
        [SerializeField, Min(1f)] private float maxReadingSeconds = 14f;

        [Header("Requests")]
        [SerializeField, Min(0f), Tooltip("Minimum seconds between start requests from one client.")] private float startCooldown = .3f;
        [SerializeField, Min(0f), Tooltip("Minimum seconds between snapshot requests from one client.")] private float snapshotCooldown = .25f;

        private readonly DialogueSessionRegistry registry = new DialogueSessionRegistry();
        private readonly GroupCheckpointStore checkpoints = new GroupCheckpointStore();
        private readonly Dictionary<int, GroupRun> groups = new Dictionary<int, GroupRun>();
        private readonly Dictionary<string, HashSet<string>> flagSets = new Dictionary<string, HashSet<string>>();
        private readonly Dictionary<ulong, double> lastStart = new Dictionary<ulong, double>();
        private readonly Dictionary<ulong, double> lastSnapshotRequest = new Dictionary<ulong, double>();
        private readonly List<GroupRun> scratch = new List<GroupRun>();
        private IVoteRandom random = new SystemVoteRandom();
        private readonly System.Random botRandom = new System.Random(Environment.TickCount);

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
        /// <summary>Laboratory/test seam: fake voters on the server. Empty (and invisible) in production.</summary>
        public SimulatedParticipants Simulated { get; } = new SimulatedParticipants();
        /// <summary>Test seam: replace the generator with a deterministic one.</summary>
        public void UseRandom(IVoteRandom value) { random = value ?? new SystemVoteRandom(); }
        /// <summary>
        /// Tuning/test seam: sets every Group phase duration in server seconds. Values are clamped to sane minimums
        /// but not to the inspector ranges, so tests can run a whole dialogue in a fraction of a second.
        /// </summary>
        public void UseTimings(float line, float unanimous, float wheelLeadInSeconds, float spin, float resultHold, float minReading, float maxReading)
        {
            minLineSeconds = Mathf.Max(0f, line); unanimousHold = Mathf.Max(0f, unanimous); wheelLeadIn = Mathf.Max(0f, wheelLeadInSeconds);
            spinSeconds = Mathf.Max(.05f, spin); resultHoldSeconds = Mathf.Max(0f, resultHold);
            minReadingSeconds = Mathf.Max(0f, minReading); maxReadingSeconds = Mathf.Max(minReadingSeconds, maxReading);
        }

        private sealed class GroupRun
        {
            public readonly Dictionary<ulong, int> TestIntellectTiers = new Dictionary<ulong, int>();
            public GroupDialogueMachine Machine;
            public string SourceId, SourceSpeaker;
            public DialogueSource Source;
            public DialogueMode Mode;
            public int Version;
            public double Deadline, WheelAssemblyStart, WheelStart, ResultLineStart, ResultLineEnd;
            public float SectorRevealSeconds;
            public bool WheelSkipped;
            public readonly HashSet<ulong> SkipConfirmations = new HashSet<ulong>();
            public readonly HashSet<ulong> LineSkipVotes = new();
            public string Notice;
            public bool Ended;
            public int BotArmedRevision = -1;
            public readonly List<ulong> BotIds = new List<ulong>();
            public readonly Dictionary<ulong, double> BotVoteAt = new Dictionary<ulong, double>();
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
            // A director destroyed without a clean despawn must not leave input locks behind.
            ReleaseAllLeases();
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
                if (run.Ended || run.Machine.IsFinished) continue;
                string problem = GroupProblem(run);
                if (problem != null) { CancelGroup(run, problem); continue; }
                TickBots(run, now);
                if (run.Ended || run.Machine.IsFinished) continue;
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
        public void RequestWheelSkip(int sessionId, int revision)
        {
            if (IsSpawned) WheelSkipRpc(sessionId, revision);
        }

        public void RequestGroupLineSkip(int sessionId, int revision)
        {
            if (IsSpawned) GroupLineSkipRpc(sessionId, revision);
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
        /// request RPC and callable directly by scenario code (for example the tutorial or the Event Focus adapter).
        /// </summary>
        public bool TryStart(ulong initiator, DialogueSource source, out string refusal)
        {
            refusal = null;
            if (!IsServer || !IsSpawned) { refusal = DialogueTexts.NoDialogue; return false; }
            if (source == null || !source.isActiveAndEnabled) { refusal = DialogueTexts.NoDialogue; return false; }
            var graph = source.Graph;
            if (graph == null) { refusal = DialogueTexts.NoDialogue; return false; }
            var roster = BuildPresence(source);
            var decision = GroupStartCheck.Evaluate(graph.Mode, source.AllowSoloFallback, initiator, roster, source.StartRadius,
                registry.IsPlayerBusy, registry.IsSourceBusy(source.SourceId));
            if (!decision.Allowed) { refusal = decision.Message; return false; }
            bool ok = decision.AsSolo ? StartSolo(initiator, source, graph) : StartGroup(initiator, source, graph, roster);
            if (!ok) refusal = registry.IsSourceBusy(source.SourceId) ? DialogueTexts.SourceBusy : DialogueTexts.NoDialogue;
            return ok;
        }

        /// <summary>Server only. Cancels the running dialogue of one source (Group or Solo). Returns true when one was running.</summary>
        public bool CancelSource(string sourceId, string notice = null)
        {
            if (!IsServer || string.IsNullOrEmpty(sourceId)) return false;
            bool any = false;
            scratch.Clear(); foreach (var run in groups.Values) scratch.Add(run);
            foreach (var run in scratch)
                if (run.SourceId == sourceId && !run.Ended) { CancelGroup(run, notice ?? DialogueTexts.Cancelled); any = true; }
            soloScratch.Clear(); foreach (var run in solos.Values) soloScratch.Add(run);
            foreach (var run in soloScratch)
                if (run.SourceId == sourceId) { EndSolo(run, DialogueEndReason.Cancelled, notice ?? DialogueTexts.Cancelled); any = true; }
            return any;
        }

        /// <summary>Server only. Cancels every running dialogue. Returns how many were cancelled.</summary>
        public int CancelAll(string notice = null)
        {
            if (!IsServer) return 0;
            int before = groups.Count + solos.Count;
            CancelEverything(notice ?? DialogueTexts.Cancelled);
            return before;
        }

        /// <summary>Server only: true while a dialogue of this source runs.</summary>
        public bool IsSourceRunning(string sourceId) => registry.IsSourceBusy(sourceId);

        /// <summary>Explicit story reset: forgets committed answers and dialogue flags of one playthrough.</summary>
        public void ResetPlaythrough(string id)
        {
            checkpoints.Clear(id);
            var doomed = new List<string>();
            foreach (var key in flagSets.Keys) if (key.StartsWith(id + "|", StringComparison.Ordinal)) doomed.Add(key);
            foreach (var key in doomed) flagSets.Remove(key);
        }

        internal sealed class LevelCheckpoint
        {
            internal string Playthrough;
            internal GroupCheckpoint[] Answers;
            internal readonly Dictionary<string, HashSet<string>> Flags = new();
        }

        internal LevelCheckpoint CaptureLevelCheckpoint()
        {
            if (!IsServer) return null;
            var id = playthroughId ?? "";
            var state = new LevelCheckpoint { Playthrough = id, Answers = checkpoints.Capture(id) };
            foreach (var pair in flagSets)
                if (pair.Key.StartsWith(id + "|", StringComparison.Ordinal))
                    state.Flags.Add(pair.Key, new HashSet<string>(pair.Value));
            return state;
        }

        internal void RestoreLevelCheckpoint(LevelCheckpoint state)
        {
            if (!IsServer || state == null) return;
            CancelAll();
            ResetPlaythrough(state.Playthrough);
            foreach (var answer in state.Answers) checkpoints.TryCommit(answer.Copy());
            foreach (var pair in state.Flags) flagSets[pair.Key] = new HashSet<string>(pair.Value);
        }

        // ------------------------------------------------------------------ group sessions

        private bool StartGroup(ulong initiator, DialogueSource source, DialogueGraph graph, List<PlayerPresence> roster)
        {
            var ids = new List<ulong>(roster.Count); foreach (var p in roster) ids.Add(p.ClientId);
            if (!registry.TryReserve(source.SourceId, ids, out int sessionId)) return false;
            var run = new GroupRun { Source = source, SourceId = source.SourceId, SourceSpeaker = source.SpeakerName, Mode = DialogueMode.Group };
            foreach (var p in roster)
            {
                run.Names[p.ClientId] = p.Name;
                if (SimulatedParticipants.IsSimulated(p.ClientId)) run.BotIds.Add(p.ClientId);
            }
            // shortcut: use connection order as test profiles, replace with player stats once tiers are defined.
            var profileOrder = new List<ulong>(ids);
            profileOrder.Sort();
            for (int i = 0; i < profileOrder.Count; i++) run.TestIntellectTiers[profileOrder[i]] = Math.Min(i, 2);
            var src = source;
            run.Machine = new GroupDialogueMachine(sessionId, graph, FlagsFor(source), playthroughId, source.DialogueId, initiator, ids,
                WeightOf, checkpoints, random, effect => RaiseEffect(src, run.SourceId, effect));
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
            var m = run.Machine;
            switch (m.Phase)
            {
                case GroupPhase.Line:
                    run.WheelAssemblyStart = run.WheelStart = run.ResultLineStart = run.ResultLineEnd = 0;
                    run.WheelSkipped = false;
                    run.SectorRevealSeconds = 0f;
                    run.SkipConfirmations.Clear();
                    run.LineSkipVotes.Clear();
                    // Choices have no reading countdown: each participant controls when to confirm.
                    run.Deadline = m.Current.IsTerminal ? now + Math.Max(minLineSeconds, ReadingGroupLine(m.Current, run.SourceSpeaker, run.Source)) : now;
                    break;
                case GroupPhase.Voting: run.Deadline = double.MaxValue; break;
                case GroupPhase.Unanimous:
                    run.ResultLineStart = now;
                    run.ResultLineEnd = now + Math.Max(unanimousHold, AnswerReading(m.Current.Choices[m.Result.ChoiceIndex].Text, m.Current.Choices[m.Result.ChoiceIndex].VoiceTempo));
                    run.Deadline = now + unanimousHold; break;
                case GroupPhase.Wheel:
                    run.WheelAssemblyStart = now + Math.Min(.45, wheelLeadIn * .45);
                    run.SectorRevealSeconds = Math.Min(.65f, wheelLeadIn * .65f);
                    run.WheelStart = run.WheelAssemblyStart + run.SectorRevealSeconds * (m.Result.Wheel.Sectors.Count - 1) + wheelLeadIn;
                    ScheduleWheelResult(run, run.WheelStart + spinSeconds);
                    break;
                case GroupPhase.ChosenLine:
                    if(m.Result.Replayed || run.ResultLineEnd<=0)
                    {
                        var replayed=m.Current.Choices[m.Result.ChoiceIndex];
                        run.ResultLineStart=now;run.ResultLineEnd=now+AnswerReading(replayed.Text,replayed.VoiceTempo);
                    }
                    run.Deadline = Math.Max(now, run.ResultLineEnd);
                    break;
            }
        }

        private void ScheduleWheelResult(GroupRun run, double start)
        {
            var result = run.Machine.Current.Choices[run.Machine.Result.ChoiceIndex];
            run.ResultLineStart = start;
            run.ResultLineEnd = start + Math.Max(resultHoldSeconds, AnswerReading(result.Text, result.VoiceTempo));
            run.Deadline = start + resultHoldSeconds;
        }

        private void CancelGroup(GroupRun run, string notice)
        {
            if (run.Ended) return;
            run.Machine.Cancel();
            FinishGroup(run, DialogueEndReason.Cancelled, notice);
        }

        private void FinishGroup(GroupRun run, DialogueEndReason reason, string notice)
        {
            if (run.Ended) return; // exactly one end per session, whatever path got here first
            run.Ended = true;
            run.Notice = notice ?? "";
            Broadcast(run);
            ReleaseLeases(run); // only leases this run acquired
            registry.Release(run.Machine.SessionId);
            groups.Remove(run.Machine.SessionId);
            // A finished passage forgets its answers; a cancelled one keeps them so nothing is re-rolled.
            if (reason == DialogueEndReason.Completed && run.Source != null) checkpoints.RemoveDialogue(playthroughId, run.Source.DialogueId);
            if (run.Source == null) return;
            var completion = new DialogueCompletion
            {
                SourceId = run.SourceId, DialogueId = run.Source.DialogueId, Mode = DialogueMode.Group, Reason = reason,
                Notice = run.Notice, Participants = HumanParticipants(run.Machine.Participants)
            };
            try { run.Source.RaiseCompleted(completion); }
            catch (Exception e) { Debug.LogException(e, this); }
        }

        private static List<ulong> HumanParticipants(IReadOnlyList<ulong> all)
        {
            var list = new List<ulong>(all.Count);
            foreach (var id in all) if (!SimulatedParticipants.IsSimulated(id)) list.Add(id);
            return list;
        }

        private void ReleaseLeases(GroupRun run)
        {
            foreach (var lease in run.Leases.Values) lease.Dispose();
            run.Leases.Clear();
        }

        private void ReleaseAllLeases()
        {
            foreach (var run in groups.Values) ReleaseLeases(run);
            foreach (var run in solos.Values) { run.Lease?.Dispose(); run.Lease = null; }
        }

        /// <summary>Why a running Group cannot continue, or null. Checked every server frame.</summary>
        private string GroupProblem(GroupRun run)
        {
            if (run.Source == null || !run.Source.isActiveAndEnabled) return DialogueTexts.SourceLost;
            int humans = 0;
            foreach (var p in run.Machine.Participants) if (!SimulatedParticipants.IsSimulated(p)) humans++;
            // Nobody may join or leave a running Group: a new member cannot slip into a vote and a missing one cannot be skipped.
            if (NetworkManager.ConnectedClientsIds.Count != humans) return DialogueTexts.RosterChanged;
            foreach (var p in run.Machine.Participants)
            {
                if (SimulatedParticipants.IsSimulated(p)) continue;
                if (!NetworkManager.ConnectedClients.ContainsKey(p)) return DialogueTexts.RosterChanged;
            }
            foreach (var p in run.Machine.Participants)
            {
                if (SimulatedParticipants.IsSimulated(p)) continue;
                var body = NetworkManager.ConnectedClients[p].PlayerObject;
                if (body == null || !body.IsSpawned) return DialogueTexts.ParticipantLost;
                if (!IsAlive(p, body)) return DialogueTexts.DiedMidTalk(NameIn(run, p));
            }
            return null;
        }

        /// <summary>Built-in death check plus the optional project hook.</summary>
        private static bool IsAlive(ulong clientId, NetworkObject body)
            => DialogueDeath.IsAlive(body) && (AliveCheck == null || AliveCheck(clientId));

        private double ReadingGroupLine(DialogueNode node, string sourceSpeaker, DialogueSource source)
        {
            string speaker = string.IsNullOrEmpty(node.Speaker) ? sourceSpeaker : node.Speaker;
            var profile = source ? source.VoiceFor(speaker) : null;
            if (!node.HasIntellectLines) return SpokenReading(node.Text, speaker, node.VoiceTempo, profile);
            return Math.Max(SpokenReading(node.LineForIntellect(0), speaker, node.VoiceTempo, profile),
                Math.Max(SpokenReading(node.LineForIntellect(1), speaker, node.VoiceTempo, profile),
                    SpokenReading(node.LineForIntellect(2), speaker, node.VoiceTempo, profile)));
        }

        private float AnswerReading(string text, float tempo)
            => DialogueVoiceTimeline.ReadingSeconds(text, "Watcher", tempo,
                DialogueTiming.ReadingSeconds(text, Mathf.Min(minReadingSeconds, 1.2f), charsPerSecond, maxReadingSeconds), maxReadingSeconds);

        private float SpokenReading(string text, string speaker, float tempo, DialogueVoiceProfile profile = null)
            => DialogueVoiceTimeline.ReadingSeconds(text, speaker, tempo, Reading(text), maxReadingSeconds, profile);

        private static GroupSnapshot SnapshotForParticipant(GroupRun run, GroupSnapshot snapshot, ulong clientId)
        {
            if (run.Machine.Current?.HasIntellectLines == true)
                snapshot.Line = run.Machine.Current.LineForIntellect(run.TestIntellectTiers[clientId]);
            if (run.Machine.Round is { IsClosed: false })
            {
                // NGO can deliver host RPCs synchronously. Each recipient gets its own array.
                snapshot.Voters = (VoterMsg[])snapshot.Voters.Clone();
                for (int i = 0; i < snapshot.Voters.Length; i++)
                    if (snapshot.Voters[i].ClientId != clientId)
                        snapshot.Voters[i].Pick = -1;
            }
            return snapshot;
        }

        private GroupSnapshot Snapshot(GroupRun run)
        {
            var m = run.Machine;
            var s = new GroupSnapshot
            {
                SessionId = m.SessionId, Version = ++run.Version, Revision = m.Revision, Phase = (byte)m.Phase, SourceId = run.SourceId,
                NodeId = m.Current != null ? m.Current.Id : "", Line = m.Current != null ? m.Current.Text : "", Notice = run.Notice ?? "",
                NodeSpeaker = m.Current != null && !string.IsNullOrEmpty(m.Current.Speaker) ? m.Current.Speaker : run.SourceSpeaker,
                VoiceTempo = m.Current?.VoiceTempo ?? 0f,
                InitiatorId = m.Initiator, ChosenIndex = -1, WheelStart = run.WheelStart, SpinSeconds = spinSeconds, HoldSeconds = resultHoldSeconds,
                // Never null, even for a local (host) delivery that skips serialization.
                Choices = Array.Empty<ChoiceMsg>(), Voters = Array.Empty<VoterMsg>(), Sectors = Array.Empty<SectorMsg>(), ResultSpeakerName = "",
                WheelAssemblyStart = run.WheelAssemblyStart, SectorRevealSeconds = run.SectorRevealSeconds, WheelSkipped = run.WheelSkipped,
                ResultLineStart = run.ResultLineStart, ResultLineEnd = run.ResultLineEnd, LineSkipVotes = run.LineSkipVotes.Count,
                PhaseEnd = m.Phase == GroupPhase.Line && m.Current != null && !m.Current.IsTerminal ? 0.0
                    : run.Deadline < double.MaxValue / 2 && !m.IsFinished ? run.Deadline : 0.0
            };
            if (m.Current != null)
            {
                s.Choices = new ChoiceMsg[m.Current.Choices.Count];
                for (int i = 0; i < s.Choices.Length; i++) s.Choices[i] = new ChoiceMsg { Id = m.Current.Choices[i].Id, Text = m.Current.Choices[i].Text, VoiceTempo = m.Current.Choices[i].VoiceTempo };
            }
            if (m.Round != null)
            {
                s.Voters = new VoterMsg[m.Round.VoterCount];
                for (int i = 0; i < s.Voters.Length; i++)
                {
                    var v = m.Round.VoterAt(i);
                    s.Voters[i] = new VoterMsg
                    {
                        ClientId = v.ClientId, Name = NameIn(run, v.ClientId), Weight = v.Weight, Pick = m.Round.PickOfVoter(i),
                        Confirmed = m.Round.HasVoted(i), SkipConfirmed = run.SkipConfirmations.Contains(v.ClientId)
                    };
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

        private static string NameIn(GroupRun run, ulong id) => run.Names.TryGetValue(id, out var name) ? name : "Player " + (id + 1);

        private void Broadcast(GroupRun run)
        {
            // During despawn the RPC channel may already be gone; a lost final snapshot is cleaned up by ClientReset.
            if (!IsSpawned) return;
            var targets = Connected(run.Machine.Participants);
            if (targets.Length == 0) return;
            try
            {
                var snapshot = Snapshot(run);
                if (run.Machine.Round is { IsClosed: false } || run.Machine.Current?.HasIntellectLines == true)
                {
                    foreach (var id in targets)
                        GroupSnapshotRpc(SnapshotForParticipant(run, snapshot, id), RpcTarget.Single(id, RpcTargetUse.Temp));
                }
                else GroupSnapshotRpc(snapshot, RpcTarget.Group(targets, RpcTargetUse.Temp));
            }
            catch (Exception e) { Debug.LogWarning("[DarkFantasy] Dialogue snapshot not delivered: " + e.Message, this); }
        }

        private ulong[] Connected(IReadOnlyList<ulong> ids)
        {
            var list = new List<ulong>(ids.Count);
            foreach (var id in ids) if (!SimulatedParticipants.IsSimulated(id) && NetworkManager.ConnectedClients.ContainsKey(id)) list.Add(id);
            return list.ToArray();
        }

        // ------------------------------------------------------------------ simulated voters (lab/test seam)

        private void TickBots(GroupRun run, double now)
        {
            if (run.BotIds.Count == 0) return;
            var m = run.Machine;
            if (m.Phase != GroupPhase.Voting || m.Round == null) { run.BotArmedRevision = -1; return; }
            var round = m.Round;
            if (run.BotArmedRevision != round.Revision)
            {
                run.BotArmedRevision = round.Revision; run.BotVoteAt.Clear();
                float low = Mathf.Max(0f, Simulated.MinDelay), high = Mathf.Max(low, Simulated.MaxDelay);
                foreach (var id in run.BotIds) run.BotVoteAt[id] = now + low + (high - low) * (float)botRandom.NextDouble();
            }
            int humanPick = -1;
            for (int i = 0; i < round.VoterCount && humanPick < 0; i++)
                if (!SimulatedParticipants.IsSimulated(round.VoterAt(i).ClientId)) humanPick = round.PickOfVoter(i);
            bool changed = false; var before = m.Phase;
            for (int b = 0; b < run.BotIds.Count && m.Phase == GroupPhase.Voting; b++)
            {
                ulong id = run.BotIds[b];
                if (!run.BotVoteAt.TryGetValue(id, out var due) || now < due) continue;
                int voter = round.VoterIndex(id);
                if (voter < 0 || round.HasVoted(voter)) continue;
                int pick = Simulated.Pick(SimulatedParticipants.IndexOf(id), round.ChoiceCount, humanPick, botRandom);
                if (pick < 0) continue; // a "follow the human" bot keeps waiting for a human vote
                if (m.Vote(id, m.SessionId, m.Current.Id, round.Revision, round.ChoiceId(pick)) == DialogueVoteStatus.Accepted) changed = true;
            }
            if (!changed) return;
            if (m.Phase != before) AfterPhaseChange(run, now); else Broadcast(run);
        }

        // ------------------------------------------------------------------ shared helpers

        private void OnClientGone(ulong clientId)
        {
            scratch.Clear(); foreach (var run in groups.Values) scratch.Add(run);
            foreach (var run in scratch)
                if (!run.Ended && run.Machine.IsParticipant(clientId)) CancelGroup(run, DialogueTexts.RosterChanged);
            DropSoloOf(clientId);
            lastStart.Remove(clientId); lastSnapshotRequest.Remove(clientId);
        }

        private void CancelEverything(string notice)
        {
            scratch.Clear(); foreach (var run in groups.Values) scratch.Add(run);
            foreach (var run in scratch) if (!run.Ended) CancelGroup(run, notice);
            CancelAllSolos();
        }

        private float Reading(string text) => DialogueTiming.ReadingSeconds(text, minReadingSeconds, charsPerSecond, maxReadingSeconds);

        private HashSet<string> FlagsFor(DialogueSource source)
        {
            string key = playthroughId + "|" + source.DialogueId;
            if (!flagSets.TryGetValue(key, out var set)) flagSets[key] = set = new HashSet<string>();
            return set;
        }

        private void RaiseEffect(DialogueSource source, string sourceId, DialogueEffect effect)
        {
            // A failing listener must not stop the state machine: the effect is already marked as applied.
            try { if (source != null) source.RaiseEffect(effect); }
            catch (Exception e) { Debug.LogException(e, this); }
            try { EffectApplied?.Invoke(sourceId, effect); }
            catch (Exception e) { Debug.LogException(e, this); }
        }

        /// <summary>Read once per participant when a round opens. Only an equipped amulet counts; see CharismaRule.</summary>
        private int WeightOf(ulong clientId)
        {
            if (SimulatedParticipants.IsSimulated(clientId)) return Simulated.WeightOf(clientId);
            if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out var client) || client.PlayerObject == null) return CharismaRule.NormalWeight;
            var equipment = client.PlayerObject.GetComponent<NetworkEquipment>();
            return equipment != null && equipment.Ready ? CharismaRule.VoteWeight(equipment.Snapshot) : CharismaRule.NormalWeight;
        }

        private static string NameOfClient(ulong id) => SimulatedParticipants.IsSimulated(id) ? SimulatedParticipants.NameOf(id) : DialogueNames.Of(id);

        private List<PlayerPresence> BuildPresence(DialogueSource source)
        {
            var ids = new List<ulong>(NetworkManager.ConnectedClientsIds); ids.Sort();
            var list = new List<PlayerPresence>(ids.Count + Simulated.Count);
            foreach (var id in ids)
            {
                var body = NetworkManager.ConnectedClients.TryGetValue(id, out var client) ? client.PlayerObject : null;
                bool has = body != null && body.IsSpawned;
                list.Add(new PlayerPresence
                {
                    ClientId = id, Name = NameOfClient(id), HasBody = has, Alive = !has || IsAlive(id, body),
                    Distance = has ? Vector3.Distance(source.CenterPosition, body.transform.position) : float.PositiveInfinity
                });
            }
            // Simulated voters are always present, alive and at the center of the dialogue.
            for (int i = 0; i < Simulated.Count; i++)
            {
                ulong id = SimulatedParticipants.IdOf(i);
                list.Add(new PlayerPresence { ClientId = id, Name = SimulatedParticipants.NameOf(id), HasBody = true, Alive = true, Distance = 0f });
            }
            return list;
        }

        private IDisposable AcquireLease(ulong clientId)
        {
            if (SimulatedParticipants.IsSimulated(clientId)) return null;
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
            // Only the transport-verified sender id is ever passed to the machine, never an id from the payload.
            if (NetworkManager.ConnectedClients.ContainsKey(sender) && groups.TryGetValue(sessionId, out var run) && !run.Ended && !run.Machine.IsFinished)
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
        private void GroupLineSkipRpc(int sessionId, int revision, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            if (!groups.TryGetValue(sessionId, out var run) || run.Ended || !run.Machine.IsParticipant(sender)
                || !NetworkManager.ConnectedClients.ContainsKey(sender)) return;

            var machine = run.Machine;
            double now = NetworkManager.ServerTime.Time;
            bool closing = machine.Phase == GroupPhase.Line && machine.Current.IsTerminal;
            bool speaking = machine.Phase == GroupPhase.ChosenLine || machine.Phase == GroupPhase.Unanimous
                || machine.Phase == GroupPhase.Wheel && now >= run.ResultLineStart;
            if (!closing && !speaking) return;
            // The result banner and ChosenLine are two phases of the same spoken answer.
            bool precedingResult = machine.Phase == GroupPhase.ChosenLine && !machine.Result.Replayed
                && revision == machine.Revision - 1;
            if (revision != machine.Revision && !precedingResult) return;
            if (!run.LineSkipVotes.Add(sender)) return;
            int humans = machine.Participants.Count - run.BotIds.Count;
            if (run.LineSkipVotes.Count <= humans / 2)
            {
                Broadcast(run);
                return;
            }

            if (speaking) run.ResultLineEnd = now;
            run.Deadline = now;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void WheelSkipRpc(int sessionId, int revision, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            if (!NetworkManager.ConnectedClients.ContainsKey(sender) || !groups.TryGetValue(sessionId, out var run)
                || run.Ended || run.Machine.Phase != GroupPhase.Wheel || run.Machine.Revision != revision
                || !run.Machine.IsParticipant(sender))
                return;

            double now = NetworkManager.ServerTime.Time;
            if (now >= run.ResultLineStart || !run.SkipConfirmations.Add(sender)) return;
            // Laboratory bots have no input device and never count towards the skip quorum.
            if (run.SkipConfirmations.Count == run.Machine.Participants.Count - run.BotIds.Count)
            {
                run.WheelSkipped = true;
                ScheduleWheelResult(run, now);
            }
            Broadcast(run);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void CancelRpc(int sessionId, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            if (groups.TryGetValue(sessionId, out var run) && !run.Ended && !run.Machine.IsFinished && run.Machine.IsParticipant(sender))
            { CancelGroup(run, DialogueTexts.CancelledBy(NameIn(run, sender))); return; }
            if (solos.TryGetValue(sessionId, out var solo) && solo.Player == sender) CancelSolo(solo, DialogueTexts.Cancelled);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestSnapshotRpc(RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            double now = Time.unscaledTimeAsDouble;
            if (lastSnapshotRequest.TryGetValue(sender, out var last) && now - last < snapshotCooldown) return;
            lastSnapshotRequest[sender] = now;
            foreach (var run in groups.Values)
                if (!run.Ended && run.Machine.IsParticipant(sender)) GroupSnapshotRpc(SnapshotForParticipant(run, Snapshot(run), sender), RpcTarget.Single(sender, RpcTargetUse.Temp));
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
