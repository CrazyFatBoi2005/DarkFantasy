using System;
using System.Collections.Generic;
using DarkFantasy.Dialogue;
using DarkFantasy.Equipment;
using DarkFantasy.EventFocus;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    /// <summary>Shared builders for the Group dialogue core tests.</summary>
    internal static class GroupDialogueFixtures
    {
        public const string Json = "{\"mode\":\"group\",\"entry_rules_first_match\":[{\"node\":\"ask\"}],\"nodes\":[" +
            "{\"id\":\"ask\",\"speaker\":\"Страж\",\"text\":\"Кто вы?\",\"choices\":[" +
            "{\"id\":\"a\",\"text\":\"Друзья\",\"next\":\"deal\",\"effect\":\"trust\"}," +
            "{\"id\":\"b\",\"text\":\"Враги\",\"next\":\"END\"}," +
            "{\"id\":\"c\",\"text\":\"Не скажу\",\"next\":\"END\"}]}," +
            "{\"id\":\"deal\",\"speaker\":\"Страж\",\"text\":\"Проходите.\",\"choices\":[{\"id\":\"ok\",\"text\":\"Идём\",\"next\":\"END\"}]}]}";

        public sealed class FixedRandom : IVoteRandom
        {
            public int Unit, Calls;
            public int Next(int maxExclusive) { Calls++; return Unit; }
        }

        public static DialogueGraph Graph() => DialogueGraph.Parse(Json);

        public static GroupDialogueMachine Machine(int players, Func<ulong, int> weight, GroupCheckpointStore store, IVoteRandom random,
            Action<DialogueEffect> sink = null, ulong initiator = 0, int session = 1)
        {
            var ids = new List<ulong>(); for (ulong i = 0; i < (ulong)players; i++) ids.Add(i);
            return new GroupDialogueMachine(session, Graph(), new HashSet<string>(), "play", "castle", initiator, ids, weight ?? (_ => 1), store, random, sink);
        }

        /// <summary>Begin, finish the line and open voting.</summary>
        public static GroupDialogueMachine Voting(int players, Func<ulong, int> weight = null, GroupCheckpointStore store = null, IVoteRandom random = null,
            Action<DialogueEffect> sink = null)
        {
            var m = Machine(players, weight, store ?? new GroupCheckpointStore(), random ?? new FixedRandom(), sink);
            Assert.IsTrue(m.Begin()); Assert.IsTrue(m.OpenVoting()); return m;
        }

        public static DialogueVoteStatus Vote(GroupDialogueMachine m, ulong who, string choice)
            => m.Vote(who, m.SessionId, m.Current.Id, m.Round.Revision, choice);

        public static void VoteAll(GroupDialogueMachine m, params string[] choices)
        { for (int i = 0; i < choices.Length; i++) Assert.AreEqual(DialogueVoteStatus.Accepted, Vote(m, (ulong)i, choices[i])); }
    }

    public sealed class GroupDialogueFlowTests
    {
        [Test] public void Row8_UnanimousChoiceHasNoWheelAndInitiatorSpeaks()
        {
            var m = GroupDialogueFixtures.Voting(4); GroupDialogueFixtures.VoteAll(m, "a", "a", "a", "a");
            Assert.AreEqual(GroupPhase.Unanimous, m.Phase); Assert.IsNull(m.Result.Wheel);
            Assert.AreEqual("a", m.Result.ChoiceId); Assert.AreEqual(m.Initiator, m.Result.SpeakerClientId);
        }

        [Test] public void Row9_ThreeToOneIsAWheelWithWeights3And1()
        {
            var rng = new GroupDialogueFixtures.FixedRandom { Unit = 3 };
            var m = GroupDialogueFixtures.Voting(4, null, null, rng); GroupDialogueFixtures.VoteAll(m, "a", "a", "a", "b");
            Assert.AreEqual(GroupPhase.Wheel, m.Phase);
            Assert.AreEqual(3, m.Round.ChoiceWeight(m.Round.ChoiceIndex("a"))); Assert.AreEqual(1, m.Round.ChoiceWeight(m.Round.ChoiceIndex("b")));
            Assert.AreEqual("b", m.Result.ChoiceId, "The majority answer does not win automatically.");
            Assert.AreEqual(3UL, m.Result.SpeakerClientId, "The owner of the winning sector speaks.");
        }

        [Test] public void Row10_TwoOneOneWeightsAndZeroVoteOptionCanNeverWin()
        {
            for (int unit = 0; unit < 4; unit++)
            {
                var m = GroupDialogueFixtures.Voting(4, null, null, new GroupDialogueFixtures.FixedRandom { Unit = unit });
                GroupDialogueFixtures.VoteAll(m, "a", "a", "b", "c");
                Assert.AreEqual(2, m.Round.ChoiceWeight(0)); Assert.AreEqual(1, m.Round.ChoiceWeight(1)); Assert.AreEqual(1, m.Round.ChoiceWeight(2));
                Assert.AreEqual(unit < 2 ? "a" : unit == 2 ? "b" : "c", m.Result.ChoiceId);
            }
            var zero = GroupDialogueFixtures.Voting(3, null, null, new GroupDialogueFixtures.FixedRandom());
            GroupDialogueFixtures.VoteAll(zero, "a", "a", "b");
            Assert.AreEqual(0, zero.Round.ChoiceWeight(zero.Round.ChoiceIndex("c")));
            for (int unit = 0; unit < zero.Round.TotalWeight; unit++)
                Assert.AreNotEqual(zero.Round.ChoiceIndex("c"), new WheelLayout(WeightedPick.BuildSectors(zero.Round), unit).Winner.ChoiceIndex);
        }

        [Test] public void Row11_MissingVoteBlocksTheResult()
        {
            var m = GroupDialogueFixtures.Voting(4);
            GroupDialogueFixtures.VoteAll(m, "a", "a", "b");
            Assert.AreEqual(GroupPhase.Voting, m.Phase); Assert.IsNull(m.Result); Assert.AreEqual(VoteOutcome.Pending, m.Round.Classify());
            Assert.IsFalse(m.FinishResult(), "Nobody can skip ahead for the absent voter.");
        }

        [Test] public void Row12_DuplicateForeignAndStaleVotesAreRejectedWithoutChange()
        {
            var m = GroupDialogueFixtures.Voting(3);
            Assert.AreEqual(DialogueVoteStatus.Accepted, GroupDialogueFixtures.Vote(m, 0, "a"));
            Assert.AreEqual(DialogueVoteStatus.Duplicate, GroupDialogueFixtures.Vote(m, 0, "b"));
            Assert.AreEqual(DialogueVoteStatus.NotParticipant, GroupDialogueFixtures.Vote(m, 99, "a"));
            Assert.AreEqual(DialogueVoteStatus.UnknownChoice, GroupDialogueFixtures.Vote(m, 1, "zzz"));
            Assert.AreEqual(DialogueVoteStatus.StaleSession, m.Vote(1, m.SessionId + 1, "ask", m.Round.Revision, "a"));
            Assert.AreEqual(DialogueVoteStatus.StaleNode, m.Vote(1, m.SessionId, "deal", m.Round.Revision, "a"));
            Assert.AreEqual(DialogueVoteStatus.StaleRevision, m.Vote(1, m.SessionId, "ask", m.Round.Revision - 1, "a"));
            Assert.AreEqual(1, m.Round.VotedCount); Assert.AreEqual(0, m.Round.ChoiceWeight(1));
        }

        [Test] public void Row14_EffectFiresExactlyOnceAfterTheLine()
        {
            var effects = new List<DialogueEffect>();
            var m = GroupDialogueFixtures.Voting(2, null, null, null, effects.Add); GroupDialogueFixtures.VoteAll(m, "a", "a");
            Assert.AreEqual(0, effects.Count, "No effect before the chosen line is spoken.");
            Assert.IsTrue(m.FinishResult()); Assert.AreEqual(0, effects.Count);
            Assert.IsTrue(m.FinishChosenLine());
            Assert.AreEqual(1, effects.Count); Assert.AreEqual("trust", effects[0].EffectId);
            Assert.IsFalse(m.FinishChosenLine(), "A repeated advance cannot apply the effect again.");
            Assert.AreEqual(1, effects.Count);
        }

        [Test] public void Row15_CancelFromAnyStateKeepsTheCommittedAnswer()
        {
            var store = new GroupCheckpointStore();
            var m = GroupDialogueFixtures.Voting(3, null, store, new GroupDialogueFixtures.FixedRandom { Unit = 1 });
            GroupDialogueFixtures.VoteAll(m, "a", "b", "c");
            Assert.AreEqual(GroupPhase.Wheel, m.Phase);
            Assert.IsTrue(m.Cancel()); Assert.AreEqual(GroupPhase.Cancelled, m.Phase);
            Assert.AreEqual(DialogueVoteStatus.Closed, GroupDialogueFixtures.Vote(m, 0, "a"));
            Assert.IsTrue(store.TryGet("play", "castle", "ask", out var saved)); Assert.AreEqual("b", saved.ChoiceId);
            Assert.IsFalse(m.Cancel(), "Cancelling twice is a no-op.");
        }

        [Test] public void Row15_CancelBeforeCommitDropsUnfinishedVotes()
        {
            var store = new GroupCheckpointStore();
            var m = GroupDialogueFixtures.Voting(3, null, store); GroupDialogueFixtures.Vote(m, 0, "a");
            m.Cancel();
            Assert.AreEqual(0, store.Count, "Nothing is stored before the last vote.");
        }

        [Test] public void Row16_CancelReleasesOnlyDialogueLeases()
        {
            var body = new GameObject("player");
            try
            {
                var locks = body.AddComponent<PlayerActionLocks>(); var other = locks.Acquire(); var mine = locks.Acquire();
                mine.Dispose(); Assert.IsTrue(locks.IsBlocked, "Another system's lease survives."); other.Dispose(); Assert.IsFalse(locks.IsBlocked);
            }
            finally { UnityEngine.Object.DestroyImmediate(body); }
        }

        [Test] public void Row17And24_RestartReplaysTheSameAnswerWithOriginalWeightsAndNoNewRoll()
        {
            var store = new GroupCheckpointStore(); var rng = new GroupDialogueFixtures.FixedRandom { Unit = 0 };
            var first = GroupDialogueFixtures.Voting(2, id => id == 0 ? 2 : 1, store, rng); GroupDialogueFixtures.VoteAll(first, "a", "b");
            string chosen = first.Result.ChoiceId; first.Cancel();
            Assert.AreEqual(1, rng.Calls);
            // Equipment changed and the roll would now differ: the checkpoint must still win.
            rng.Unit = 2;
            var again = GroupDialogueFixtures.Machine(2, _ => 1, store, rng); again.Begin(); again.OpenVoting();
            Assert.AreEqual(GroupPhase.ChosenLine, again.Phase); Assert.IsTrue(again.Result.Replayed);
            Assert.AreEqual(chosen, again.Result.ChoiceId); Assert.AreEqual(1, rng.Calls, "No new random draw.");
            store.TryGet("play", "castle", "ask", out var saved);
            CollectionAssert.AreEqual(new[] { 2, 1 }, saved.Weights);
        }

        [Test] public void Row17_ReplayDoesNotRepeatAnAppliedEffect()
        {
            var store = new GroupCheckpointStore(); var effects = new List<DialogueEffect>();
            var m = GroupDialogueFixtures.Voting(2, null, store, null, effects.Add); GroupDialogueFixtures.VoteAll(m, "a", "a"); m.FinishResult(); m.FinishChosenLine();
            var again = GroupDialogueFixtures.Machine(2, null, store, new GroupDialogueFixtures.FixedRandom(), effects.Add);
            again.Begin(); again.OpenVoting(); again.FinishChosenLine();
            Assert.AreEqual(1, effects.Count);
        }

        [Test] public void Row17_CancelledBeforeEffectStillAppliesItOnceAfterRestart()
        {
            var store = new GroupCheckpointStore(); var effects = new List<DialogueEffect>();
            var m = GroupDialogueFixtures.Voting(2, null, store, null, effects.Add); GroupDialogueFixtures.VoteAll(m, "a", "a"); m.FinishResult(); m.Cancel();
            Assert.AreEqual(0, effects.Count);
            var again = GroupDialogueFixtures.Machine(2, null, store, new GroupDialogueFixtures.FixedRandom(), effects.Add);
            again.Begin(); again.OpenVoting(); again.FinishChosenLine();
            Assert.AreEqual(1, effects.Count);
        }

        [Test] public void Row21_WeightsAreFrozenWhenTheNodeOpensAndRefreshedOnTheNext()
        {
            int weightOfZero = 1;
            var m = GroupDialogueFixtures.Voting(2, id => id == 0 ? weightOfZero : 1);
            weightOfZero = 2; // amulet handed over after the round opened
            Assert.AreEqual(1, m.Round.VoterAt(0).Weight);
            GroupDialogueFixtures.VoteAll(m, "a", "a"); m.FinishResult(); m.FinishChosenLine();
            Assert.AreEqual("deal", m.Current.Id); m.OpenVoting();
            Assert.AreEqual(2, m.Round.VoterAt(0).Weight, "The next node reads the current equipment.");
        }

        [Test] public void Row23_UnanimousWithCharismaHasNoWheel()
        {
            var m = GroupDialogueFixtures.Voting(3, id => id == 1 ? 2 : 1); GroupDialogueFixtures.VoteAll(m, "c", "c", "c");
            Assert.AreEqual(GroupPhase.Unanimous, m.Phase); Assert.IsNull(m.Result.Wheel);
        }

        [Test] public void SingleChoiceNodeStillNeedsEveryConfirmation()
        {
            var m = GroupDialogueFixtures.Voting(2); GroupDialogueFixtures.VoteAll(m, "a", "a"); m.FinishResult(); m.FinishChosenLine(); m.OpenVoting();
            Assert.AreEqual(1, m.Current.Choices.Count);
            Assert.AreEqual(DialogueVoteStatus.Accepted, GroupDialogueFixtures.Vote(m, 0, "ok")); Assert.AreEqual(GroupPhase.Voting, m.Phase);
            GroupDialogueFixtures.Vote(m, 1, "ok"); Assert.AreEqual(GroupPhase.Unanimous, m.Phase);
        }

        [Test] public void FullRunReachesEnd()
        {
            var m = GroupDialogueFixtures.Voting(2); GroupDialogueFixtures.VoteAll(m, "a", "a"); m.FinishResult(); m.FinishChosenLine(); m.OpenVoting();
            GroupDialogueFixtures.VoteAll(m, "ok", "ok"); m.FinishResult(); m.FinishChosenLine();
            Assert.AreEqual(GroupPhase.Ended, m.Phase); Assert.IsTrue(m.IsFinished);
        }

        [Test] public void Row19_To23_CharismaRuleAppliesOnlyWhenEquippedAndNeverStacks()
        {
            var worn = new EquipmentSnapshot { Neck = CharismaRule.ItemId, Owned = 1UL << (CharismaRule.ItemId - 1) };
            var carried = new EquipmentSnapshot { Owned = 1UL << (CharismaRule.ItemId - 1) };
            Assert.AreEqual(2, CharismaRule.VoteWeight(worn)); Assert.AreEqual(1, CharismaRule.VoteWeight(carried));
            Assert.AreEqual(1, CharismaRule.VoteWeight(default(EquipmentSnapshot)));
            // One neck slot holds one item, so the weight is a constant 2, not a sum over copies.
            Assert.AreEqual(CharismaRule.CharismaWeight, CharismaRule.VoteWeight(worn));
        }

        [Test] public void Row19_CharismaVersusPlainGivesWeights2And1AndBothOutcomesReachable()
        {
            for (int unit = 0; unit < 3; unit++)
            {
                var m = GroupDialogueFixtures.Voting(2, id => id == 0 ? 2 : 1, null, new GroupDialogueFixtures.FixedRandom { Unit = unit });
                GroupDialogueFixtures.VoteAll(m, "a", "b");
                Assert.AreEqual(2, m.Round.ChoiceWeight(0)); Assert.AreEqual(1, m.Round.ChoiceWeight(1));
                Assert.AreEqual(unit < 2 ? "a" : "b", m.Result.ChoiceId);
            }
        }

        [Test] public void Row19_CharismaCountsAsOneVoterInTheCounter()
        {
            var m = GroupDialogueFixtures.Voting(4, id => id == 0 ? 2 : 1); GroupDialogueFixtures.Vote(m, 0, "a");
            Assert.AreEqual(1, m.Round.VotedCount); Assert.AreEqual(4, m.Round.VoterCount); Assert.AreEqual(5, m.Round.TotalWeight);
            Assert.AreEqual(VoteOutcome.Pending, m.Round.Classify()); Assert.AreEqual(GroupPhase.Voting, m.Phase);
        }

        [Test] public void ExistingJsonStaysSoloAndUnknownModeIsRejected()
        {
            var legacy = DialogueGraph.Parse(System.IO.File.ReadAllText("docs/game-design/Конвеер Фрэнка/old-worker-dialogue.json"));
            Assert.AreEqual(DialogueMode.Solo, legacy.Mode);
            Assert.AreEqual(DialogueMode.Group, GroupDialogueFixtures.Graph().Mode);
            Assert.Throws<ArgumentException>(() => DialogueGraph.Parse(GroupDialogueFixtures.Json.Replace("\"group\"", "\"party\"")));
        }
    }
}
