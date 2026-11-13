using System;
using System.Collections.Generic;

namespace DarkFantasy.Hints
{
    /// <summary>
    /// Engine-free scheduler and state machine of all hint runs. The server director owns one; the unit tests drive it directly.
    ///
    /// Rules (all covered by tests):
    /// - One accepted trigger makes one run with a fresh run id. A second trigger for the same encounter and the same
    ///   listener while a run is queued or active is refused. After the taught action was reported for a listener the
    ///   encounter is suppressed for that listener until <see cref="ResetEncounter"/> / <see cref="ResetAll"/>.
    /// - A player never has two speeches at once. Waiting runs are ordered by priority (high first) and then by trigger order.
    ///   A waiting run starts only when it is first in line for ALL of its listeners. A running speech is never interrupted.
    ///   Before it starts, relevance is checked again (listeners still connected, task not already done, not expired, optional hook).
    /// - Skip votes: personal - the recipient alone; team - all listeners fixed at start. Votes are accepted only in Perched and
    ///   Speaking, only from listeners, only for the current run id. A missing vote never blocks natural completion.
    /// - The end reason is decided once; the run then leaves (or disappears at once if cancelled).
    /// </summary>
    public sealed class HintRunManager
    {
        private readonly Dictionary<string, HintEncounterDef> defs = new Dictionary<string, HintEncounterDef>();
        private readonly List<HintRun> runs = new List<HintRun>();
        private readonly Dictionary<uint, HintRun> byId = new Dictionary<uint, HintRun>();
        private readonly Dictionary<ulong, HintRun> activeByClient = new Dictionary<ulong, HintRun>();
        private readonly HashSet<(string, ulong)> tasksDone = new HashSet<(string, ulong)>();
        private readonly Func<ulong, bool> isConnected;
        private readonly Stack<List<HintRun>> snapshotPool = new Stack<List<HintRun>>();
        private uint nextRunId = 1;
        private long sequence;

        /// <summary>Optional extra relevance check made right before a queued run starts. Return false to drop it as Cancelled.</summary>
        public Func<HintRun, bool> Relevance;
        public double Now { get; private set; }

        /// <summary>Slot acquired: the run left the queue and begins Arriving.</summary>
        public event Action<HintRun> RunStarted;
        /// <summary>The run entered Perched, Speaking or Leaving.</summary>
        public event Action<HintRun> PhaseChanged;
        /// <summary>Skip vote count changed.</summary>
        public event Action<HintRun> VotesChanged;
        /// <summary>The end reason is decided. Subtitles, focus and the speech slot of the run are over.</summary>
        public event Action<HintRun> RunEnded;
        /// <summary>The run is gone for good (raven left or run was cancelled). Visual remains must be removed now.</summary>
        public event Action<HintRun> RunFinished;
        /// <summary>The taught action was reported for the first time for this encounter and client.</summary>
        public event Action<string, ulong> TaskDone;
        /// <summary>A listener left a run that continues for the others (disconnect or cancel for that player).</summary>
        public event Action<HintRun, ulong> ListenerRemoved;

        public HintRunManager(Func<ulong, bool> isConnected = null) { this.isConnected = isConnected ?? (_ => true); }

        public IReadOnlyList<HintRun> Runs => runs;
        public int QueuedCount { get { int n = 0; foreach (var r in runs) if (r.State == HintRunState.Queued) n++; return n; } }

        public void Register(HintEncounterDef def)
        {
            if (def == null || !HintIds.IsValid(def.Id)) throw new ArgumentException("Encounter id is missing or too long.");
            defs[def.Id] = def;
        }
        public bool TryGetDef(string id, out HintEncounterDef def) => defs.TryGetValue(id ?? "", out def);
        public HintRun Find(uint runId) => byId.TryGetValue(runId, out var run) ? run : null;
        public HintRun ActiveRunFor(ulong clientId) => activeByClient.TryGetValue(clientId, out var run) ? run : null;
        public bool IsTaskDone(string encounterId, ulong clientId) => tasksDone.Contains((encounterId, clientId));

        /// <summary>True when a non-finished run of the encounter includes the client.</summary>
        public bool HasRun(string encounterId, ulong clientId)
        {
            foreach (var r in runs) if (r.EncounterId == encounterId && r.State != HintRunState.Done && r.HasListener(clientId)) return true;
            return false;
        }

        // ------------------------------------------------------------------ triggering

        /// <summary>
        /// Starts the encounter for the given recipients using its audience: Personal makes one run per recipient, Team one run
        /// for all. Returns how many runs were accepted (0 means the trigger was refused as a duplicate, suppressed or empty).
        /// </summary>
        public int Trigger(string encounterId, IReadOnlyList<ulong> recipients, HintTimings timings, List<HintRun> accepted = null)
        {
            if (!TryGetDef(encounterId, out var def) || recipients == null) return 0;
            if (def.Audience == HintAudience.Personal)
            {
                int count = 0;
                foreach (var c in recipients) count += TriggerFor(encounterId, c, timings, accepted) ? 1 : 0;
                return count;
            }
            var live = new List<ulong>();
            foreach (var c in recipients) if (isConnected(c) && !tasksDone.Contains((encounterId, c)) && !HasRun(encounterId, c) && !live.Contains(c)) live.Add(c);
            // A team run exists once; an overlapping duplicate is refused for everybody.
            foreach (var c in recipients) if (HasRun(encounterId, c)) return 0;
            if (live.Count == 0) return 0;
            var team = Enqueue(def, HintAudience.Team, live, timings);
            accepted?.Add(team);
            return 1;
        }

        /// <summary>Personal run for one player, whatever the encounter audience is.</summary>
        public bool TriggerFor(string encounterId, ulong clientId, HintTimings timings, List<HintRun> accepted = null)
        {
            if (!TryGetDef(encounterId, out var def) || !isConnected(clientId)) return false;
            if (tasksDone.Contains((encounterId, clientId)) || HasRun(encounterId, clientId)) return false;
            var run = Enqueue(def, HintAudience.Personal, new[] { clientId }, timings);
            accepted?.Add(run);
            return true;
        }

        private HintRun Enqueue(HintEncounterDef def, HintAudience audience, IReadOnlyList<ulong> listeners, HintTimings timings)
        {
            var run = new HintRun(nextRunId++, def, audience, listeners, timings) { QueuedAt = Now, Sequence = sequence++ };
            runs.Add(run); byId[run.RunId] = run;
            TryStartQueued();
            return run;
        }

        // ------------------------------------------------------------------ scenario inputs

        /// <summary>Cancels every queued or running run of the encounter (all listeners).</summary>
        public int Cancel(string encounterId)
        {
            int n = 0;
            foreach (var run in Snapshot()) if (run.EncounterId == encounterId && run.State != HintRunState.Done) { Abort(run); n++; }
            TryStartQueued();
            return n;
        }

        /// <summary>
        /// Cancels the hint for one player. A personal run of that player is cancelled; a team run continues for the others
        /// and only loses that listener (the raven of that player must vanish: see <see cref="ListenerRemoved"/>).
        /// </summary>
        public int CancelFor(string encounterId, ulong clientId)
        {
            int n = 0;
            foreach (var run in Snapshot())
            {
                if (run.EncounterId != encounterId || run.State == HintRunState.Done || !run.HasListener(clientId)) continue;
                RemoveListenerFrom(run, clientId); n++;
            }
            TryStartQueued();
            return n;
        }

        /// <summary>A client disconnected. It is removed from every run it listens to (decision: roster fixed at start, leavers removed).</summary>
        public void ClientDisconnected(ulong clientId)
        {
            foreach (var run in Snapshot()) if (run.State != HintRunState.Done && run.HasListener(clientId)) RemoveListenerFrom(run, clientId);
            TryStartQueued();
        }

        private void RemoveListenerFrom(HintRun run, ulong clientId)
        {
            if (run.Audience == HintAudience.Personal || run.ListenerCount <= 1) { Abort(run); return; }
            run.RemoveListener(clientId);
            if (activeByClient.TryGetValue(clientId, out var held) && held == run) activeByClient.Remove(clientId);
            ListenerRemoved?.Invoke(run, clientId);
            // The remaining listeners may now be unanimous: their wish to skip stands.
            if (run.CanVote && !run.HasEnded && run.Unanimous()) End(run, HintEndReason.Skipped);
            VotesChanged?.Invoke(run);
        }

        /// <summary>
        /// The taught action was performed by the client. Returns true only for the first report of this encounter and client:
        /// a duplicate packet or a stale repeat changes nothing and returns false. It does not require a running run.
        /// </summary>
        public bool ReportTaskDone(string encounterId, ulong clientId)
        {
            if (string.IsNullOrEmpty(encounterId) || !tasksDone.Add((encounterId, clientId))) return false;
            foreach (var run in Snapshot())
            {
                if (run.EncounterId != encounterId || run.State == HintRunState.Done || !run.HasListener(clientId)) continue;
                run.AddTaskDone(clientId);
                if (run.HasEnded) continue;
                if (run.State == HintRunState.Queued)
                {
                    // Never show a hint for something that was already done. Team: only when every listener has done it.
                    bool stale = run.Audience == HintAudience.Personal || run.AllListenersDoneTask();
                    if (stale) End(run, HintEndReason.TaskDoneEarly);
                }
                else if (run.Def.EndOnTaskDone && (run.Audience == HintAudience.Personal || run.AllListenersDoneTask()))
                    End(run, HintEndReason.TaskDoneEarly);
            }
            TaskDone?.Invoke(encounterId, clientId);
            TryStartQueued();
            return true;
        }

        /// <summary>Records progress restored from outside (time return) without events or ending runs.</summary>
        public void SetTaskDone(string encounterId, ulong clientId, bool done)
        {
            if (done) tasksDone.Add((encounterId, clientId)); else tasksDone.Remove((encounterId, clientId));
        }

        public void ResetEncounter(string encounterId)
        {
            tasksDone.RemoveWhere(k => k.Item1 == encounterId);
        }

        /// <summary>Cancels every queued or running run but keeps the suppression state (scene unload, shutdown).</summary>
        public void CancelAll()
        {
            foreach (var run in Snapshot()) Abort(run);
        }

        public IEnumerable<string> EncounterIds => defs.Keys;

        /// <summary>Forgets all suppression state and cancels all runs. Used when progress is restored.</summary>
        public void ResetAll()
        {
            foreach (var run in Snapshot()) Abort(run);
            tasksDone.Clear();
        }

        // ------------------------------------------------------------------ skip votes

        public HintVoteResult Vote(uint runId, ulong clientId)
        {
            var run = Find(runId);
            if (run == null || run.State == HintRunState.Done) return HintVoteResult.UnknownRun;
            if (!run.HasListener(clientId)) return HintVoteResult.NotListener;
            if (!run.CanVote || run.HasEnded) return HintVoteResult.WrongState;
            if (!run.AddVote(clientId)) return HintVoteResult.Duplicate;
            VotesChanged?.Invoke(run);
            if (run.Unanimous()) { End(run, HintEndReason.Skipped); return HintVoteResult.AcceptedAndSkipped; }
            return HintVoteResult.Accepted;
        }

        // ------------------------------------------------------------------ time

        public void Tick(double deltaSeconds)
        {
            if (deltaSeconds < 0 || double.IsNaN(deltaSeconds) || double.IsInfinity(deltaSeconds)) return;
            Now += deltaSeconds;
            if (runs.Count == 0) return; // steady state: nothing to do and nothing allocated
            // Handlers may cancel or trigger runs while we iterate, so iterate a pooled copy (re-entrancy safe).
            var copy = snapshotPool.Count > 0 ? snapshotPool.Pop() : new List<HintRun>();
            copy.AddRange(runs);
            foreach (var run in copy)
            {
                if (run.State == HintRunState.Done) continue;
                if (run.State == HintRunState.Queued)
                {
                    if (Now - run.QueuedAt > run.Def.MaxQueueSeconds) End(run, HintEndReason.Cancelled);
                    continue;
                }
                run.ElapsedInState += deltaSeconds;
                Advance(run);
            }
            copy.Clear(); snapshotPool.Push(copy);
            TryStartQueued();
        }

        private void Advance(HintRun run)
        {
            // A large step may cross several phases; leftover time carries over.
            for (int guard = 0; guard < 8 && run.State != HintRunState.Done; guard++)
            {
                float duration = run.DurationOf(run.State);
                if (run.ElapsedInState < duration) return;
                double leftover = run.ElapsedInState - duration;
                switch (run.State)
                {
                    case HintRunState.Arriving: Enter(run, HintRunState.Perched, leftover); break;
                    case HintRunState.Perched: Enter(run, HintRunState.Speaking, leftover); break;
                    case HintRunState.Speaking: End(run, HintEndReason.Completed); run.ElapsedInState = leftover; break;
                    case HintRunState.Leaving: Finish(run); return;
                }
                if (run.HasEnded && run.State != HintRunState.Leaving) return;
            }
        }

        private void Enter(HintRun run, HintRunState state, double leftover = 0)
        {
            run.State = state; run.ElapsedInState = leftover;
            PhaseChanged?.Invoke(run);
        }

        /// <summary>
        /// Cancels a run no matter where it is. A run whose reason was already decided and whose raven is still leaving cannot end twice
        /// (the reason stays), but it is removed at once, so it no longer blocks a new trigger or holds the player's speech slot.
        /// </summary>
        private void Abort(HintRun run)
        {
            if (run.State == HintRunState.Done) return;
            if (!run.HasEnded) End(run, HintEndReason.Cancelled);
            else Finish(run);
        }

        private void End(HintRun run, HintEndReason reason)
        {
            if (run.HasEnded || run.State == HintRunState.Done) return;
            run.HasEnded = true; run.EndReason = reason;
            bool wasQueued = run.State == HintRunState.Queued;
            if (wasQueued || reason == HintEndReason.Cancelled)
            {
                RunEnded?.Invoke(run);
                Finish(run);
                return;
            }
            Enter(run, HintRunState.Leaving);
            RunEnded?.Invoke(run);
        }

        private void Finish(HintRun run)
        {
            if (run.State == HintRunState.Done && !runs.Contains(run)) return;
            run.State = HintRunState.Done;
            foreach (var l in new List<ulong>(activeByClient.Keys)) if (activeByClient[l] == run) activeByClient.Remove(l);
            runs.Remove(run);
            RunFinished?.Invoke(run);
        }

        // ------------------------------------------------------------------ queue

        private List<HintRun> Snapshot() => new List<HintRun>(runs);

        private void TryStartQueued()
        {
            List<HintRun> waiting = null;
            foreach (var r in runs) if (r.State == HintRunState.Queued && !r.HasEnded) (waiting ?? (waiting = new List<HintRun>())).Add(r);
            if (waiting == null) return;
            waiting.Sort((a, b) => a.Def.Priority != b.Def.Priority ? b.Def.Priority.CompareTo(a.Def.Priority) : a.Sequence.CompareTo(b.Sequence));
            var reserved = new HashSet<ulong>();
            foreach (var run in waiting)
            {
                // Relevance is checked again right before the start, never only at trigger time.
                for (int i = run.ListenerCount - 1; i >= 0; i--)
                {
                    ulong c = run.Listeners[i];
                    if (!isConnected(c)) run.RemoveListener(c);
                }
                if (run.ListenerCount == 0 || StaleForAll(run) || (Relevance != null && !Relevance(run)))
                {
                    End(run, StaleForAll(run) ? HintEndReason.TaskDoneEarly : HintEndReason.Cancelled);
                    continue;
                }
                bool free = true;
                foreach (var c in run.Listeners) if (activeByClient.ContainsKey(c) || reserved.Contains(c)) { free = false; break; }
                if (!free) { foreach (var c in run.Listeners) reserved.Add(c); continue; }
                foreach (var c in run.Listeners) activeByClient[c] = run;
                run.State = HintRunState.Arriving; run.ElapsedInState = 0;
                RunStarted?.Invoke(run);
            }
        }

        private bool StaleForAll(HintRun run)
        {
            if (run.ListenerCount == 0) return false;
            foreach (var c in run.Listeners) if (!tasksDone.Contains((run.EncounterId, c))) return false;
            return true;
        }
    }
}
