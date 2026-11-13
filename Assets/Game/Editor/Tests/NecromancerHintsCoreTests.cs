using System;
using System.Collections.Generic;
using System.Linq;
using DarkFantasy.Hints;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    /// <summary>Engine-free logic of the necromancer hints: states, recipients, duplicates, votes, queue, admission, signals, replication, geometry.</summary>
    public class NecromancerHintsCoreTests
    {
        private HashSet<ulong> connected;
        private HintRunManager manager;
        private List<HintRun> started, finished;
        private List<HintRunEnded> ended;
        private List<(string, ulong)> taskEvents;
        private List<(HintRun, ulong)> removed;

        [SetUp]
        public void SetUp()
        {
            connected = new HashSet<ulong> { 0, 1, 2, 3 };
            manager = new HintRunManager(id => connected.Contains(id));
            started = new List<HintRun>(); finished = new List<HintRun>(); ended = new List<HintRunEnded>(); taskEvents = new List<(string, ulong)>(); removed = new List<(HintRun, ulong)>();
            manager.RunStarted += r => started.Add(r);
            manager.RunFinished += r => finished.Add(r);
            manager.RunEnded += r => ended.Add(new HintRunEnded(r.EncounterId, r.RunId, r.InitialRecipients, r.EndReason, r.TaskDoneList()));
            manager.TaskDone += (e, c) => taskEvents.Add((e, c));
            manager.ListenerRemoved += (r, c) => removed.Add((r, c));
        }

        private static HintTimings T(float arrive = 2, float perch = 1, float speak = 4, float leave = 2)
            => new HintTimings { Arrive = arrive, Perch = perch, Speak = speak, Leave = leave };

        private HintEncounterDef Def(string id, HintAudience audience = HintAudience.Personal, int priority = 0, bool endOnTask = false, float maxQueue = 20f)
        {
            var def = new HintEncounterDef { Id = id, Audience = audience, Priority = priority, EndOnTaskDone = endOnTask, MaxQueueSeconds = maxQueue, Lines = new[] { new HintLineDef { Text = "x", Seconds = 1f } } };
            manager.Register(def);
            return def;
        }

        private HintRun Start(string id, ulong client = 1)
        {
            Assert.IsTrue(manager.TriggerFor(id, client, T()), "personal trigger accepted");
            return started.Last();
        }

        private HintRun StartTeam(string id, params ulong[] clients)
        {
            var accepted = new List<HintRun>();
            Assert.AreEqual(1, manager.Trigger(id, clients, T(), accepted));
            return accepted[0];
        }

        private void ToSpeaking(HintRun run) { manager.Tick(2.01); manager.Tick(1.01); Assert.AreEqual(HintRunState.Speaking, run.State); }

        // ------------------------------------------------------------------ states

        [Test]
        public void RunWalksAllStatesAndEndsOnceAsCompleted()
        {
            Def("a"); var phases = new List<HintRunState>(); manager.PhaseChanged += r => phases.Add(r.State);
            var run = Start("a");
            Assert.AreEqual(HintRunState.Arriving, run.State);
            manager.Tick(1.9); Assert.AreEqual(HintRunState.Arriving, run.State);
            manager.Tick(.2); Assert.AreEqual(HintRunState.Perched, run.State);
            manager.Tick(1.0); Assert.AreEqual(HintRunState.Speaking, run.State);
            manager.Tick(4.0);
            Assert.AreEqual(HintRunState.Leaving, run.State);
            Assert.AreEqual(1, ended.Count); Assert.AreEqual(HintEndReason.Completed, ended[0].Reason);
            Assert.AreEqual(0, finished.Count, "the raven is still leaving");
            manager.Tick(2.1);
            Assert.AreEqual(HintRunState.Done, run.State); Assert.AreEqual(1, finished.Count); Assert.AreEqual(1, ended.Count);
            CollectionAssert.AreEqual(new[] { HintRunState.Perched, HintRunState.Speaking, HintRunState.Leaving }, phases);
        }

        [Test]
        public void OneBigTickCrossesSeveralPhases()
        {
            Def("a"); var run = Start("a");
            manager.Tick(7.5);
            Assert.AreEqual(HintRunState.Leaving, run.State);
            manager.Tick(2.5);
            Assert.AreEqual(HintRunState.Done, run.State);
        }

        [Test]
        public void NoEventNoRaven()
        {
            Def("a"); manager.Tick(100);
            Assert.AreEqual(0, started.Count); Assert.AreEqual(0, manager.Runs.Count);
        }

        // ------------------------------------------------------------------ recipients and duplicates

        [Test]
        public void DuplicateTriggerCreatesOneRunAndOneRavenAndOneEnd()
        {
            Def("a");
            Assert.IsTrue(manager.TriggerFor("a", 1, T()));
            Assert.IsFalse(manager.TriggerFor("a", 1, T()), "duplicate packet while active");
            manager.Tick(.1);
            Assert.IsFalse(manager.TriggerFor("a", 1, T()));
            Assert.AreEqual(1, started.Count);
            manager.Tick(20);
            Assert.AreEqual(1, ended.Count);
            Assert.IsTrue(manager.TriggerFor("a", 1, T()), "a later explicit trigger is a new meeting");
            Assert.AreNotEqual(started[0].RunId, started[1].RunId, "fresh run id");
        }

        [Test]
        public void PersonalTriggerMakesOneRunPerRecipientTeamMakesOne()
        {
            Def("p"); Def("t", HintAudience.Team);
            Assert.AreEqual(3, manager.Trigger("p", new ulong[] { 1, 2, 3 }, T()));
            var team = new List<HintRun>();
            Assert.AreEqual(1, manager.Trigger("t", new ulong[] { 0, 1, 2, 3 }, T(), team));
            CollectionAssert.AreEquivalent(new ulong[] { 0, 1, 2, 3 }, team[0].Listeners.ToArray());
            Assert.AreEqual(0, manager.Trigger("t", new ulong[] { 0, 1, 2, 3 }, T()), "team duplicate refused");
        }

        [Test]
        public void ListenersAreFixedAtStartLateJoinerIsNotAdded()
        {
            Def("t", HintAudience.Team); connected.Remove(3);
            var run = StartTeam("t", 0, 1, 2);
            connected.Add(3);
            ToSpeaking(run);
            Assert.AreEqual(HintVoteResult.NotListener, manager.Vote(run.RunId, 3));
            Assert.IsFalse(run.HasListener(3));
        }

        [Test]
        public void DisconnectedRecipientsAreSkippedAtTrigger()
        {
            Def("p"); connected.Remove(2);
            Assert.AreEqual(2, manager.Trigger("p", new ulong[] { 1, 2, 3 }, T()));
        }

        // ------------------------------------------------------------------ skip votes

        [Test]
        public void PersonalSkipByRecipientAloneEndsAsSkippedNotCompleted()
        {
            Def("a"); var run = Start("a"); ToSpeaking(run);
            Assert.AreEqual(HintVoteResult.AcceptedAndSkipped, manager.Vote(run.RunId, 1));
            Assert.AreEqual(HintRunState.Leaving, run.State);
            Assert.AreEqual(HintEndReason.Skipped, ended.Single().Reason);
            Assert.IsFalse(manager.IsTaskDone("a", 1), "skipping never counts as doing the task");
            Assert.AreEqual(0, taskEvents.Count);
        }

        [Test]
        public void VotesOutsideListeningStatesAreRefused()
        {
            Def("a"); var run = Start("a");
            Assert.AreEqual(HintVoteResult.WrongState, manager.Vote(run.RunId, 1), "still arriving");
            ToSpeaking(run); manager.Tick(10);
            Assert.AreEqual(HintVoteResult.UnknownRun, manager.Vote(run.RunId, 1), "run is gone");
            Assert.AreEqual(HintEndReason.Completed, ended.Single().Reason);
        }

        [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void TeamSkipNeedsEveryListenerAndOneVoteNeverSkips(int size)
        {
            Def("t", HintAudience.Team);
            var clients = Enumerable.Range(0, size).Select(i => (ulong)i).ToArray();
            var run = StartTeam("t", clients); ToSpeaking(run);
            for (int i = 0; i < size - 1; i++)
            {
                Assert.AreEqual(HintVoteResult.Accepted, manager.Vote(run.RunId, clients[i]));
                Assert.AreEqual(HintRunState.Speaking, run.State, "not unanimous yet after " + (i + 1) + " of " + size);
            }
            Assert.AreEqual(HintVoteResult.Duplicate, manager.Vote(run.RunId, clients[0]), "a repeated vote counts once");
            Assert.AreEqual(size - 1, run.VoteCount);
            Assert.AreEqual(HintVoteResult.AcceptedAndSkipped, manager.Vote(run.RunId, clients[size - 1]));
            Assert.AreEqual(1, ended.Count); Assert.AreEqual(HintEndReason.Skipped, ended[0].Reason);
        }

        [Test]
        public void MissingVotesNeverBlockNaturalCompletion()
        {
            Def("t", HintAudience.Team);
            var run = StartTeam("t", 0, 1, 2, 3); ToSpeaking(run);
            manager.Vote(run.RunId, 0); manager.Vote(run.RunId, 1);
            manager.Tick(4.1);
            Assert.AreEqual(HintRunState.Leaving, run.State);
            Assert.AreEqual(HintEndReason.Completed, ended.Single().Reason);
        }

        [Test]
        public void OldVoteForPreviousRunDoesNotSkipTheNewRun()
        {
            Def("a"); var first = Start("a"); ToSpeaking(first); manager.Tick(20);
            var second = Start("a"); ToSpeaking(second);
            Assert.AreEqual(HintVoteResult.UnknownRun, manager.Vote(first.RunId, 1));
            Assert.AreEqual(HintRunState.Speaking, second.State);
            Assert.IsFalse(second.HasVoted(1));
        }

        [Test]
        public void DisconnectedListenerIsRemovedAndRemainingUnanimityStands()
        {
            Def("t", HintAudience.Team);
            var run = StartTeam("t", 0, 1, 2); ToSpeaking(run);
            manager.Vote(run.RunId, 0); manager.Vote(run.RunId, 1);
            connected.Remove(2); manager.ClientDisconnected(2);
            Assert.AreEqual(1, removed.Count);
            Assert.AreEqual(HintEndReason.Skipped, ended.Single().Reason, "the two who wanted to skip are now everybody");
        }

        [Test]
        public void EveryListenerGoneCancelsTheRun()
        {
            Def("t", HintAudience.Team);
            var run = StartTeam("t", 1, 2); ToSpeaking(run);
            manager.ClientDisconnected(1); manager.ClientDisconnected(2);
            Assert.AreEqual(HintEndReason.Cancelled, ended.Single().Reason);
            Assert.AreEqual(HintRunState.Done, run.State);
        }

        // ------------------------------------------------------------------ queue

        [Test]
        public void SecondSpeechForOnePlayerWaitsAndStartsAfterTheFirstIsGone()
        {
            Def("a"); Def("b");
            var a = Start("a"); Assert.IsTrue(manager.TriggerFor("b", 1, T()));
            var b = manager.Runs.Single(r => r.EncounterId == "b");
            Assert.AreEqual(HintRunState.Queued, b.State);
            manager.Tick(20);
            Assert.AreEqual(HintRunState.Done, a.State);
            Assert.AreEqual(HintRunState.Arriving, b.State, "never two speeches at once, the next one starts when the first is gone");
        }

        [Test]
        public void DifferentPlayersRunTogether()
        {
            Def("a"); Def("b");
            var a = Start("a", 1); var b = Start("b", 2);
            Assert.AreEqual(HintRunState.Arriving, a.State); Assert.AreEqual(HintRunState.Arriving, b.State);
        }

        [Test]
        public void WaitingRunsAreOrderedByPriorityThenTriggerOrder()
        {
            Def("first", maxQueue: 1000f); Def("low", priority: 0, maxQueue: 1000f); Def("high", priority: 5, maxQueue: 1000f); Def("low2", priority: 0, maxQueue: 1000f);
            Start("first");
            manager.TriggerFor("low", 1, T()); manager.TriggerFor("low2", 1, T()); manager.TriggerFor("high", 1, T());
            var order = new List<string>(); manager.RunStarted += r => order.Add(r.EncounterId);
            for (int i = 0; i < 12; i++) manager.Tick(4);
            CollectionAssert.AreEqual(new[] { "high", "low", "low2" }, order);
        }

        [Test]
        public void TeamRunWaitsForEveryListenerAndBlocksLaterRunsBehindIt()
        {
            Def("solo"); Def("team", HintAudience.Team); Def("later");
            Start("solo", 2);
            var accepted = new List<HintRun>(); manager.Trigger("team", new ulong[] { 1, 2 }, T(), accepted);
            Assert.AreEqual(HintRunState.Queued, accepted[0].State, "client 2 is busy");
            manager.TriggerFor("later", 1, T());
            var later = manager.Runs.Single(r => r.EncounterId == "later");
            Assert.AreEqual(HintRunState.Queued, later.State, "must not jump ahead of the team run that is waiting for client 1 too");
            manager.Tick(30);
            Assert.AreNotEqual(HintRunState.Queued, accepted[0].State);
        }

        [Test]
        public void QueuedRunIsDroppedWhenItsTaskWasAlreadyDone()
        {
            Def("a"); Def("b");
            Start("a"); manager.TriggerFor("b", 1, T());
            manager.ReportTaskDone("b", 1);
            Assert.AreEqual(1, ended.Count);
            Assert.AreEqual("b", ended[0].EncounterId); Assert.AreEqual(HintEndReason.TaskDoneEarly, ended[0].Reason);
            Assert.AreEqual(1, started.Count, "never shown");
        }

        [Test]
        public void QueuedRunExpiresWhenItsMomentHasPassed()
        {
            Def("a"); Def("b", maxQueue: 5f);
            Start("a"); manager.TriggerFor("b", 1, T());
            manager.Tick(5.5);
            Assert.AreEqual(HintEndReason.Cancelled, ended.Single(e => e.EncounterId == "b").Reason);
        }

        [Test]
        public void RelevanceIsCheckedAgainRightBeforeStart()
        {
            Def("a"); Def("b"); bool relevant = true; manager.Relevance = r => r.EncounterId != "b" || relevant;
            Start("a"); manager.TriggerFor("b", 1, T()); relevant = false;
            manager.Tick(20);
            Assert.IsFalse(started.Any(r => r.EncounterId == "b"));
            Assert.AreEqual(HintEndReason.Cancelled, ended.Single(e => e.EncounterId == "b").Reason);
        }

        // ------------------------------------------------------------------ task done, cancel

        [Test]
        public void EarlyTaskLetsTheSpeechFinishAndSuppressesRepeats()
        {
            Def("a"); var run = Start("a"); ToSpeaking(run);
            Assert.IsTrue(manager.ReportTaskDone("a", 1));
            Assert.IsFalse(manager.ReportTaskDone("a", 1), "a duplicate packet changes nothing");
            Assert.AreEqual(1, taskEvents.Count, "no second reward or opening");
            Assert.AreEqual(HintRunState.Speaking, run.State, "speech ends in the usual order");
            manager.Tick(4.1);
            Assert.AreEqual(HintEndReason.Completed, ended.Single().Reason);
            CollectionAssert.AreEqual(new ulong[] { 1 }, ended[0].TaskDoneBy);
            manager.Tick(5);
            Assert.IsFalse(manager.TriggerFor("a", 1, T()), "stale repeat of a hint whose task is done is suppressed");
            manager.ResetEncounter("a");
            Assert.IsTrue(manager.TriggerFor("a", 1, T()));
        }

        [Test]
        public void EndOnTaskDoneEndsAsTaskDoneEarly()
        {
            Def("a", endOnTask: true); var run = Start("a"); manager.Tick(2.5);
            manager.ReportTaskDone("a", 1);
            Assert.AreEqual(HintRunState.Leaving, run.State);
            Assert.AreEqual(HintEndReason.TaskDoneEarly, ended.Single().Reason);
        }

        [Test]
        public void TeamEndOnTaskNeedsEveryListenerToHaveDoneIt()
        {
            Def("t", HintAudience.Team, endOnTask: true);
            var run = StartTeam("t", 1, 2); ToSpeaking(run);
            manager.ReportTaskDone("t", 1);
            Assert.AreEqual(HintRunState.Speaking, run.State);
            manager.ReportTaskDone("t", 2);
            Assert.AreEqual(HintEndReason.TaskDoneEarly, ended.Single().Reason);
        }

        [Test]
        public void TaskReportedBeforeAnyRunStillSuppressesAndFiresOnce()
        {
            Def("a");
            Assert.IsTrue(manager.ReportTaskDone("a", 1));
            Assert.IsFalse(manager.TriggerFor("a", 1, T()));
            Assert.IsTrue(manager.TriggerFor("a", 2, T()), "another player is unaffected");
        }

        [Test]
        public void CancelStopsEverythingAtOnceAndIsNotATaskOrSkip()
        {
            Def("a"); var run = Start("a"); ToSpeaking(run);
            Assert.AreEqual(1, manager.Cancel("a"));
            Assert.AreEqual(HintRunState.Done, run.State);
            Assert.AreEqual(HintEndReason.Cancelled, ended.Single().Reason);
            Assert.IsFalse(manager.IsTaskDone("a", 1));
            Assert.IsTrue(manager.TriggerFor("a", 1, T()), "cancel does not suppress");
        }

        [Test]
        public void CancelForOnePlayerKeepsTheTeamRunForTheOthers()
        {
            Def("t", HintAudience.Team);
            var run = StartTeam("t", 1, 2, 3); ToSpeaking(run);
            Assert.AreEqual(1, manager.CancelFor("t", 2));
            Assert.AreEqual(HintRunState.Speaking, run.State);
            CollectionAssert.AreEquivalent(new ulong[] { 1, 3 }, run.Listeners.ToArray());
            Assert.AreEqual(2, removed[0].Item2);
            Assert.AreEqual(0, ended.Count);
            // the freed player can get another hint at once
            Def("other");
            Assert.IsTrue(manager.TriggerFor("other", 2, T()));
            Assert.AreEqual(HintRunState.Arriving, manager.Runs.Single(r => r.EncounterId == "other").State);
        }

        [Test]
        public void CancelForPersonalRunCancelsIt()
        {
            Def("a"); Start("a"); manager.CancelFor("a", 1);
            Assert.AreEqual(HintEndReason.Cancelled, ended.Single().Reason);
        }

        [Test]
        public void CancelAndResetRemoveARunThatIsAlreadyLeavingWithoutEndingItTwice()
        {
            Def("a"); var run = Start("a"); ToSpeaking(run); manager.Tick(4.1);
            Assert.AreEqual(HintRunState.Leaving, run.State);
            Assert.IsFalse(manager.TriggerFor("a", 1, T()), "the raven is still leaving");
            manager.ResetAll();
            Assert.AreEqual(HintRunState.Done, run.State);
            Assert.AreEqual(1, ended.Count, "the reason was decided once and stays");
            Assert.AreEqual(1, finished.Count);
            Assert.IsTrue(manager.TriggerFor("a", 1, T()), "after a restore the encounter is triggerable again");
        }

        [Test]
        public void ResetAllCancelsRunsAndForgetsProgress()
        {
            Def("a"); Def("b"); Start("a"); manager.ReportTaskDone("b", 1);
            manager.ResetAll();
            Assert.AreEqual(0, manager.Runs.Count);
            Assert.IsTrue(manager.TriggerFor("b", 1, T()));
        }

        // ------------------------------------------------------------------ client sets (admission, visibility)

        [Test]
        public void ClientSetPersonalAdmissionDoesNotLeakToOthers()
        {
            var set = new HintClientSet();
            Assert.IsTrue(set.Add(1)); Assert.IsFalse(set.Add(1), "idempotent");
            Assert.IsTrue(set.Has(1)); Assert.IsFalse(set.Has(2));
        }

        [Test]
        public void ClientSetTeamOpensForEveryoneAndRevokeExcludesOne()
        {
            var set = new HintClientSet();
            Assert.IsTrue(set.AddAll()); Assert.IsFalse(set.AddAll());
            Assert.IsTrue(set.Has(1) && set.Has(99), "late joiners are inside too");
            Assert.IsTrue(set.Remove(2)); Assert.IsFalse(set.Remove(2));
            Assert.IsFalse(set.Has(2)); Assert.IsTrue(set.Has(1));
            Assert.IsTrue(set.Add(2)); Assert.IsTrue(set.Has(2));
            Assert.IsTrue(set.Clear()); Assert.IsFalse(set.Has(1)); Assert.IsFalse(set.Clear());
        }

        [Test]
        public void ClientSetForgetDropsALeaverWithoutChangingOthers()
        {
            var set = new HintClientSet(); set.Add(1); set.Add(2);
            Assert.IsTrue(set.Forget(1)); Assert.IsFalse(set.Has(1)); Assert.IsTrue(set.Has(2));
        }

        // ------------------------------------------------------------------ signals

        private static HintSignalData Signal(string id, HintSignalCondition completion = default, bool removeOnCompletion = true, HintClientSet recipients = null)
            => new HintSignalData { Id = id, TargetId = "target." + id, Anchor = new Vector3(1, 2, 3), Completion = completion, RemoveOnCompletion = removeOnCompletion, Recipients = recipients };

        [Test]
        public void SignalRegistryStatesFollowActivityCompletionAndRemoval()
        {
            var registry = new HintSignalRegistry();
            registry.Register(Signal("s", HintSignalCondition.TaskDone("enc")));
            Assert.AreEqual(HintSignalState.Inactive, registry.GetState("s", 1));
            Assert.IsTrue(registry.SetActive("s", 1, true)); Assert.IsFalse(registry.SetActive("s", 1, true));
            Assert.AreEqual(HintSignalState.Active, registry.GetState("s", 1));
            Assert.AreEqual(HintSignalState.Inactive, registry.GetState("s", 2), "personal activity");
            Assert.AreEqual(1, registry.NotifyTaskDone("enc", 1));
            Assert.AreEqual(HintSignalState.Removed, registry.GetState("s", 1));
            Assert.AreEqual(0, registry.NotifyTaskDone("enc", 1), "repeat does nothing");
            Assert.IsTrue(registry.Reopen("s", 1));
            Assert.AreEqual(HintSignalState.Active, registry.GetState("s", 1));
        }

        [Test]
        public void SignalKeepsCompletedStateWhenRemovalIsOff()
        {
            var registry = new HintSignalRegistry();
            registry.Register(Signal("s", HintSignalCondition.BarrierAdmitted("b"), removeOnCompletion: false));
            registry.SetActiveAll("s", true);
            registry.NotifyBarrierAdmitted("b", 1);
            Assert.AreEqual(HintSignalState.Completed, registry.GetState("s", 1));
            Assert.AreEqual(HintSignalState.Active, registry.GetState("s", 2));
        }

        [Test]
        public void SignalRecipientsLimitWhoEverSeesIt()
        {
            var recipients = new HintClientSet(); recipients.Add(1);
            var registry = new HintSignalRegistry();
            registry.Register(Signal("s", recipients: recipients)); registry.SetActiveAll("s", true);
            Assert.AreEqual(HintSignalState.Active, registry.GetState("s", 1));
            Assert.AreEqual(HintSignalState.Inactive, registry.GetState("s", 2));
        }

        [Test]
        public void SignalIntensityIsClampedAndIgnoresNonsense()
        {
            var registry = new HintSignalRegistry(); registry.Register(Signal("s"));
            Assert.IsTrue(registry.SetIntensity("s", .4f)); Assert.IsFalse(registry.SetIntensity("s", .4f));
            registry.SetIntensity("s", 7f); Assert.AreEqual(1f, registry.GetIntensity("s"));
            Assert.IsFalse(registry.SetIntensity("s", float.NaN)); Assert.AreEqual(1f, registry.GetIntensity("s"));
        }

        [Test]
        public void MapSinkReceivesCurrentDataOnceThenOnlyChanges()
        {
            var registry = new HintSignalRegistry();
            registry.Register(Signal("s", HintSignalCondition.TaskDone("enc"))); registry.SetActive("s", 1, true);
            var sink = new HintSignalRecordingSink();
            registry.AddSink(sink, 1);
            Assert.AreEqual(1, sink.History.Count, "replay of the current state");
            Assert.AreEqual("target.s", sink.History[0].TargetId); Assert.AreEqual(new Vector3(1, 2, 3), sink.History[0].Anchor);
            registry.SetActive("s", 1, true); Assert.AreEqual(1, sink.History.Count, "no change, no message");
            registry.SetIntensity("s", .5f); registry.NotifyTaskDone("enc", 1);
            Assert.AreEqual(HintSignalState.Removed, sink.StateOf("s"));
            Assert.AreEqual(3, sink.History.Count);
            var other = new HintSignalRecordingSink(); registry.AddSink(other, 2);
            Assert.AreEqual(HintSignalState.Inactive, other.StateOf("s"), "another player's sink sees another state");
        }

        // ------------------------------------------------------------------ replication codec

        [Test]
        public void ReplicationRoundTripKeepsBarriersTextsAndSignals()
        {
            var server = new HintStateModel();
            server.Barrier("b").Add(1); server.Barrier("team").AddAll(); server.Barrier("team").Remove(2);
            server.Text("t").AddAll();
            server.Signals.Register(Signal("s", HintSignalCondition.TaskDone("e")));
            server.Signals.SetActive("s", 3, true); server.Signals.SetIntensity("s", .25f); server.Signals.Complete("s", 3);
            var entries = new List<HintStateEntry>(); HintReplication.Encode(server, entries);

            var client = new HintStateModel(); client.Signals.Register(Signal("s", HintSignalCondition.TaskDone("e")));
            HintReplication.Decode(entries, client);
            Assert.IsTrue(client.Barrier("b").Has(1)); Assert.IsFalse(client.Barrier("b").Has(2));
            Assert.IsTrue(client.Barrier("team").Has(1)); Assert.IsFalse(client.Barrier("team").Has(2)); Assert.IsTrue(client.Barrier("team").Has(77));
            Assert.IsTrue(client.Text("t").Has(5));
            Assert.AreEqual(HintSignalState.Removed, client.Signals.GetState("s", 3));
            Assert.AreEqual(.25f, client.Signals.GetIntensity("s"), 1e-5f);
            // a second decode of fewer entries clears what is gone
            server.Barrier("b").Clear(); HintReplication.Encode(server, entries); HintReplication.Decode(entries, client);
            Assert.IsFalse(client.Barrier("b").Has(1));
        }

        [Test]
        public void ReplicationDiffIsMinimal()
        {
            var a = new HintStateEntry { Domain = 1, Op = 1, Id = "x", Client = 1 };
            var b = new HintStateEntry { Domain = 1, Op = 1, Id = "x", Client = 2 };
            var c = new HintStateEntry { Domain = 2, Op = 0, Id = "y" };
            var remove = new List<HintStateEntry>(); var add = new List<HintStateEntry>();
            HintReplication.Diff(new[] { a, b }, new[] { b, c }, remove, add);
            CollectionAssert.AreEqual(new[] { a }, remove); CollectionAssert.AreEqual(new[] { c }, add);
            HintReplication.Diff(new[] { a }, new[] { a }, remove, add);
            Assert.AreEqual(0, remove.Count + add.Count);
        }

        // ------------------------------------------------------------------ geometry and ids

        private static readonly Vector3 BoxCentre = new Vector3(0, 1.2f, 10), BoxHalf = new Vector3(1.5f, 1.2f, .15f);

        [Test]
        public void BoxContainsAndSegmentCatchesFastMovesThatSkipTheBox()
        {
            Assert.IsTrue(HintBarrierMath.Contains(BoxCentre, Quaternion.identity, BoxHalf, new Vector3(0, 1, 10.1f)));
            Assert.IsFalse(HintBarrierMath.Contains(BoxCentre, Quaternion.identity, BoxHalf, new Vector3(0, 1, 11f)));
            Assert.IsTrue(HintBarrierMath.Contains(BoxCentre, Quaternion.identity, BoxHalf, new Vector3(0, 1, 10.3f), .2f));
            Assert.IsTrue(HintBarrierMath.SegmentTouches(BoxCentre, Quaternion.identity, BoxHalf, new Vector3(0, 1, 9f), new Vector3(0, 1, 11f)), "jumped over the thin box between two samples");
            Assert.IsFalse(HintBarrierMath.SegmentTouches(BoxCentre, Quaternion.identity, BoxHalf, new Vector3(0, 1, 9f), new Vector3(0, 1, 9.5f)));
            Assert.IsFalse(HintBarrierMath.SegmentTouches(BoxCentre, Quaternion.identity, BoxHalf, new Vector3(5, 1, 9f), new Vector3(5, 1, 11f)), "passes beside the door");
        }

        [Test]
        public void RotatedBoxIsTestedInItsOwnSpace()
        {
            float half = Mathf.PI / 4f; var rotation = new Quaternion(0, Mathf.Sin(half), 0, Mathf.Cos(half)); // 90 degrees about Y
            var centre = new Vector3(10, 1.2f, 0);
            Assert.IsTrue(HintBarrierMath.SegmentTouches(centre, rotation, BoxHalf, new Vector3(9f, 1, 0), new Vector3(11f, 1, 0)));
            Assert.IsFalse(HintBarrierMath.SegmentTouches(centre, rotation, BoxHalf, new Vector3(9f, 1, 5), new Vector3(11f, 1, 5)));
        }

        [Test]
        public void ServerCorrectsOnlyPlayersWhoWereSafeBeforeTheCrossing()
        {
            var before = new Vector3(0, 0, 9); var after = new Vector3(0, 0, 11);
            Assert.IsTrue(HintBarrierMath.MustCorrect(BoxCentre, Quaternion.identity, BoxHalf, before, true, after));
            Assert.IsFalse(HintBarrierMath.MustCorrect(BoxCentre, Quaternion.identity, BoxHalf, before, false, after), "a player who started inside is exempt");
            Assert.IsFalse(HintBarrierMath.MustCorrect(BoxCentre, Quaternion.identity, BoxHalf, before, true, new Vector3(0, 0, 9.4f)));
        }

        [Test]
        public void PathHasLengthEndpointsAndPassesTheWaypoints()
        {
            var straight = HintPath.FromWaypoints(new[] { Vector3.zero, new Vector3(0, 0, 10) }, .5f, false);
            Assert.AreEqual(10f, straight.Length, .01f);
            Assert.AreEqual(Vector3.zero, straight.Sample(-5f, out _));
            Assert.AreEqual(new Vector3(0, 0, 10), straight.Sample(99f, out var tangent));
            Assert.AreEqual(Vector3.forward, tangent);
            var curve = HintPath.FromWaypoints(new[] { Vector3.zero, new Vector3(5, 3, 5), new Vector3(10, 0, 0) });
            Assert.AreEqual(Vector3.zero, curve.Start); Assert.AreEqual(new Vector3(10, 0, 0), curve.End);
            float best = float.MaxValue;
            for (float d = 0; d <= curve.Length; d += .05f) best = Mathf.Min(best, Vector3.Distance(curve.Sample(d, out _), new Vector3(5, 3, 5)));
            Assert.Less(best, .15f, "the smooth path goes through the middle waypoint");
        }

        [Test]
        public void IdsMustFitTheNetworkString()
        {
            Assert.IsTrue(HintIds.IsValid("lab.personal")); Assert.IsFalse(HintIds.IsValid("")); Assert.IsFalse(HintIds.IsValid(new string('я', 40)));
            Assert.Throws<ArgumentException>(() => manager.Register(new HintEncounterDef { Id = "" }));
        }

        [Test]
        public void ExplicitLineSecondsWinOverAnyGuess()
        {
            Assert.AreEqual(2.5f, HintAudio.LineSeconds(new HintLineDef { Text = "any", Seconds = 2.5f }), 1e-5f);
        }
    }
}
