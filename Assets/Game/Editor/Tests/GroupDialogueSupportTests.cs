using System;
using System.Collections.Generic;
using System.Reflection;
using DarkFantasy.Dialogue;
using DarkFantasy.Skeleton;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    /// <summary>Pure tests of the completion pieces: replay rules, bots, death bridge, speech facade, wheel kinematics, texts.</summary>
    public sealed class GroupDialogueSupportTests
    {
        // ------------------------------------------------------------------ replay and effects

        [Test] public void ReplayedUnanimousAnswerIsSpokenByTheInitiatorOfTheNewSession()
        {
            var store = new GroupCheckpointStore();
            var first = GroupDialogueFixtures.Voting(3, null, store);
            GroupDialogueFixtures.VoteAll(first, "a", "a", "a");
            first.Cancel();
            var again = GroupDialogueFixtures.Machine(3, null, store, new GroupDialogueFixtures.FixedRandom(), null, initiator: 2, session: 2);
            Assert.IsTrue(again.Begin()); Assert.IsTrue(again.OpenVoting());
            Assert.AreEqual(GroupPhase.ChosenLine, again.Phase); Assert.IsTrue(again.Result.Replayed);
            Assert.AreEqual(2UL, again.Result.SpeakerClientId, "Unanimity is spoken by whoever started this session");
        }

        [Test] public void ReplayedWheelAnswerKeepsItsSectorOwnerOnlyWhilePresent()
        {
            var store = new GroupCheckpointStore();
            var first = GroupDialogueFixtures.Voting(3, null, store, new GroupDialogueFixtures.FixedRandom { Unit = 1 });
            GroupDialogueFixtures.VoteAll(first, "a", "b", "b");
            Assert.AreEqual(1UL, first.Result.SpeakerClientId); first.Cancel();
            var present = GroupDialogueFixtures.Machine(3, null, store, new GroupDialogueFixtures.FixedRandom(), null, initiator: 0, session: 2);
            present.Begin(); present.OpenVoting();
            Assert.AreEqual(1UL, present.Result.SpeakerClientId); Assert.AreEqual("b", present.Result.ChoiceId);
            var ids = new List<ulong> { 0, 2, 3 }; // player 1 is gone
            var absent = new GroupDialogueMachine(3, GroupDialogueFixtures.Graph(), new HashSet<string>(), "play", "castle", 0, ids, _ => 1, store, new GroupDialogueFixtures.FixedRandom());
            absent.Begin(); absent.OpenVoting();
            Assert.AreEqual(0UL, absent.Result.SpeakerClientId, "The initiator speaks when the sector owner is not here");
        }

        [Test] public void AStoredAnswerThatNoLongerExistsInTheGraphIsDroppedAndVotingOpens()
        {
            var store = new GroupCheckpointStore();
            store.TryCommit(new GroupCheckpoint { PlaythroughId = "play", DialogueId = "castle", NodeId = "ask", ChoiceId = "removed-answer" });
            var m = GroupDialogueFixtures.Machine(2, null, store, new GroupDialogueFixtures.FixedRandom());
            m.Begin(); m.OpenVoting();
            Assert.AreEqual(GroupPhase.Voting, m.Phase, "The stale answer must not trap the dialogue");
            Assert.IsFalse(store.TryGet("play", "castle", "ask", out _));
        }

        [Test] public void AnExplicitStoreResetInsideASessionNeitherLosesNorRepeatsTheEffect()
        {
            var store = new GroupCheckpointStore(); var effects = new List<string>();
            var m = GroupDialogueFixtures.Voting(2, null, store, null, e => effects.Add(e.EffectId));
            GroupDialogueFixtures.VoteAll(m, "a", "a");
            store.Clear("play"); // story reset while the agreed line is still on screen
            m.FinishResult(); m.FinishChosenLine();
            CollectionAssert.AreEqual(new[] { "trust" }, effects);
            Assert.IsFalse(m.Phase == GroupPhase.ChosenLine);
        }

        [Test] public void ForgettingOneDialogueKeepsTheOthers()
        {
            var store = new GroupCheckpointStore();
            store.TryCommit(new GroupCheckpoint { PlaythroughId = "p", DialogueId = "x", NodeId = "1" });
            store.TryCommit(new GroupCheckpoint { PlaythroughId = "p", DialogueId = "x", NodeId = "2" });
            store.TryCommit(new GroupCheckpoint { PlaythroughId = "p", DialogueId = "y", NodeId = "1" });
            Assert.AreEqual(2, store.RemoveDialogue("p", "x"));
            Assert.AreEqual(1, store.Count); Assert.IsTrue(store.TryGet("p", "y", "1", out _));
        }

        // ------------------------------------------------------------------ simulated participants

        [Test] public void SimulatedIdsNeverCollideWithClientIdsAndPlansPickPredictably()
        {
            var bots = new SimulatedParticipants(); bots.SetCount(3);
            Assert.IsFalse(SimulatedParticipants.IsSimulated(0)); Assert.IsFalse(SimulatedParticipants.IsSimulated(1000000));
            Assert.IsTrue(SimulatedParticipants.IsSimulated(SimulatedParticipants.IdOf(0)));
            Assert.AreEqual("Бот 3", SimulatedParticipants.NameOf(SimulatedParticipants.IdOf(2)));
            bots.Plan = SimulatedVotePlan.Fixed; bots.FixedPicks = new[] { 0, 2 };
            var random = new System.Random(1);
            Assert.AreEqual(0, bots.Pick(0, 3, -1, random)); Assert.AreEqual(2, bots.Pick(1, 3, -1, random));
            Assert.AreEqual(2, bots.Pick(2, 3, -1, random), "Past the plan the last pick repeats");
            Assert.AreEqual(1, bots.Pick(1, 2, -1, random), "Picks are clamped to the answers that exist");
            bots.Plan = SimulatedVotePlan.FollowHuman;
            Assert.AreEqual(-1, bots.Pick(0, 3, -1, random), "A follower waits for a human vote");
            Assert.AreEqual(1, bots.Pick(0, 3, 1, random));
        }

        [Test] public void BotCountIsClampedAndCharismaFollowsTheCount()
        {
            var bots = new SimulatedParticipants(); bots.SetCount(99);
            Assert.AreEqual(SimulatedParticipants.MaxCount, bots.Count);
            bots.SetCharisma(5, true); Assert.AreEqual(2, bots.WeightOf(SimulatedParticipants.IdOf(5))); Assert.AreEqual(1, bots.WeightOf(SimulatedParticipants.IdOf(4)));
            bots.SetCount(2); Assert.IsFalse(bots.HasCharisma(5), "A removed bot loses its Charisma");
            bots.SetCharisma(7, true); Assert.IsFalse(bots.HasCharisma(7), "A bot that does not exist cannot get it");
            bots.SetCount(-4); Assert.AreEqual(0, bots.Count);
        }

        // ------------------------------------------------------------------ closing lines and the Solo start node

        private const string ClosingJson = "{\"mode\":\"group\",\"entry_rules_first_match\":[{\"when\":{\"phase\":\"solo\"},\"node\":\"greet_solo\"},{\"node\":\"greet\"}],\"nodes\":[" +
            "{\"id\":\"greet\",\"text\":\"Привет\",\"choices\":[{\"id\":\"a\",\"text\":\"Да\",\"next\":\"bye\"}]}," +
            "{\"id\":\"greet_solo\",\"text\":\"Один?\",\"choices\":[{\"id\":\"b\",\"text\":\"Да\",\"next\":\"bye\"}]}," +
            "{\"id\":\"bye\",\"text\":\"Идите.\"}]}";

        [Test] public void ANodeWithoutChoicesIsAValidClosingLineAndMalformedChoicesAreStillRejected()
        {
            var graph = DialogueGraph.Parse(ClosingJson);
            Assert.IsTrue(graph.Find("bye").IsTerminal); Assert.IsFalse(graph.Find("greet").IsTerminal);
            Assert.DoesNotThrow(() => DialogueGraph.Parse("{\"entry_rules_first_match\":[{\"node\":\"only\"}],\"nodes\":[{\"id\":\"only\",\"text\":\"Всё.\"}]}"), "A graph that is one closing line");
            string head = "{\"entry_rules_first_match\":[{\"node\":\"a\"}],\"nodes\":[";
            Assert.Throws<ArgumentException>(() => DialogueGraph.Parse(head + "{\"id\":\"a\",\"text\":\"x\",\"choices\":[{\"id\":\"c\",\"text\":\"t\",\"next\":\"nowhere\"}]}]}"), "Unknown target");
            Assert.Throws<ArgumentException>(() => DialogueGraph.Parse(head + "{\"id\":\"a\",\"text\":\"x\",\"choices\":[{\"id\":\"\",\"text\":\"t\",\"next\":\"END\"}]}]}"), "Empty choice id");
            Assert.Throws<ArgumentException>(() => DialogueGraph.Parse(head + "{\"id\":\"a\",\"text\":\"x\",\"choices\":[{\"id\":\"c\",\"text\":\"t\",\"next\":\"END\"},{\"id\":\"c\",\"text\":\"u\",\"next\":\"END\"}]}]}"), "Duplicate choice id");
            Assert.Throws<ArgumentException>(() => DialogueGraph.Parse(head + "{\"id\":\"a\",\"text\":\"x\",\"choices\":[{\"id\":\"c\",\"text\":\"t\",\"next\":\"a\"}]}]}"), "A loop with no way out is still invalid");
            Assert.Throws<ArgumentException>(() => DialogueGraph.Parse(head + "{\"id\":\"a\",\"text\":\"x\"},{\"id\":\"a\",\"text\":\"y\"}]}"), "Duplicate node ids");
        }

        [Test] public void AClosingLineEndsTheGroupMachineWithoutARound()
        {
            var m = new GroupDialogueMachine(1, DialogueGraph.Parse(ClosingJson), new HashSet<string>(), "p", "d", 0, new List<ulong> { 0, 1, 2, 3 }, _ => 1, new GroupCheckpointStore(), new GroupDialogueFixtures.FixedRandom());
            Assert.IsTrue(m.Begin()); Assert.AreEqual("greet", m.Current.Id);
            Assert.IsTrue(m.OpenVoting());
            for (ulong i = 0; i < 4; i++) Assert.AreEqual(DialogueVoteStatus.Accepted, m.Vote(i, 1, "greet", m.Round.Revision, "a"));
            Assert.AreEqual(GroupPhase.Unanimous, m.Phase); m.FinishResult(); Assert.IsTrue(m.FinishChosenLine());
            Assert.AreEqual(GroupPhase.Line, m.Phase); Assert.IsTrue(m.Current.IsTerminal);
            Assert.IsTrue(m.OpenVoting(), "There is nothing to vote on");
            Assert.AreEqual(GroupPhase.Ended, m.Phase); Assert.IsNull(m.Round); Assert.IsTrue(m.IsFinished);
        }

        [Test] public void TheReservedSoloPhaseSelectsTheSoloStartNode()
        {
            var graph = DialogueGraph.Parse(ClosingJson);
            Assert.AreEqual("solo", DialogueSource.SoloFallbackPhase);
            Assert.AreEqual("greet_solo", graph.Entry(DialogueSource.SoloFallbackPhase, new HashSet<string>()).Id);
            Assert.AreEqual("greet", graph.Entry("", new HashSet<string>()).Id, "A real group does not use it");
        }

        // ------------------------------------------------------------------ death bridge

        [Test] public void DeathBridgeTreatsMissingBodiesAndMissingSkeletonSystemAsAlive()
        {
            Assert.IsTrue(DialogueDeath.IsAlive(null));
            var plain = new GameObject("Plain player"); var plainObject = plain.AddComponent<NetworkObject>();
            try { Assert.IsTrue(DialogueDeath.IsAlive(plainObject), "A scene without SkeletonBody has nobody dead"); }
            finally { Object.DestroyImmediate(plain); }
        }

        [Test] public void DeathBridgeReportsAnAshDeadSkeletonBodyAsNotAlive()
        {
            var go = new GameObject("Skeleton player"); go.SetActive(false); // inactive: no Awake of the body runs
            try
            {
                var networkObject = go.AddComponent<NetworkObject>(); var body = go.AddComponent<SkeletonBody>();
                Assert.IsTrue(DialogueDeath.IsAlive(networkObject));
                typeof(SkeletonBody).GetField("<AshDead>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(body, true);
                Assert.IsTrue(body.AshDead);
                Assert.IsFalse(DialogueDeath.IsAlive(networkObject), "Ash-dead means the player cannot take part");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test] public void ADeadTeamMemberIsNamedInTheStartRefusal()
        {
            var roster = new List<PlayerPresence>
            {
                new PlayerPresence { ClientId = 0, Name = "Аня", HasBody = true, Alive = true, Distance = 1f },
                new PlayerPresence { ClientId = 1, Name = "Борис", HasBody = true, Alive = false, Distance = 90f }
            };
            var d = GroupStartCheck.Evaluate(DialogueMode.Group, false, 0, roster, 6f, null, false);
            Assert.AreEqual(StartRefusal.ParticipantUnavailable, d.Refusal);
            StringAssert.Contains("Борис", d.Message); StringAssert.Contains("left play", d.Message);
        }

        // ------------------------------------------------------------------ speech facade

        [Test] public void ReadingSecondsIsClampedOnBothEnds()
        {
            Assert.AreEqual(DialogueSpeech.MinReadingSeconds, DialogueSpeech.ReadingSeconds(""), .001f);
            Assert.AreEqual(DialogueSpeech.MinReadingSeconds, DialogueSpeech.ReadingSeconds("Да."), .001f);
            Assert.AreEqual(DialogueSpeech.MaxReadingSeconds, DialogueSpeech.ReadingSeconds(new string('я', 5000)), .001f);
            Assert.AreEqual(160f / DialogueSpeech.CharsPerSecond, DialogueSpeech.ReadingSeconds(new string('я', 160)), .001f);
        }

        [Test] public void ReadingSpeedIsTwelveCharactersPerSecondWithAThreeSecondMinimum()
        {
            Assert.AreEqual(3f, DialogueSpeech.MinReadingSeconds); Assert.AreEqual(12f, DialogueSpeech.CharsPerSecond);
            Assert.AreEqual(3f, DialogueSpeech.ReadingSeconds(new string('я', 36)), .001f, "36 characters is exactly the minimum");
            Assert.AreEqual(5f, DialogueSpeech.ReadingSeconds(new string('я', 60)), .001f);
        }

        [Test] public void PlayerFacingTextsAddressThePlayerInformallyAndNeverSayWeight()
        {
            var formal = new System.Text.RegularExpressions.Regex(@"(?i)\bвы\b|\bвам\b|\bваш\w*|\bвас\b|\bвес\b|\bвеса\b");
            var texts = new List<string>();
            foreach (var field in typeof(DialogueTexts).GetFields(BindingFlags.Public | BindingFlags.Static))
                if (field.FieldType == typeof(string)) texts.Add((string)field.GetValue(null));
            texts.Add(DialogueTexts.TeamIncomplete(3, 4)); texts.Add(DialogueTexts.Missing("Аня")); texts.Add(DialogueTexts.Busy("Аня"));
            texts.Add(DialogueTexts.Unavailable("Аня")); texts.Add(DialogueTexts.Dead("Аня")); texts.Add(DialogueTexts.DiedMidTalk("Аня"));
            texts.Add(DialogueTexts.CancelledBy("Аня")); texts.Add(DialogueTexts.Voted(1, 3)); texts.Add(DialogueTexts.Chosen("Да"));
            texts.Add(DialogueTexts.SectorLabel(0, "Аня", 2));
            foreach (var text in texts) Assert.IsFalse(formal.IsMatch(text), "Formal address or the word 'вес' in: " + text);
            StringAssert.Contains("Waiting for: Аня", DialogueTexts.Missing("Аня"));
        }

        [Test] public void SubtitlesQueueInOrderExpireAndCanBeRemovedEarly()
        {
            var q = new SubtitleQueue();
            int a = q.Add("Ворон", "Раз", 2f, 0.0), b = q.Add("Ворон", "Два", 2f, 0.0), c = q.Add("Ворон", "Три", 2f, 0.0);
            Assert.AreEqual("Раз", q.Active.Text); Assert.AreEqual(2, q.PendingCount);
            Assert.IsFalse(q.Update(1.9)); Assert.AreEqual("Раз", q.Active.Text);
            Assert.IsTrue(q.Update(2.0)); Assert.AreEqual("Два", q.Active.Text, "The next one starts when the previous ends");
            Assert.AreEqual(2.0, q.Active.StartedAt, 1e-9);
            Assert.IsTrue(q.Remove(b, 2.5), "Disposing the visible one hides it at once"); Assert.AreEqual("Три", q.Active.Text); Assert.AreEqual(2.5, q.Active.StartedAt, 1e-9);
            Assert.IsFalse(q.Remove(a, 2.6), "An already finished handle is a no-op");
            Assert.IsTrue(q.Remove(c, 2.7)); Assert.IsNull(q.Active);
        }

        [Test] public void WaitingSubtitlesAreDroppedOldestFirstWhenTheQueueOverflows()
        {
            var q = new SubtitleQueue(); q.Add("", "active", 5f, 0.0);
            for (int i = 0; i < SubtitleQueue.MaxPending + 2; i++) q.Add("", "w" + i, 5f, 0.0);
            Assert.AreEqual(SubtitleQueue.MaxPending, q.PendingCount);
            q.Update(5.0); Assert.AreEqual("w2", q.Active.Text, "w0 and w1 were dropped, the order of the rest is kept");
        }

        [Test] public void ShowingASubtitleOutsidePlayModeIsASafeNoOp()
        {
            if (Application.isPlaying) Assert.Ignore("Edit Mode only.");
            var handle = DialogueSpeech.ShowSubtitle("Ворон", "Текст", 1f);
            Assert.IsNotNull(handle); handle.Dispose(); handle.Dispose();
            Assert.IsNull(DialogueSpeech.ActiveSubtitleText);
            Assert.IsNotNull(DialogueSpeech.Font, "The font property never returns null");
        }

        // ------------------------------------------------------------------ wheel and texts

        [Test] public void TheWheelParksOnTheServerSectorAtEveryFrameRateAndNeverMovesBackwards()
        {
            var sectors = new List<WheelSector> { new WheelSector(0, 0, 1, 0), new WheelSector(1, 1, 2, 1), new WheelSector(2, 0, 1, 3) };
            for (int unit = 0; unit < 4; unit++)
            {
                var layout = new WheelLayout(sectors, unit);
                double final = WheelMath.FinalRotation(layout.WinningUnitDegrees, 4);
                foreach (int fps in new[] { 5, 10, 24, 30, 60, 144, 240 })
                {
                    double previous = -1.0, last = 0.0; double step = 1.0 / fps;
                    for (double t = 0.0; t < 3.6; t += step)
                    {
                        last = WheelMath.RotationAt(WheelMath.Normalized(t, .6, 2.6), final);
                        Assert.GreaterOrEqual(last, previous - 1e-9, "fps " + fps); previous = last;
                    }
                    Assert.AreEqual(final, last, 1e-6, "The wheel ends exactly on the final pose at " + fps + " fps");
                    double underPointer = ((layout.WinningUnitDegrees + last) % 360.0 + 360.0) % 360.0;
                    Assert.IsTrue(underPointer < 1e-6 || Math.Abs(underPointer - 360.0) < 1e-6, "The drawn unit sits under the pointer");
                }
            }
        }

        [Test] public void SectorLabelsNameTheAnswerOwnerWeightAndCharismaInWords()
        {
            string plain = DialogueTexts.SectorLabel(0, "Аня", 1), boosted = DialogueTexts.SectorLabel(2, "Борис", 2);
            StringAssert.Contains("№1", plain); StringAssert.Contains("Аня", plain); StringAssert.Contains("votes: 1", plain); StringAssert.DoesNotContain("×", plain); StringAssert.DoesNotContain("Вес", plain);
            StringAssert.Contains("№3", boosted); StringAssert.Contains("votes: 2", boosted); StringAssert.Contains("Борис ×2", boosted); StringAssert.DoesNotContain("Вес", boosted);
            StringAssert.Contains("…", DialogueTexts.SectorLabel(0, "Очень длинное имя игрока", 1), "A long name is shortened to fit a sector");
        }
    }
}
