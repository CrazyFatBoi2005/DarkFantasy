using System.Collections.Generic;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Unanimous voluntary return: every connected player must say yes. A single "no" rejects the vote and
    /// a missing vote leaves it pending, so in both cases the sortie goes on.
    /// </summary>
    public sealed class VoluntaryReturnVote
    {
        private readonly Dictionary<ulong, bool> votes = new Dictionary<ulong, bool>();
        public VoteStatus Status { get; private set; }
        public int AttemptId { get; private set; }

        public void Open(int attemptId) { votes.Clear(); AttemptId = attemptId; Status = VoteStatus.Pending; }
        public void Reset() { votes.Clear(); Status = VoteStatus.Idle; }

        public bool HasVoted(ulong player) => votes.ContainsKey(player);
        public bool? VoteOf(ulong player) => votes.TryGetValue(player, out bool v) ? v : (bool?)null;

        public int YesCount(IReadOnlyCollection<ulong> connected)
        {
            int n = 0;
            foreach (ulong p in connected) if (votes.TryGetValue(p, out bool yes) && yes) n++;
            return n;
        }

        public VoteStatus Cast(ulong player, bool yes, IReadOnlyCollection<ulong> connected)
        {
            if (Status != VoteStatus.Pending) return Status;
            bool member = false;
            foreach (ulong p in connected) if (p == player) { member = true; break; }
            if (!member) return Status;
            votes[player] = yes;
            return Evaluate(connected);
        }

        /// <summary>Re-checks after the roster changed (a leaver no longer has to confirm).</summary>
        public VoteStatus Evaluate(IReadOnlyCollection<ulong> connected)
        {
            if (Status != VoteStatus.Pending) return Status;
            foreach (ulong p in connected)
                if (votes.TryGetValue(p, out bool yes) && !yes) return Status = VoteStatus.Rejected;
            if (connected.Count > 0 && YesCount(connected) == connected.Count) Status = VoteStatus.Passed;
            return Status;
        }
    }
}
