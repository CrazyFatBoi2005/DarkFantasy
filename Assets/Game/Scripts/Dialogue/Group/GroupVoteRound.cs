using System;
using System.Collections.Generic;

namespace DarkFantasy.Dialogue
{
    public enum DialogueVoteStatus : byte { Accepted, UnknownChoice, NotParticipant, Duplicate, StaleSession, StaleNode, StaleRevision, Closed }
    public enum VoteOutcome : byte { Pending, Unanimous, Disagreement }

    /// <summary>One participant with the vote weight frozen when the node opened (spec 7: weights are a snapshot).</summary>
    public readonly struct Voter
    {
        public readonly ulong ClientId;
        public readonly int Weight;
        public Voter(ulong clientId, int weight) { ClientId = clientId; Weight = weight; }
    }

    /// <summary>
    /// A single voting round for one choice node. Each participant owns exactly one record carrying a weight, so
    /// a heavier vote is never "two confirmations". The round only stores and classifies; the machine decides.
    /// </summary>
    public sealed class VoteRound
    {
        private readonly Voter[] voters;
        private readonly string[] choiceIds;
        private readonly int[] picks;
        public int SessionId { get; }
        public string NodeId { get; }
        public int Revision { get; }
        public int VotedCount { get; private set; }
        public int TotalWeight { get; }
        public bool IsClosed { get; private set; }
        public int VoterCount => voters.Length;
        public int ChoiceCount => choiceIds.Length;
        public bool Complete => VotedCount == voters.Length;

        public VoteRound(int sessionId, string nodeId, int revision, IReadOnlyList<Voter> voters, IReadOnlyList<string> choiceIds)
        {
            if (voters == null || voters.Count == 0) throw new ArgumentException("A round needs voters.");
            if (choiceIds == null || choiceIds.Count == 0) throw new ArgumentException("A round needs choices.");
            SessionId = sessionId; NodeId = nodeId; Revision = revision;
            this.voters = new Voter[voters.Count]; picks = new int[voters.Count];
            var seen = new HashSet<ulong>();
            for (int i = 0; i < this.voters.Length; i++)
            {
                if (voters[i].Weight < 1) throw new ArgumentException("Vote weight must be positive.");
                if (!seen.Add(voters[i].ClientId)) throw new ArgumentException("Duplicate participant.");
                this.voters[i] = voters[i]; picks[i] = -1; TotalWeight += voters[i].Weight;
            }
            this.choiceIds = new string[choiceIds.Count];
            for (int i = 0; i < this.choiceIds.Length; i++) this.choiceIds[i] = choiceIds[i];
        }

        public Voter VoterAt(int index) => voters[index];
        public string ChoiceId(int index) => choiceIds[index];
        public int PickOfVoter(int voterIndex) => picks[voterIndex];
        public bool HasVoted(int voterIndex) => picks[voterIndex] >= 0;
        public int VoterIndex(ulong clientId)
        { for (int i = 0; i < voters.Length; i++) if (voters[i].ClientId == clientId) return i; return -1; }
        public int ChoiceIndex(string choiceId)
        { if (choiceId == null) return -1; for (int i = 0; i < choiceIds.Length; i++) if (choiceIds[i] == choiceId) return i; return -1; }

        /// <summary>Sum of the vote weights cast for a choice. A choice nobody picked weighs 0 and can never win.</summary>
        public int ChoiceWeight(int choiceIndex)
        {
            int sum = 0;
            for (int i = 0; i < voters.Length; i++) if (picks[i] == choiceIndex) sum += voters[i].Weight;
            return sum;
        }
        public int ChoiceVoteCount(int choiceIndex)
        {
            int count = 0;
            for (int i = 0; i < voters.Length; i++) if (picks[i] == choiceIndex) count++;
            return count;
        }

        /// <summary>
        /// Rejections never change state. Staleness is checked before membership so a leftover message from a
        /// previous session cannot probe the current roster.
        /// </summary>
        public DialogueVoteStatus TryVote(ulong clientId, int sessionId, string nodeId, int revision, string choiceId)
        {
            if (IsClosed) return DialogueVoteStatus.Closed;
            if (sessionId != SessionId) return DialogueVoteStatus.StaleSession;
            if (nodeId != NodeId) return DialogueVoteStatus.StaleNode;
            if (revision != Revision) return DialogueVoteStatus.StaleRevision;
            int voter = VoterIndex(clientId);
            if (voter < 0) return DialogueVoteStatus.NotParticipant;
            int choice = ChoiceIndex(choiceId);
            if (choice < 0) return DialogueVoteStatus.UnknownChoice;
            if (picks[voter] >= 0) return DialogueVoteStatus.Duplicate;
            picks[voter] = choice; VotedCount++;
            return DialogueVoteStatus.Accepted;
        }

        /// <summary>Unanimity is by choice, never by weight: a Charisma holder cannot create disagreement or consensus.</summary>
        public VoteOutcome Classify()
        {
            if (!Complete) return VoteOutcome.Pending;
            for (int i = 1; i < picks.Length; i++) if (picks[i] != picks[0]) return VoteOutcome.Disagreement;
            return VoteOutcome.Unanimous;
        }

        internal void Close() { IsClosed = true; }
    }
}
