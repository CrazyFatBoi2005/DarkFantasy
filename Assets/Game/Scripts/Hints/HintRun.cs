using System;
using System.Collections.Generic;

namespace DarkFantasy.Hints
{
    /// <summary>
    /// State of one accepted trigger. A run is created by <see cref="HintRunManager"/>; nothing else changes its state.
    /// The listener list is fixed when the run is created. Only a disconnect or an explicit per-player cancel removes a listener.
    /// </summary>
    public sealed class HintRun
    {
        private readonly List<ulong> listeners = new List<ulong>();
        private readonly HashSet<ulong> votes = new HashSet<ulong>();
        private readonly HashSet<ulong> taskDone = new HashSet<ulong>();
        internal double ElapsedInState;
        internal double QueuedAt;
        internal long Sequence;

        public uint RunId { get; }
        public HintEncounterDef Def { get; }
        public HintAudience Audience { get; }
        public HintTimings Timings { get; }
        public HintRunState State { get; internal set; } = HintRunState.Queued;
        /// <summary>True when the end reason has been decided (the raven may still be leaving).</summary>
        public bool HasEnded { get; internal set; }
        public HintEndReason EndReason { get; internal set; }
        /// <summary>Everyone who was addressed at creation. Kept for the public end notification.</summary>
        public ulong[] InitialRecipients { get; }
        public IReadOnlyList<ulong> Listeners => listeners;
        public string EncounterId => Def.Id;
        public int VoteCount { get { int n = 0; foreach (var l in listeners) if (votes.Contains(l)) n++; return n; } }
        public int ListenerCount => listeners.Count;
        public bool IsActive => State != HintRunState.Queued && State != HintRunState.Done;
        public bool CanVote => State == HintRunState.Perched || State == HintRunState.Speaking;

        internal HintRun(uint runId, HintEncounterDef def, HintAudience audience, IReadOnlyList<ulong> recipients, HintTimings timings)
        {
            RunId = runId; Def = def; Audience = audience; Timings = timings;
            foreach (var r in recipients) if (!listeners.Contains(r)) listeners.Add(r);
            InitialRecipients = listeners.ToArray();
        }

        public bool HasListener(ulong clientId) => listeners.Contains(clientId);
        public bool HasVoted(ulong clientId) => votes.Contains(clientId);
        public bool HasTaskDone(ulong clientId) => taskDone.Contains(clientId);

        internal bool AddVote(ulong clientId) => votes.Add(clientId);
        internal bool AddTaskDone(ulong clientId) => taskDone.Add(clientId);
        internal bool RemoveListener(ulong clientId) { votes.Remove(clientId); return listeners.Remove(clientId); }

        /// <summary>Unanimity of the listeners fixed at start. With no listeners nobody can agree.</summary>
        internal bool Unanimous()
        {
            if (listeners.Count == 0) return false;
            foreach (var l in listeners) if (!votes.Contains(l)) return false;
            return true;
        }

        internal bool AllListenersDoneTask()
        {
            if (listeners.Count == 0) return false;
            foreach (var l in listeners) if (!taskDone.Contains(l)) return false;
            return true;
        }

        public ulong[] TaskDoneList()
        {
            var result = new List<ulong>();
            foreach (var c in InitialRecipients) if (taskDone.Contains(c)) result.Add(c);
            return result.ToArray();
        }

        internal float DurationOf(HintRunState state)
        {
            switch (state)
            {
                case HintRunState.Arriving: return Timings.Arrive;
                case HintRunState.Perched: return Timings.Perch;
                case HintRunState.Speaking: return Timings.Speak;
                case HintRunState.Leaving: return Timings.Leave;
                default: return 0f;
            }
        }
    }
}
