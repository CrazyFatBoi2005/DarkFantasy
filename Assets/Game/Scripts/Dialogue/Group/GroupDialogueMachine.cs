using System;
using System.Collections.Generic;

namespace DarkFantasy.Dialogue
{
    /// <summary>Spec 6 states. StartCheck is the pre-session state; Cancelled and Ended are terminal.</summary>
    public enum GroupPhase : byte { StartCheck, Line, Voting, Unanimous, Wheel, ChosenLine, Ended, Cancelled }

    /// <summary>The committed answer of one node, as shown to everybody.</summary>
    public sealed class GroupChoiceResult
    {
        public string NodeId, ChoiceId;
        public int ChoiceIndex;
        public ulong SpeakerClientId;
        public bool Unanimous, Replayed;
        /// <summary>Null for unanimous and replayed answers: there is nothing to spin.</summary>
        public WheelLayout Wheel;
    }

    /// <summary>Side effect of a committed choice. Delivered to the sink exactly once per (playthrough, dialogue, node).</summary>
    public readonly struct DialogueEffect
    {
        public readonly string DialogueId, NodeId, ChoiceId, EffectId;
        public DialogueEffect(string dialogueId, string nodeId, string choiceId, string effectId)
        { DialogueId = dialogueId; NodeId = nodeId; ChoiceId = choiceId; EffectId = effectId; }
    }

    /// <summary>
    /// Pure, single-threaded Group dialogue state machine. It owns no clocks: the adapter decides how long a phase
    /// is shown and calls the advance methods. Revision changes on every phase/node change, so messages aimed at an
    /// older state are rejected; votes inside one round do not change it, otherwise simultaneous voters would
    /// invalidate each other.
    /// </summary>
    public sealed class GroupDialogueMachine
    {
        private readonly DialogueGraph graph;
        private readonly ISet<string> flags;
        private readonly string playthroughId, dialogueId;
        private readonly List<ulong> participants;
        private readonly Func<ulong, int> weightOf;
        private readonly GroupCheckpointStore store;
        private readonly IVoteRandom random;
        private readonly Action<DialogueEffect> effectSink;
        // The machine keeps its own reference to the committed answer: an explicit store reset in the middle of a
        // session must not make the effect disappear or fire twice.
        private GroupCheckpoint committed;

        public int SessionId { get; }
        public ulong Initiator { get; }
        public GroupPhase Phase { get; private set; } = GroupPhase.StartCheck;
        public int Revision { get; private set; }
        public DialogueNode Current { get; private set; }
        public VoteRound Round { get; private set; }
        public GroupChoiceResult Result { get; private set; }
        public IReadOnlyList<ulong> Participants => participants;
        public bool IsParticipant(ulong clientId) => participants.Contains(clientId);
        public bool IsFinished => Phase == GroupPhase.Ended || Phase == GroupPhase.Cancelled;

        /// <param name="weightOf">Called once per participant when a voting round opens; later changes are ignored by that round.</param>
        public GroupDialogueMachine(int sessionId, DialogueGraph graph, ISet<string> flags, string playthroughId, string dialogueId,
            ulong initiator, IReadOnlyList<ulong> participants, Func<ulong, int> weightOf, GroupCheckpointStore store,
            IVoteRandom random, Action<DialogueEffect> effectSink = null)
        {
            if (graph == null || store == null || random == null || weightOf == null) throw new ArgumentNullException();
            if (participants == null || participants.Count == 0) throw new ArgumentException("A group session needs participants.");
            this.participants = new List<ulong>(participants); this.participants.Sort();
            if (!this.participants.Contains(initiator)) throw new ArgumentException("The initiator must be a participant.");
            if (new HashSet<ulong>(this.participants).Count != this.participants.Count) throw new ArgumentException("Duplicate participant.");
            SessionId = sessionId; Initiator = initiator; this.graph = graph; this.flags = flags ?? new HashSet<string>();
            this.playthroughId = playthroughId; this.dialogueId = dialogueId; this.weightOf = weightOf;
            this.store = store; this.random = random; this.effectSink = effectSink;
        }

        /// <summary>StartCheck -> Line (or Ended if the entry rules match nothing).</summary>
        public bool Begin(string entryPhase = "")
        {
            if (Phase != GroupPhase.StartCheck) return false;
            var node = graph.Entry(entryPhase ?? "", flags);
            if (node == null) { Revision++; Phase = GroupPhase.Ended; return false; }
            Enter(node); return true;
        }

        /// <summary>
        /// Line -> Voting. Weights are read here, once, so equipment changes during the round cannot matter. If this
        /// node was already committed in an earlier attempt it goes straight to the stored answer. A closing line (a node
        /// without choices) has nothing to vote on: the dialogue simply ends, completed, with no round and no wheel.
        /// </summary>
        public bool OpenVoting()
        {
            if (Phase != GroupPhase.Line) return false;
            if (Current.IsTerminal) { Revision++; Phase = GroupPhase.Ended; return true; }
            if (store.TryGet(playthroughId, dialogueId, Current.Id, out var saved))
            {
                int index = IndexOfChoice(saved.ChoiceId);
                if (index >= 0)
                {
                    Revision++;
                    committed = saved;
                    // Unanimity is spoken by whoever started THIS session; a drawn sector keeps its owner while that player is still here.
                    ulong speaker = !saved.Unanimous && participants.Contains(saved.SpeakerClientId) ? saved.SpeakerClientId : Initiator;
                    Result = new GroupChoiceResult
                    {
                        NodeId = Current.Id, ChoiceId = saved.ChoiceId, ChoiceIndex = index, Unanimous = saved.Unanimous, Replayed = true, SpeakerClientId = speaker
                    };
                    Phase = GroupPhase.ChosenLine; return true;
                }
                // The graph changed and the stored answer no longer exists: vote again instead of being stuck with it.
                store.Remove(playthroughId, dialogueId, Current.Id);
            }
            Revision++;
            var voters = new List<Voter>(participants.Count);
            foreach (var id in participants) voters.Add(new Voter(id, Math.Max(1, weightOf(id))));
            var ids = new List<string>(Current.Choices.Count);
            foreach (var c in Current.Choices) ids.Add(c.Id);
            Round = new VoteRound(SessionId, Current.Id, Revision, voters, ids);
            Phase = GroupPhase.Voting; return true;
        }

        public DialogueVoteStatus Vote(ulong clientId, int sessionId, string nodeId, int revision, string choiceId)
        {
            if (Phase != GroupPhase.Voting || Round == null) return DialogueVoteStatus.Closed;
            var status = Round.TryVote(clientId, sessionId, nodeId, revision, choiceId);
            if (status == DialogueVoteStatus.Accepted && Round.Complete) CloseVoting();
            return status;
        }

        // The last accepted vote closes the round atomically: commit first, then expose the result.
        private void CloseVoting()
        {
            Round.Close();
            bool unanimous = Round.Classify() == VoteOutcome.Unanimous;
            WheelLayout wheel = null; int choice; ulong speaker;
            if (unanimous) { choice = Round.PickOfVoter(0); speaker = Initiator; }
            else { wheel = WeightedPick.Pick(Round, random); choice = wheel.Winner.ChoiceIndex; speaker = wheel.Winner.ClientId; }
            var checkpoint = new GroupCheckpoint
            {
                PlaythroughId = playthroughId, DialogueId = dialogueId, NodeId = Current.Id, ChoiceId = Round.ChoiceId(choice),
                SpeakerClientId = speaker, Unanimous = unanimous, WinningUnit = wheel != null ? wheel.WinningUnit : 0,
                VoterIds = new ulong[Round.VoterCount], Weights = new int[Round.VoterCount], VoterChoiceIds = new string[Round.VoterCount]
            };
            for (int i = 0; i < Round.VoterCount; i++)
            {
                checkpoint.VoterIds[i] = Round.VoterAt(i).ClientId; checkpoint.Weights[i] = Round.VoterAt(i).Weight;
                checkpoint.VoterChoiceIds[i] = Round.ChoiceId(Round.PickOfVoter(i));
            }
            // OpenVoting removes any stored answer for this node first, so the commit cannot collide inside one machine.
            store.TryCommit(checkpoint);
            committed = checkpoint;
            Result = new GroupChoiceResult { NodeId = Current.Id, ChoiceId = checkpoint.ChoiceId, ChoiceIndex = choice, SpeakerClientId = speaker, Unanimous = unanimous, Wheel = wheel };
            Revision++;
            Phase = unanimous ? GroupPhase.Unanimous : GroupPhase.Wheel;
        }

        /// <summary>Unanimous/Wheel -> ChosenLine, after the adapter finished showing the result.</summary>
        public bool FinishResult()
        {
            if (Phase != GroupPhase.Unanimous && Phase != GroupPhase.Wheel) return false;
            Revision++; Phase = GroupPhase.ChosenLine; return true;
        }

        /// <summary>
        /// ChosenLine -> next node or Ended. The effect fires after the line was spoken and is marked as applied
        /// before it runs, so a restart or a repeated call can only skip it, never repeat it.
        /// </summary>
        public bool FinishChosenLine()
        {
            if (Phase != GroupPhase.ChosenLine || Result == null) return false;
            var choice = Current.Choices[Result.ChoiceIndex];
            if (committed != null && !committed.EffectApplied)
            {
                committed.EffectApplied = true;
                if (!string.IsNullOrEmpty(choice.Effect)) effectSink?.Invoke(new DialogueEffect(dialogueId, Current.Id, choice.Id, choice.Effect));
            }
            var next = choice.Next == "END" ? null : graph.Find(choice.Next);
            if (next == null) { Revision++; Phase = GroupPhase.Ended; return true; }
            Enter(next); return true;
        }

        /// <summary>Any participant may cancel from any non-terminal state. A committed checkpoint survives.</summary>
        public bool Cancel()
        {
            if (IsFinished) return false;
            Revision++; Phase = GroupPhase.Cancelled; return true;
        }

        private void Enter(DialogueNode node)
        {
            Current = node; Round = null; Result = null; committed = null; Revision++;
            foreach (var f in node.Flags) flags.Add(f);
            Phase = GroupPhase.Line;
        }

        private int IndexOfChoice(string choiceId)
        {
            for (int i = 0; i < Current.Choices.Count; i++) if (Current.Choices[i].Id == choiceId) return i;
            return -1;
        }
    }
}
