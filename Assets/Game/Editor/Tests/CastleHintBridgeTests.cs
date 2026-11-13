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
            public HashSet<ulong> Picks = new HashSet<ulong>(), InOrb = new HashSet<ulong>();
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
            public bool InOrbRoom(ulong c) => InOrb.Contains(c);
            public void HallCount(out int g, out int t) { g = Gathered; t = Total; }
            public string PlayerLabel(ulong c) => "Игрок " + (c + 1);
            public CastleKeyNames Keys => CastleKeyNames.Default;
        }

        private Port port; private Progress progress; private CastleHintBridge bridge;

        [SetUp] public void SetUp() { port = new Port(); progress = new Progress(); bridge = new CastleHintBridge(port, progress); }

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
        public void ThePickUpLessonAccountsForAHandHoldingATorch()
        {
            var k = CastleKeyNames.Default;
            StringAssert.Contains("факел", CastleHintLines.RavenIntro(TutorialStep.PickupThrow, k));
            StringAssert.Contains("поставь", CastleHintLines.Control(TutorialStep.PickupThrow, k));
        }

        [Test]
        public void ThePickUpLessonShowsItsSecondTextAtTheThrowLineAndHidesBothWhenDone()
        {
            bridge.OnObstacleEntered(10, TutorialStep.PickupThrow);
            CollectionAssert.Contains(port.Calls, "show castle.c1.throw.text 10");
            CollectionAssert.Contains(port.Calls, "show castle.c1.throw.text2 10");
            StringAssert.Contains("Бросок", port.Texts["castle.c1.throw.text2"]);
            bridge.OnStepCompleted(10, TutorialStep.PickupThrow);
            CollectionAssert.Contains(port.Calls, "hide castle.c1.throw.text2 10");
        }

        [Test]
        public void ArrivalTriggersOnlyThatPlayersEncounterTextAndSignal()
        {
            bridge.OnObstacleEntered(10, TutorialStep.Jump);
            CollectionAssert.Contains(port.Calls, "trigger castle.c1.jump 10");
            CollectionAssert.Contains(port.Calls, "show castle.c1.jump.text 10");
            CollectionAssert.Contains(port.Calls, "signal castle.c1.jump.sig 10 True");
            Assert.IsFalse(port.Calls.Any(c => c.Contains(" 11") || c.Contains("c2")), "The other player's corridor is untouched");
            StringAssert.Contains("Shift", port.Texts["castle.c1.jump.text"]);
            StringAssert.Contains("Пробел", port.Texts["castle.c1.jump.text"]);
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
            bridge.OnMistake(10, TutorialStep.Jump, 100);
            StringAssert.Contains("Разбег", port.Texts["castle.c1.jump.text"]);
            Assert.IsFalse(port.Calls.Any(c => c.StartsWith("trigger")), "The first mistake does not call the raven");
            progress.MistakeCount[(10, TutorialStep.Jump)] = 2;
            bridge.OnMistake(10, TutorialStep.Jump, 101);
            Assert.AreEqual(1, port.Calls.Count(c => c == "trigger castle.c1.jump 10"), "The second mistake lets the raven repeat once");
            progress.MistakeCount[(10, TutorialStep.Jump)] = 3;
            bridge.OnMistake(10, TutorialStep.Jump, 102);
            Assert.AreEqual(1, port.Calls.Count(c => c.StartsWith("trigger")), "Later mistakes never nag");
            bridge.Tick(102 + CastleHintLines.MistakeTextSeconds + 1);
            StringAssert.Contains("Прыжок", port.Texts["castle.c1.jump.text"], "The control text is back");
        }

        [Test]
        public void TheExitTextNamesWhatIsMissingAndForWhom()
        {
            progress.Picks.Add(10);
            bridge.Tick(1);
            StringAssert.Contains("Игрок 12", port.Texts[CastleHintIds.ExitText]);
            StringAssert.DoesNotContain("Игрок 11", port.Texts[CastleHintIds.ExitText]);
            progress.Picks.Add(11); progress.Hall = false;
            bridge.Tick(2);
            StringAssert.Contains("разговор", port.Texts[CastleHintIds.ExitText]);
            progress.Hall = true; progress.Exit = true;
            bridge.Tick(3);
            Assert.AreEqual("Выход открыт.", port.Texts[CastleHintIds.ExitText]);
            Assert.AreEqual("Ещё не взяли вещь в шаре: Игрок 2, Игрок 3.", CastleHintLines.ExitText(new[] { "Игрок 2", "Игрок 3" }, false));
            Assert.AreEqual("Ещё не взяли вещь в шаре: Игрок 2.\nСначала общий разговор в зале.", CastleHintLines.ExitText(new[] { "Игрок 2" }, true));
        }

        [Test]
        public void HallCountAndTeamBarriersFollowTheServerState()
        {
            progress.Gathered = 1; progress.Hall = false;
            bridge.Tick(1);
            Assert.AreEqual("Собрались: 1/2", port.Texts[CastleHintIds.HallCount]);
            CollectionAssert.Contains(port.Calls, "reset " + CastleHintIds.HallGate);
            progress.Gathered = 2; progress.Hall = true;
            bridge.Tick(2);
            Assert.AreEqual("Собрались: 2/2", port.Texts[CastleHintIds.HallCount]);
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
        public void OrbThenEquipLessonsFollowPlayerProgressOncePerPlayer()
        {
            progress.InOrb.Add(10);
            bridge.Tick(1); bridge.Tick(2);
            Assert.AreEqual(1, port.Calls.Count(c => c == "trigger " + CastleHintIds.OrbEncounter(0) + " 10"), "Orb lesson once");
            Assert.IsFalse(port.Calls.Any(c => c.Contains(CastleHintIds.OrbEncounter(1))), "Only the player in the orb room");
            progress.Picks.Add(10);
            bridge.Tick(3); bridge.Tick(4);
            Assert.AreEqual(1, port.Calls.Count(c => c == "trigger castle.c1.equip 10"), "Equip lesson after the first item, once");
            CollectionAssert.Contains(port.Calls, "hide " + CastleHintIds.OrbText + " 10");
            StringAssert.Contains("R", port.Texts["castle.c1.equip.text"]);
            StringAssert.Contains("Tab", port.Texts["castle.c1.equip.text"]);
        }

        [Test]
        public void ATrainedPlayerWithoutACorridorIsNeverTaughtAgain()
        {
            progress.Corridors.Remove(10); progress.Picks.Add(10); progress.InOrb.Add(10);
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
        public void EveryLineIsShortInRussianTellsAKeyAndStaysOutOfQuestWording()
        {
            var keys = CastleKeyNames.Default;
            foreach (var row in CastleHintLines.All(keys))
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(row.Text), row.Where);
                if (row.Where.StartsWith("raven"))
                {
                    int sentences = row.Text.Split(new[] { ". ", "! ", "? " }, StringSplitOptions.RemoveEmptyEntries).Length;
                    Assert.LessOrEqual(sentences, 2, "At most two short sentences: " + row.Text);
                    Assert.IsTrue(row.Text.Any(ch => ch >= 'А' && ch <= 'я'), "Russian: " + row.Text);
                }
                foreach (string banned in new[] { "задани", "квест", "цель", "миссия", "выполн" })
                    StringAssert.DoesNotContain(banned, row.Text.ToLowerInvariant(), row.Where);
            }
            foreach (var step in new[] { TutorialStep.Jump, TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton, TutorialStep.Stealth, TutorialStep.InspectEquip })
            {
                Assert.LessOrEqual(CastleHintLines.Control(step, keys).Split('\n').Length, 2, "At most two lines per station: " + step);
                Assert.LessOrEqual(CastleHintLines.Control2(step, keys).Split('\n').Length, 2);
            }
            StringAssert.Contains("E", CastleHintLines.Control(TutorialStep.Skeleton, keys), "The skeleton station names the keys");
            StringAssert.Contains("круг", CastleHintLines.Control(TutorialStep.Skeleton, keys), "...and how the body is taken apart: stand on the circle");
            foreach (var step in new[] { TutorialStep.Jump, TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton, TutorialStep.Stealth, TutorialStep.InspectEquip })
                Assert.IsTrue(CastleHintLines.Control(step, keys).Length > 0 && CastleHintLines.RavenIntro(step, keys).Length > 0, step.ToString());
        }

        [Test]
        public void KeyNamesComeFromTheOneBindingsTable()
        {
            var k = new CastleKeyNames { Move = "W A S D", Jump = "J", Sprint = "S2", Crouch = "C2", Take = "G", Skeleton = "K", Inspect = "I", Equipment = "Q", Orb = "O", Dialogue = "D2", VoteYes = "Y", VoteNo = "N", Skip = "Z" };
            StringAssert.Contains("G", CastleHintLines.Control(TutorialStep.PickupThrow, k));
            StringAssert.Contains("C2", CastleHintLines.Control(TutorialStep.Crouch, k));
            StringAssert.Contains("O", CastleHintLines.OrbControl(k));
            StringAssert.Contains("D2", CastleHintLines.RavenHall(k));
            Assert.AreEqual("Пробел", CastleControls.Name(UnityEngine.InputSystem.Key.Space));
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
