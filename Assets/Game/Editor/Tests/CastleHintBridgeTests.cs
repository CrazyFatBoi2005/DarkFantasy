using System;
using System.Collections.Generic;
using System.Linq;
using DarkFantasy.Castle;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    /// <summary>The teaching glue as pure logic: which event drives which hint object for which player, with a recording port and a fake progress.</summary>
    public class CastleHintBridgeTests
    {
        private sealed class Port : IHintPort
        {
            public readonly List<string> Calls = new List<string>();
            public readonly Dictionary<string, string> Texts = new Dictionary<string, string>();
            public Func<string, ulong, bool> Admitted, Done;
            public bool TriggerFor(string id, ulong c) { Calls.Add($"trigger {id} {c}"); return true; }
            public bool TriggerTeam(string id) { Calls.Add("team " + id); return true; }
            public void ReportTaskDone(string id, ulong c) => Calls.Add($"done {id} {c}");
            public void ShowText(string id, ulong c) => Calls.Add($"show {id} {c}");
            public void HideText(string id, ulong c) => Calls.Add($"hide {id} {c}");
            public void HideTextAll(string id) => Calls.Add("hideall " + id);
            public void ShowTextAll(string id) => Calls.Add("showall " + id);
            public void SetText(string id, string text) { Texts[id] = text; Calls.Add("text " + id); }
            public void SetSignal(string id, ulong c, bool on) => Calls.Add($"signal {id} {c} {on}");
            public void SetSignalAll(string id, bool on) => Calls.Add($"signalall {id} {on}");
            public void Admit(string id, ulong c) => Calls.Add($"admit {id} {c}");
            public void Revoke(string id, ulong c) => Calls.Add($"revoke {id} {c}");
            public void AdmitTeam(string id) => Calls.Add("admitteam " + id);
            public void ResetBarrier(string id) => Calls.Add("reset " + id);
            public void ApplyProgress(Func<string, ulong, bool> a, Func<string, ulong, bool> d) { Admitted = a; Done = d; Calls.Add("apply"); }
        }

        private sealed class Progress : ICastleHintProgress
        {
            public List<ulong> Ids = new List<ulong> { 10, 11 };
            public Dictionary<ulong, int> Corridors = new Dictionary<ulong, int> { { 10, 0 }, { 11, 1 } };
            public HashSet<(ulong, TutorialStep)> Done = new HashSet<(ulong, TutorialStep)>(), Entered = new HashSet<(ulong, TutorialStep)>();
            public HashSet<ulong> Picks = new HashSet<ulong>(), InOrbRoomSet = new HashSet<ulong>(), InsideOrb = new HashSet<ulong>(), Awaited = new HashSet<ulong>();
            public Dictionary<(ulong, TutorialStep), int> Stages = new Dictionary<(ulong, TutorialStep), int>();
            public HashSet<(ulong, TutorialStep)> TimedOut = new HashSet<(ulong, TutorialStep)>();
            public Dictionary<(ulong, TutorialStep), int> MistakeCount = new Dictionary<(ulong, TutorialStep), int>();
            public bool Dialogue, Hall = true, Exit;
            public int Gathered, Total = 2;
            public IReadOnlyList<ulong> Players => Ids;
            public int CorridorOf(ulong c) => Corridors.TryGetValue(c, out int k) ? k : -1;
            public bool TryOwner(int corridor, out ulong c) { foreach (var p in Corridors) if (p.Value == corridor && Ids.Contains(p.Key)) { c = p.Key; return true; } c = 0; return false; }
            public bool StepDone(ulong c, TutorialStep s) => Done.Contains((c, s));
            public bool PassOpen(int corridor, TutorialStep s) => TryOwner(corridor, out var o) && Done.Contains((o, s));
            public bool HasEntered(ulong c, TutorialStep s) => Entered.Contains((c, s));
            public bool HasFirstPick(ulong c) => Picks.Contains(c);
            public int Mistakes(ulong c, TutorialStep s) => MistakeCount.TryGetValue((c, s), out int n) ? n : 0;
            public bool GroupDialogueDone => Dialogue;
            public bool HallGateOpen => Hall;
            public bool GateOpen => Exit;
            public bool InOrbRoom(ulong c) => InOrbRoomSet.Contains(c);
            public bool InOrb(ulong c) => InsideOrb.Contains(c);
            public int Stage(ulong c, TutorialStep s) => Stages.TryGetValue((c, s), out int n) ? n : 0;
            public bool MistakeTimedOut(ulong c, TutorialStep s) => TimedOut.Contains((c, s));
            public void HallCount(out int g, out int t, List<ulong> awaited) { g = Gathered; t = Total; awaited.Clear(); awaited.AddRange(Awaited); }
            public string PlayerLabel(ulong c) => "Player " + (c + 1);
            public CastleKeyNames Keys => CastleKeyNames.Default;
        }

        private Port port; private Progress progress; private CastleHintBridge bridge;
        private double clock;

        [SetUp] public void SetUp() { port = new Port(); progress = new Progress(); clock = 100; bridge = new CastleHintBridge(port, progress, () => clock); }

        [Test]
        public void AHostSpawnedAtTheFirstObstacleGetsItsEncounterExactlyOnceNoMatterHowTheEventArrives()
        {
            // The controller marked the first obstacle entered at placement, before this glue existed: the event was lost.
            progress.Entered.Add((10, TutorialStep.Jump));
            bridge.Resync();
            Assert.AreEqual(0, port.Calls.Count(c => c.StartsWith("trigger")), "A resync alone never plays a raven");
            bridge.CatchUp();
            Assert.AreEqual(1, port.Calls.Count(c => c == "trigger castle.c1.jump 10"), "The catch-up starts the first lesson");
            Assert.IsFalse(port.Calls.Any(c => c.StartsWith("trigger castle.c2")), "The other player has not arrived");
            bridge.CatchUp();
            bridge.OnObstacleEntered(10, TutorialStep.Jump);          // the live event arriving as well
            Assert.AreEqual(1, port.Calls.Count(c => c.StartsWith("trigger")), "Exactly once");
        }

        [Test]
        public void ALiveEventBeforeTheCatchUpAlsoStartsItOnlyOnce()
        {
            progress.Entered.Add((10, TutorialStep.Jump));
            bridge.OnObstacleEntered(10, TutorialStep.Jump);
            bridge.CatchUp();
            Assert.AreEqual(1, port.Calls.Count(c => c == "trigger castle.c1.jump 10"));
        }

        [Test]
        public void ACatchUpNeverReplaysAFinishedLesson()
        {
            progress.Entered.Add((10, TutorialStep.Jump)); progress.Done.Add((10, TutorialStep.Jump));
            bridge.Resync(); bridge.CatchUp();
            Assert.IsFalse(port.Calls.Any(c => c.StartsWith("trigger castle.c1.jump")));
        }

        [Test]
        public void ThePickUpRavenIsShortAndTheTorchHintIsOnlyForAnOccupiedHand()
        {
            var k = CastleKeyNames.Default;
            Assert.AreEqual("See the stone? Take it and put it down on the circle. You will work out the rest.", CastleHintLines.RavenIntro(TutorialStep.PickupThrow, k));
            StringAssert.DoesNotContain("torch", CastleHintLines.RavenIntro(TutorialStep.PickupThrow, k), "The torch is mentioned only by the hint that is shown when the hand really holds something");
            StringAssert.Contains("torch", CastleHintLines.HandBusy(k));
            StringAssert.DoesNotContain("torch", CastleHintLines.Control(TutorialStep.PickupThrow, k));
        }

        [Test]
        public void ThePickUpLessonShowsOneStationAtATimeAndAcknowledgesEveryStage()
        {
            bridge.OnObstacleEntered(10, TutorialStep.PickupThrow);
            CollectionAssert.Contains(port.Calls, "show castle.c1.throw.text 10");
            StringAssert.Contains("Take", port.Texts["castle.c1.throw.text"]);
            Assert.IsFalse(port.Calls.Any(c => c.StartsWith("show castle.c1.throw.text2") || c.StartsWith("show castle.c1.throw.text3")), "Only the stone station at the start");

            port.Calls.Clear();
            bridge.OnStageChanged(10, TutorialStep.PickupThrow, 1);          // the stone was taken
            CollectionAssert.Contains(port.Calls, "show castle.c1.throw.text2 10");
            StringAssert.Contains("Put down on the circle", port.Texts["castle.c1.throw.text2"]);
            Assert.AreEqual("Taken.", port.Texts["castle.c1.throw.text"], "The finished station says so");
            Assert.IsFalse(port.Calls.Contains("hide castle.c1.throw.text 10"), "...and stays for a moment");
            clock += CastleHintLines.StageAckSeconds + .1;
            bridge.Tick(clock);
            CollectionAssert.Contains(port.Calls, "hide castle.c1.throw.text 10");

            port.Calls.Clear();
            bridge.OnStageChanged(10, TutorialStep.PickupThrow, 2);          // the stone was put down
            CollectionAssert.Contains(port.Calls, "show castle.c1.throw.text3 10");
            StringAssert.Contains("Throw", port.Texts["castle.c1.throw.text3"]);
            StringAssert.Contains("arc", port.Texts["castle.c1.throw.text3"], "Worded after the real feedback: an arc, not a bar");
            Assert.AreEqual("Put down.", port.Texts["castle.c1.throw.text2"]);

            port.Calls.Clear();
            bridge.OnStepCompleted(10, TutorialStep.PickupThrow);
            foreach (string id in new[] { "text", "text2", "text3" }) CollectionAssert.Contains(port.Calls, $"hide castle.c1.throw.{id} 10");
        }

        [Test]
        public void AMistakeInThePickUpLessonBringsTheFirstStationBackWithItsCorrection()
        {
            bridge.OnObstacleEntered(10, TutorialStep.PickupThrow);
            bridge.OnStageChanged(10, TutorialStep.PickupThrow, 1);
            port.Calls.Clear();
            bridge.OnMistake(10, TutorialStep.PickupThrow, 100);
            bridge.OnStageChanged(10, TutorialStep.PickupThrow, 0);          // the obstacle reset itself
            CollectionAssert.Contains(port.Calls, "show castle.c1.throw.text 10");
            CollectionAssert.Contains(port.Calls, "hide castle.c1.throw.text2 10");
            StringAssert.Contains("Try again", port.Texts["castle.c1.throw.text"], "The correction is not overwritten by the control text");
        }

        [Test]
        public void ArrivalTriggersOnlyThatPlayersEncounterTextAndSignal()
        {
            bridge.OnObstacleEntered(10, TutorialStep.Jump);
            CollectionAssert.Contains(port.Calls, "trigger castle.c1.jump 10");
            CollectionAssert.Contains(port.Calls, "show castle.c1.jump.text 10");
            CollectionAssert.Contains(port.Calls, "signal castle.c1.jump.sig 10 True");
            Assert.IsFalse(port.Calls.Any(c => c.Contains(" 11") || c.Contains("c2")), "The other player's corridor is untouched");
            Assert.AreEqual("Jump onto the ledge: [key:Space]", port.Texts["castle.c1.jump.text"], "The ledge only introduces the jump key");
        }

        [Test]
        public void TheSecretAndAnUnknownPlayerNeverStartAHint()
        {
            bridge.OnObstacleEntered(10, TutorialStep.Secret);
            bridge.OnObstacleEntered(99, TutorialStep.Jump);
            bridge.OnObstacleEntered(10, TutorialStep.InspectEquip);
            Assert.AreEqual(0, port.Calls.Count, "Secret is hidden, strangers have no corridor, the equip lesson starts with the purchase");
        }

        [Test]
        public void CompletionReportsTheTaskAndOpensOnlyThatPlayersBarrier()
        {
            bridge.OnObstacleEntered(10, TutorialStep.Crouch); bridge.OnObstacleEntered(11, TutorialStep.Crouch);
            port.Calls.Clear();
            bridge.OnStepCompleted(11, TutorialStep.Crouch);
            CollectionAssert.Contains(port.Calls, "done castle.c2.crouch 11");
            CollectionAssert.Contains(port.Calls, "admit castle.c2.crouch.gate 11");
            CollectionAssert.Contains(port.Calls, "hide castle.c2.crouch.text 11");
            Assert.IsFalse(port.Calls.Any(c => c.StartsWith("admit castle.c1")), "Player 10's barrier stays closed");
            port.Calls.Clear();
            bridge.OnStepCompleted(11, TutorialStep.Crouch);
            Assert.AreEqual(0, port.Calls.Count(c => c.StartsWith("admit")), "A duplicate completion admits nothing twice");
        }

        [Test]
        public void AMistakeCorrectsWithTextAndTheRavenReturnsOnlyOnTheSecondOne()
        {
            bridge.OnObstacleEntered(10, TutorialStep.Crouch);
            port.Calls.Clear();
            bridge.OnMistake(10, TutorialStep.Crouch, 100);
            Assert.AreEqual(CastleHintLines.Mistake(TutorialStep.Crouch, progress.Keys), port.Texts["castle.c1.crouch.text"]);
            Assert.IsFalse(port.Calls.Any(c => c.StartsWith("trigger")), "The first mistake does not call the raven");
            progress.MistakeCount[(10, TutorialStep.Crouch)] = 2;
            bridge.OnMistake(10, TutorialStep.Crouch, 101);
            Assert.AreEqual(1, port.Calls.Count(c => c == "trigger castle.c1.crouch 10"), "The second mistake lets the raven repeat once");
            progress.MistakeCount[(10, TutorialStep.Crouch)] = 3;
            bridge.OnMistake(10, TutorialStep.Crouch, 102);
            Assert.AreEqual(1, port.Calls.Count(c => c.StartsWith("trigger")), "Later mistakes never nag");
            bridge.Tick(102 + CastleHintLines.MistakeTextSeconds + 1);
            Assert.AreEqual(CastleHintLines.Control(TutorialStep.Crouch, progress.Keys), port.Texts["castle.c1.crouch.text"]);
        }

        [Test]
        public void TheMoatHintFollowsTheBasicJumpAndStaysOnARetry()
        {
            bridge.OnObstacleEntered(10, TutorialStep.Jump);
            CollectionAssert.Contains(port.Calls, "show castle.c1.jump.text 10");
            CollectionAssert.DoesNotContain(port.Calls, "show castle.c1.jump.text2 10");

            port.Calls.Clear();
            bridge.OnStageChanged(10, TutorialStep.Jump, 1);
            CollectionAssert.Contains(port.Calls, "hide castle.c1.jump.text 10");
            CollectionAssert.Contains(port.Calls, "show castle.c1.jump.text2 10");
            Assert.AreEqual(CastleHintLines.Control2(TutorialStep.Jump, progress.Keys), port.Texts["castle.c1.jump.text2"]);

            progress.MistakeCount[(10, TutorialStep.Jump)] = 2;
            port.Calls.Clear();
            bridge.OnMistake(10, TutorialStep.Jump, 100);
            Assert.AreEqual(CastleHintLines.Mistake(TutorialStep.Jump, progress.Keys), port.Texts["castle.c1.jump.text2"]);
            Assert.IsFalse(port.Calls.Any(c => c.StartsWith("trigger")), "A moat retry does not repeat the ledge introduction");
            bridge.Tick(100 + CastleHintLines.MistakeTextSeconds + 1);
            Assert.AreEqual(CastleHintLines.Control2(TutorialStep.Jump, progress.Keys), port.Texts["castle.c1.jump.text2"]);
        }

        [Test]
        public void TheExitTextNamesWhatIsMissingAndForWhom()
        {
            progress.Picks.Add(10);
            bridge.Tick(1);
            StringAssert.Contains("Player 12", port.Texts[CastleHintIds.ExitText]);
            StringAssert.DoesNotContain("Player 11", port.Texts[CastleHintIds.ExitText]);
            progress.Picks.Add(11); progress.Hall = false;
            bridge.Tick(2);
            StringAssert.Contains("talk", port.Texts[CastleHintIds.ExitText]);
            progress.Hall = true; progress.Exit = true;
            bridge.Tick(3);
            Assert.AreEqual("The exit is open. The portal is behind the door.", port.Texts[CastleHintIds.ExitText]);
            Assert.AreEqual("Still to take an item from the orb: Player 2, Player 3.", CastleHintLines.ExitText(new[] { "Player 2", "Player 3" }, false));
            Assert.AreEqual("Still to take an item from the orb: Player 2.\nFirst the group talk in the hall.", CastleHintLines.ExitText(new[] { "Player 2" }, true));
        }

        [Test]
        public void HallCountAndTeamBarriersFollowTheServerState()
        {
            progress.Gathered = 1; progress.Hall = false; progress.Awaited.Add(11);
            bridge.Tick(1);
            Assert.AreEqual("Gathered: 1/2\nWaiting for: Player 12", port.Texts[CastleHintIds.HallCount], "Names who is awaited");
            CollectionAssert.Contains(port.Calls, "signalall " + CastleHintIds.HallSignal + " True");
            CollectionAssert.Contains(port.Calls, "reset " + CastleHintIds.HallGate);
            progress.Gathered = 2; progress.Hall = true; progress.Awaited.Clear();
            bridge.Tick(2);
            Assert.AreEqual("Gathered: 2/2", port.Texts[CastleHintIds.HallCount]);
            CollectionAssert.Contains(port.Calls, "admitteam " + CastleHintIds.HallGate);
            progress.Exit = true;
            bridge.Tick(3);
            CollectionAssert.Contains(port.Calls, "admitteam " + CastleHintIds.ExitGate);
            progress.Exit = false;
            bridge.Tick(4);
            CollectionAssert.Contains(port.Calls, "reset " + CastleHintIds.ExitGate);
        }

        [Test]
        public void TheHallRavenIsTeamWideAndSkippedOnceTheDialogueIsDone()
        {
            bridge.OnHallGathered();
            CollectionAssert.Contains(port.Calls, "team " + CastleHintIds.Hall);
            port.Calls.Clear(); progress.Dialogue = true;
            bridge.OnHallGathered();
            Assert.AreEqual(0, port.Calls.Count);
        }

        [Test]
        public void OrbThenEquipLessonsFollowPlayerProgressOncePerPlayerAndTheEquipLessonWaitsUntilTheOrbIsLeft()
        {
            progress.InOrbRoomSet.Add(10);
            bridge.Tick(1); bridge.Tick(2);
            Assert.AreEqual(1, port.Calls.Count(c => c == "trigger " + CastleHintIds.OrbEncounter(0) + " 10"), "Orb lesson once");
            Assert.IsFalse(port.Calls.Any(c => c.Contains(CastleHintIds.OrbEncounter(1))), "Only the player in the orb room");
            progress.Picks.Add(10); progress.InsideOrb.Add(10);               // bought; the menu is still open
            bridge.Tick(3); bridge.Tick(4);
            CollectionAssert.Contains(port.Calls, "hide " + CastleHintIds.OrbText + " 10");
            Assert.IsFalse(port.Calls.Any(c => c.Contains("castle.c1.equip")), "No equip lesson while the shop menu is open");
            progress.InsideOrb.Remove(10);                                    // left the orb
            bridge.Tick(5); bridge.Tick(6);
            Assert.AreEqual(1, port.Calls.Count(c => c == "trigger castle.c1.equip 10"), "Equip lesson once, when the orb is left");
            StringAssert.Contains("Tab", port.Texts["castle.c1.equip.text"]);
            StringAssert.Contains("class", port.Texts["castle.c1.equip.text"], "The class is taught inside the equip lesson");
            StringAssert.Contains("R", port.Texts["castle.c1.equip.text"]);
        }

        [Test]
        public void TheEquipLessonEndsWithTheClosingLineAfterTheRewardToastHasHadItsMoment()
        {
            progress.Picks.Add(10);
            bridge.Tick(1);
            port.Calls.Clear();
            bridge.OnStepCompleted(10, TutorialStep.InspectEquip);
            Assert.IsFalse(port.Calls.Any(c => c.StartsWith("trigger")), "The raven waits for the toast");
            clock += CastleHintLines.RavenAfterToastSeconds + .1;
            bridge.Tick(clock);
            CollectionAssert.Contains(port.Calls, "trigger castle.c1.done 10");
            Assert.AreEqual("That is all. Lessons are over. Time to work.", CastleHintLines.RavenLinesFor("castle.c1.done", CastleKeyNames.Default)[0]);
        }

        [Test]
        public void TheNextRavenWaitsAboutASecondAfterAnyRewardToast()
        {
            bridge.OnObstacleEntered(10, TutorialStep.Jump); bridge.OnObstacleEntered(11, TutorialStep.Jump);
            port.Calls.Clear();
            bridge.OnStepCompleted(10, TutorialStep.Jump);                     // toast for player 10 at t=100
            bridge.OnObstacleEntered(10, TutorialStep.Crouch);
            CollectionAssert.Contains(port.Calls, "show castle.c1.crouch.text 10", "The control text does not wait");
            Assert.IsFalse(port.Calls.Any(c => c == "trigger castle.c1.crouch 10"), "The raven does");
            clock = 100.5; bridge.Tick(clock);
            Assert.IsFalse(port.Calls.Any(c => c == "trigger castle.c1.crouch 10"));
            clock = 101.2; bridge.Tick(clock);
            Assert.AreEqual(1, port.Calls.Count(c => c == "trigger castle.c1.crouch 10"));
            clock = 102; bridge.Tick(clock);
            Assert.AreEqual(1, port.Calls.Count(c => c == "trigger castle.c1.crouch 10"), "Once");
            bridge.OnStepCompleted(11, TutorialStep.Jump);
            port.Calls.Clear();
            bridge.OnObstacleEntered(10, TutorialStep.Skeleton);
            Assert.IsTrue(port.Calls.Any(c => c == "trigger castle.c1.skeleton 10"), "Another player's toast does not delay player 10");
        }

        [Test]
        public void TheSkeletonLessonSplitsItsRavenLineAndWorldTextAtTheMomentTheSkullComesOff()
        {
            var k = CastleKeyNames.Default;
            bridge.OnObstacleEntered(10, TutorialStep.Skeleton);
            Assert.AreEqual("Stand on the circle. I will take the head off myself.", CastleHintLines.RavenLinesFor("castle.c1.skeleton", k)[0]);
            Assert.AreEqual("Stand on the circle", port.Texts["castle.c1.skeleton.text"]);
            Assert.IsFalse(port.Calls.Any(c => c == "trigger castle.c1.skeleton.s2 10"));
            bridge.OnStageChanged(10, TutorialStep.Skeleton, 1);
            CollectionAssert.Contains(port.Calls, "trigger castle.c1.skeleton.s2 10");
            Assert.AreEqual("Now roll to the body: W A S D, jump with Space. Next to the body, press E.", CastleHintLines.RavenLinesFor("castle.c1.skeleton.s2", k)[0]);
            StringAssert.Contains("[key:W] [key:A] [key:S] [key:D]", port.Texts["castle.c1.skeleton.text"]);
            bridge.OnStageChanged(10, TutorialStep.Skeleton, 0);
            bridge.OnStageChanged(10, TutorialStep.Skeleton, 1);
            Assert.AreEqual(1, port.Calls.Count(c => c == "trigger castle.c1.skeleton.s2 10"), "The second line is spoken once");
        }

        [Test]
        public void TheSkeletonMistakeSaysTooLongOnlyForATimeoutAndRollAwayOnlyForARealRollAway()
        {
            bridge.OnObstacleEntered(10, TutorialStep.Skeleton);
            bridge.OnStageChanged(10, TutorialStep.Skeleton, 1);
            bridge.OnMistake(10, TutorialStep.Skeleton, 100);
            StringAssert.Contains("rolled away", port.Texts["castle.c1.skeleton.text"]);
            progress.TimedOut.Add((10, TutorialStep.Skeleton));
            bridge.OnMistake(10, TutorialStep.Skeleton, 200);
            Assert.AreEqual("Too slow. I put the skull back. Try again.", port.Texts["castle.c1.skeleton.text"]);
            bridge.Tick(200 + CastleHintLines.MistakeTextSeconds + 1);
            StringAssert.Contains("[key:W] [key:A] [key:S] [key:D]", port.Texts["castle.c1.skeleton.text"], "The text comes back as the skull-off text, not the circle text");
            progress.MistakeCount[(10, TutorialStep.Skeleton)] = 2;
            port.Calls.Clear();
            bridge.OnMistake(10, TutorialStep.Skeleton, 300);
            CollectionAssert.Contains(port.Calls, "trigger castle.c1.skeleton.s2 10");
            Assert.IsFalse(port.Calls.Contains("trigger castle.c1.skeleton 10"), "A second mistake with the skull loose never repeats 'stand on the circle'");
        }

        [Test]
        public void ASkippedSkeletonLessonHidesItsStuffOpensTheBarrierAndSaysOneLine()
        {
            bridge.OnStepSkipped(10, TutorialStep.Skeleton);
            CollectionAssert.Contains(port.Calls, "admit castle.c1.skeleton.gate 10");
            CollectionAssert.Contains(port.Calls, "hide castle.c1.skeleton.text 10");
            CollectionAssert.Contains(port.Calls, "signal castle.c1.skeleton.sig 10 False");
            Assert.AreEqual(1, port.Calls.Count(c => c == "trigger castle.c1.skip 10"));
            bridge.OnObstacleEntered(10, TutorialStep.Skeleton);
            Assert.AreEqual(1, port.Calls.Count(c => c.StartsWith("trigger")), "The lesson itself never starts");
        }

        [Test]
        public void TheFirstRavenOpensTheTutorialBeforeTheJumpLineAndTheHallLineHasASoloVariant()
        {
            var k = CastleKeyNames.Default;
            var first = CastleHintLines.RavenLinesFor("castle.c1.jump", k);
            Assert.AreEqual(2, first.Length);
            Assert.AreEqual("Awake? I speak through the raven now. Go forward.", first[0]);
            Assert.AreEqual("Try a jump onto the low ledge: Space.", first[1]);
            Assert.AreEqual(1, CastleHintLines.RavenLinesFor("castle.c1.jump", k, false, false).Length, "A repeated lesson does not greet again");
            Assert.AreEqual("Everyone is here at last. Go to the table in the middle. Talk: F.", CastleHintLines.RavenHall(k));
            Assert.AreEqual("Go to the table in the middle of the hall. Talk: F.", CastleHintLines.RavenHall(k, true));
            StringAssert.DoesNotContain("Everyone is here", CastleHintLines.RavenHall(k, true));
        }

        [Test]
        public void TheStealthWorldTextNamesTheKeyAndTheWaitingRule()
        {
            Assert.AreEqual("Sneak: hold [key:Ctrl]\nGo when he turns away", CastleHintLines.Control(TutorialStep.Stealth, CastleKeyNames.Default));
        }

        [Test]
        public void OneWordPerActionInEveryLine()
        {
            foreach (var row in CastleHintLines.All(CastleKeyNames.Default))
                foreach (string banned in new[] { "tap", "long press", "press and hold", "examine", "drop", "pick up", "TAB", "you must" })
                    StringAssert.DoesNotContain(banned.ToLowerInvariant(), row.Text.ToLowerInvariant().Replace("tab", "~"), row.Where + ": " + row.Text);
        }

        [Test]
        public void ATrainedPlayerWithoutACorridorIsNeverTaughtAgain()
        {
            progress.Corridors.Remove(10); progress.Picks.Add(10); progress.InOrbRoomSet.Add(10);
            bridge.Tick(1);
            Assert.IsFalse(port.Calls.Any(c => c.Contains(" 10")), "Veterans stay free");
        }

        [Test]
        public void ResyncSetsBarriersAndTasksFromRealProgressAndRestoresOnlyTheCurrentLesson()
        {
            progress.Done.Add((10, TutorialStep.Jump)); progress.Done.Add((10, TutorialStep.Crouch));
            progress.Entered.Add((10, TutorialStep.PickupThrow));
            progress.Picks.Add(11);
            bridge.Resync();
            Assert.IsTrue(port.Admitted("castle.c1.jump.gate", 10), "Finished obstacle: its owner is admitted");
            Assert.IsFalse(port.Admitted("castle.c1.jump.gate", 11), "Never for somebody else");
            Assert.IsFalse(port.Admitted("castle.c1.throw.gate", 10), "Unfinished obstacle stays closed");
            Assert.IsFalse(port.Admitted("castle.c2.jump.gate", 11));
            Assert.IsTrue(port.Admitted(CastleHintIds.HallGate, 10) && !port.Admitted(CastleHintIds.ExitGate, 10));
            Assert.IsTrue(port.Done("castle.c1.jump", 10), "Done lessons are not repeated");
            Assert.IsFalse(port.Done("castle.c1.throw", 10));
            Assert.IsTrue(port.Done(CastleHintIds.OrbEncounter(1), 11) && !port.Done(CastleHintIds.OrbEncounter(1), 10));
            Assert.IsFalse(port.Calls.Any(c => c.StartsWith("trigger")), "A resync never plays a raven");
            CollectionAssert.Contains(port.Calls, "show castle.c1.throw.text 10", "The lesson of the obstacle the player stands at is shown again");
            Assert.IsFalse(port.Calls.Any(c => c.StartsWith("show castle.c1.jump") || c.StartsWith("show castle.c1.crouch")));
            port.Calls.Clear();
            bridge.Tick(1);
            Assert.IsFalse(port.Calls.Any(c => c.StartsWith("trigger castle.c2") ), "No equip lesson is replayed for a player who already had the item");
        }

        [Test]
        public void ABarrierFollowsTheCorridorOwnerWhenItChangesHands()
        {
            progress.Done.Add((10, TutorialStep.Jump));
            bridge.Tick(1);
            CollectionAssert.Contains(port.Calls, "admit castle.c1.jump.gate 10");
            progress.Ids.Remove(10);
            bridge.Tick(2);
            CollectionAssert.Contains(port.Calls, "revoke castle.c1.jump.gate 10");
        }

        [Test]
        public void EveryLineIsShortInEnglishTellsAKeyAndStaysOutOfQuestWording()
        {
            var keys = CastleKeyNames.Default;
            foreach (var row in CastleHintLines.All(keys))
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(row.Text), row.Where);
                if (row.Where.StartsWith("raven"))
                {
                    int sentences = row.Text.Split(new[] { ". ", "! ", "? " }, StringSplitOptions.RemoveEmptyEntries).Length;
                    Assert.LessOrEqual(sentences, 3, "At most three short sentences: " + row.Text);
                    Assert.IsFalse(row.Text.Any(ch => ch >= '\u0410' && ch <= '\u044F'), "English: " + row.Text);
                }
                foreach (string banned in new[] { "task", "quest", "goal", "mission", "complete" })
                    StringAssert.DoesNotContain(banned, row.Text.ToLowerInvariant(), row.Where);
            }
            foreach (var step in new[] { TutorialStep.Jump, TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton, TutorialStep.Stealth, TutorialStep.InspectEquip })
            {
                Assert.LessOrEqual(CastleHintLines.Control(step, keys).Split('\n').Length, 2, "At most two lines per station: " + step);
                Assert.LessOrEqual(CastleHintLines.Control2(step, keys).Split('\n').Length, 2);
            }
            StringAssert.Contains("E", CastleHintLines.ControlStage(TutorialStep.Skeleton, keys, 1), "The skeleton station names the key once the skull is off");
            StringAssert.Contains("circle", CastleHintLines.Control(TutorialStep.Skeleton, keys), "...and how the body is taken apart: stand on the circle");
            foreach (var step in new[] { TutorialStep.Jump, TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton, TutorialStep.Stealth, TutorialStep.InspectEquip })
                Assert.IsTrue(CastleHintLines.Control(step, keys).Length > 0 && CastleHintLines.RavenIntro(step, keys).Length > 0, step.ToString());
        }

        [Test]
        public void KeyNamesComeFromTheOneBindingsTable()
        {
            var k = new CastleKeyNames { Move = "W A S D", Jump = "J", Sprint = "S2", Crouch = "C2", Take = "G", Throw = "T", Skeleton = "K", Inspect = "I", Equipment = "Q", Orb = "O", Dialogue = "D2", VoteYes = "Y", VoteNo = "N", Skip = "Z" };
            StringAssert.Contains("G", CastleHintLines.Control(TutorialStep.PickupThrow, k));
            StringAssert.Contains("[key:T]", CastleHintLines.Control2(TutorialStep.PickupThrow, k));
            StringAssert.Contains("[key:T]", CastleHintLines.Control3(TutorialStep.PickupThrow, k));
            StringAssert.Contains("press T briefly", CastleHintLines.HandBusy(k));
            StringAssert.Contains("C2", CastleHintLines.Control(TutorialStep.Crouch, k));
            StringAssert.Contains("O", CastleHintLines.OrbControl(k));
            StringAssert.Contains("D2", CastleHintLines.RavenHall(k));
            StringAssert.Contains("K", CastleHintLines.RavenSkullOff(k));
            StringAssert.Contains("Q", CastleHintLines.RavenIntro(TutorialStep.InspectEquip, k));
            Assert.AreEqual("Space", CastleControls.Name(UnityEngine.InputSystem.Key.Space));
            Assert.AreEqual("Ctrl", CastleControls.Name(UnityEngine.InputSystem.Key.LeftCtrl));
            Assert.AreEqual("E", CastleControls.Name(UnityEngine.InputSystem.Key.E));
        }

        [Test]
        public void IdsRoundTripAndFitTheDirectorsLimit()
        {
            for (int k = 0; k < CastleLayout.MaxCorridors; k++)
                foreach (var step in CastleLayout.CorridorOrder)
                {
                    Assert.IsTrue(CastleHintIds.TryParse(CastleHintIds.Gate(k, step), out int c, out var s, out bool gate) && c == k && s == step && gate);
                    Assert.IsTrue(CastleHintIds.TryParse(CastleHintIds.Encounter(k, step), out c, out s, out gate) && c == k && s == step && !gate);
                    Assert.LessOrEqual(System.Text.Encoding.UTF8.GetByteCount(CastleHintIds.Gate(k, step)), 60);
                }
        }
    }
}
