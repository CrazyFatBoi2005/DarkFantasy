using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DarkFantasy.Castle;
using DarkFantasy.Equipment;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    /// <summary>
    /// EditMode tests of the pure castle core: the card's acceptance table (section 8) including the 11 November change to checkpoints,
    /// the hidden-quest rule, mistakes, corridor allocation, newcomers and duplicate signals. No networking involved.
    /// </summary>
    public class CastleCoreTests
    {
        [Test]
        public void CastleEnglishResourcesUseStableKeysAndBindingArguments()
        {
            Assert.AreEqual("Necromancer", CastleLocale.Text("speaker.necromancer"));
            Assert.AreEqual("Crouch: hold [key:Ctrl]", CastleHintLines.Control(TutorialStep.Crouch, CastleKeyNames.Default));
            Assert.AreEqual("Crouch: hold [key:@Crouch|LeftCtrl]", CastleHintLines.Control(TutorialStep.Crouch, CastleKeyNames.WorldText));
            Assert.AreEqual("Buy · 25 [Enter]", CastleLocale.Format("shop.buy", 25, "Enter"));
        }

        private const ulong A = 1, B = 2, C = 3, D = 4;
        private CastleSessionState state;
        private Dictionary<ulong, EquipmentSnapshot> equipment;
        private int restoreCalls;
        private double clock;

        [SetUp]
        public void SetUp()
        {
            state = new CastleSessionState(CastleRules.Default());
            equipment = new Dictionary<ulong, EquipmentSnapshot>();
            restoreCalls = 0; clock = 100;
        }

        private static EquipmentSnapshot Own(params ushort[] ids)
        {
            var s = new EquipmentSnapshot { Version = EquipmentSnapshot.CurrentVersion };
            foreach (ushort id in ids) s.Owned |= 1UL << (id - 1);
            return s;
        }
        private EquipmentSnapshot Gear(ulong p) => equipment.TryGetValue(p, out var s) ? s : Own();
        private bool Grant(ulong p, ushort id) { var s = Gear(p); s.Owned |= 1UL << (id - 1); equipment[p] = s; return true; }
        private bool Restore(ulong p, EquipmentSnapshot s) { equipment[p] = s; restoreCalls++; return true; }
        private void Depart(params ulong[] players) => state.BeginDeparture(players, Gear);
        private bool Checkpoint(string id, params ulong[] players) => state.SaveCheckpoint(id, players, Gear);
        private RestoreReport Wipe(RestoreCause cause, params ulong[] present) => state.TryRestore(cause, clock += 10, present, Restore);
        private static int Owners(Dictionary<ulong, EquipmentSnapshot> world, ushort item)
        { int n = 0; foreach (var s in world.Values) if (s.Owns(item)) n++; return n; }

        // ------------------------------------------------------------------ rewards: one per quest per player, hidden quests

        [Test]
        public void StepRewardIsPaidOncePerStepPerPlayer()
        {
            Assert.IsTrue(state.TryReward(A, TutorialStep.PickupThrow, out int paid));
            Assert.AreEqual(15, paid);
            Assert.IsFalse(state.TryReward(A, TutorialStep.PickupThrow, out int again));
            Assert.AreEqual(0, again);
            Assert.AreEqual(15, state.Wallet.Balance(A), "Repeating a step does not farm currency");
            Assert.IsTrue(state.TryReward(B, TutorialStep.PickupThrow, out _), "Another player is paid for the same step");
            Assert.IsTrue(state.TryReward(A, TutorialStep.Stealth, out _), "Another step is paid separately");
            Assert.IsTrue(state.Progress.HasStep(A, TutorialStep.PickupThrow));
        }

        [Test]
        public void TutorialStepsAreNeverPaidAgainEvenDuringASortie()
        {
            state.TryReward(A, TutorialStep.Jump, out _);
            Depart(A);
            Assert.IsFalse(state.TryReward(A, TutorialStep.Jump, out _), "A veteran cannot farm tutorial steps in a sortie");
            Assert.AreEqual(10, state.Wallet.Balance(A));
        }

        [Test]
        public void EverySortieAwardIsOncePerKeyAndVanishesWithItsCheckpointSegment()
        {
            Depart(A);
            Assert.IsTrue(state.TryAward(A, "secret-1", 25));
            Assert.IsFalse(state.TryAward(A, "secret-1", 25), "Same key twice in a segment");
            Checkpoint("cp1", A);
            Assert.IsTrue(state.TryAward(A, "secret-2", 40));
            Wipe(RestoreCause.TeamWipe, A);
            Assert.AreEqual(25, state.Wallet.Balance(A), "The award earned after the checkpoint is gone, the earlier one stays");
            Assert.IsTrue(state.TryAward(A, "secret-2", 40), "It can be earned again after the return");
            Assert.IsFalse(state.TryAward(A, "secret-1", 25), "The award before the checkpoint stays claimed");
            Assert.AreEqual(65, state.Wallet.Balance(A));
        }

        [Test]
        public void AwardOutsideASortieIsRefused()
        {
            Assert.IsFalse(state.TryAward(A, "x", 10));
            Depart(A); state.EndSortieSuccess();
            Assert.IsFalse(state.TryAward(A, "x", 10));
        }

        [Test]
        public void QuestsAreHiddenNoTaskListStringIsExposed()
        {
            var banned = new[] { "task", "quest", "goal", "objective", "mission", "checklist", "to-do", "completed", "remaining" };
            foreach (string text in CastleText.AllFixedStrings())
                foreach (string word in banned)
                    StringAssert.DoesNotContain(word, text.ToLowerInvariant(), "Player-facing text must not read like a task list: " + text);
            string reward = CastleText.Reward(10, CastleText.DefaultCurrency).ToLowerInvariant();
            foreach (string name in Enum.GetNames(typeof(TutorialStep)))
                if (name != "None") StringAssert.DoesNotContain(name.ToLowerInvariant(), reward, "A reward line must not name the rewarded action");
        }

        [Test]
        public void ShopAndPlayerLinesSpeakInTyNameTheRealKeysAndUseLobbyNames()
        {
            foreach (string text in CastleText.AllFixedStrings())
                foreach (string formal in new[] { "the player", "the players", "one must", "users", "the user" })
                    StringAssert.DoesNotContain(formal, text.ToLowerInvariant() + " ", "Second person \"you\" everywhere: " + text);
            Assert.AreEqual("Choose one item. I will not let you out without it.", CastleText.ShopMandatory);
            StringAssert.Contains("(Esc)", CastleText.ShopDone, "The orb menu closes with Esc");
            StringAssert.Contains(CastleControls.Name(CastleControls.EquipmentKey), CastleText.ShopDone, "The equipment panel opens with Tab");
            Assert.AreEqual("Tab", CastleControls.Name(CastleControls.EquipmentKey));
            Assert.AreEqual("Player 2", CastleText.PlayerLabel(1), "Without a lobby name the label is Player N, like the dialogue's");
            Assert.AreEqual(DarkFantasy.Dialogue.DialogueNames.Of(3), CastleText.PlayerLabel(3), "The one source of player names");
        }

        [Test]
        public void NoPublicTextApiNamesAStepOrBuildsAChecklist()
        {
            foreach (var method in typeof(CastleText).GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                Assert.IsFalse(method.GetParameters().Any(p => p.ParameterType == typeof(TutorialStep)), method.Name + " takes a step");
                StringAssert.DoesNotContain("step", method.Name.ToLowerInvariant());
                StringAssert.DoesNotContain("quest", method.Name.ToLowerInvariant());
                StringAssert.DoesNotContain("task", method.Name.ToLowerInvariant());
            }
            Assert.IsNull(typeof(CastleText).GetMethod("StepName"), "The first build's step names are gone");
        }

        [Test]
        public void ShopNamesAreEllipsizedToFitTheirColumn()
        {
            Assert.AreEqual("Left Boot", CastleUi.Ellipsize("Left Boot", 26));
            string cut = CastleUi.Ellipsize("Charisma Amulet: vote weight 2 in group dialogue", 26);
            Assert.AreEqual(26, cut.Length);
            Assert.IsTrue(cut.EndsWith("…"));
            Assert.AreEqual("n…", CastleUi.Ellipsize("not", 2));
            StringAssert.Contains("need 30 more", CastleText.NeedMore(30));
        }

        // ------------------------------------------------------------------ order and rules

        [Test]
        public void ObstacleOrderIsJumpCrouchPickupSkeletonStealthAndEveryStepIsPayable()
        {
            CollectionAssert.AreEqual(new[] { TutorialStep.Jump, TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton, TutorialStep.Stealth },
                CastleLayout.CorridorOrder);
            var rules = CastleRules.Default();
            foreach (var step in CastleLayout.CorridorOrder) Assert.IsTrue(rules.TryStep(step, out _), step + " has no reward rule");
            Assert.IsTrue(rules.TryStep(TutorialStep.InspectEquip, out var inspect) && inspect.AfterShop);
            Assert.IsTrue(rules.TryStep(TutorialStep.Secret, out var secret) && secret.Secret);
            Assert.IsTrue(Enum.GetValues(typeof(TutorialStep)).Cast<TutorialStep>().All(s => (int)s < 8), "Steps are replicated as bits of one byte");
        }

        [Test]
        public void ObstacleEnteredIsReportedOncePerPlayerPerStep()
        {
            Assert.IsTrue(state.MarkObstacleEntered(A, TutorialStep.Jump));
            Assert.IsFalse(state.MarkObstacleEntered(A, TutorialStep.Jump));
            Assert.IsTrue(state.MarkObstacleEntered(B, TutorialStep.Jump));
            Assert.IsTrue(state.MarkObstacleEntered(A, TutorialStep.Crouch));
        }

        // ------------------------------------------------------------------ mistakes cost nothing

        [Test]
        public void AMistakeOnlyCountsAndNeverTouchesCurrencyStepsOrRewards()
        {
            state.TryReward(A, TutorialStep.Jump, out _);
            state.TryReward(A, TutorialStep.Crouch, out _);
            int balance = state.Wallet.Balance(A);
            byte mask = state.Progress.StepMask(A);
            int claims = state.Rewards.Count;
            Assert.AreEqual(1, state.RecordMistake(A, TutorialStep.PickupThrow));
            Assert.AreEqual(2, state.RecordMistake(A, TutorialStep.PickupThrow));
            Assert.AreEqual(balance, state.Wallet.Balance(A), "No currency lost");
            Assert.AreEqual(mask, state.Progress.StepMask(A), "No completed stage lost");
            Assert.AreEqual(claims, state.Rewards.Count, "No reward claim dropped, so nothing is paid twice either");
            Assert.AreEqual(2, state.Mistakes(A, TutorialStep.PickupThrow));
            Assert.AreEqual(0, state.Mistakes(B, TutorialStep.PickupThrow));
            Assert.IsFalse(state.TryReward(A, TutorialStep.Jump, out _), "A completed step stays paid-once after a later mistake");
            Assert.AreEqual(2, state.MistakesTotal(A));
        }

        // ------------------------------------------------------------------ shop and first pick

        [Test]
        public void OpeningTheMenuIsNotAPick()
        {
            state.Wallet.Earn(A, 60, "test");
            Assert.AreEqual(PurchaseStatus.Ok, state.Shop.Quote(A, 1, Own()), "The UI may offer the button");
            Assert.IsFalse(state.Progress.HasFirstPick(A), "Quoting or opening the menu never counts");
            Assert.IsFalse(state.Progress.Check(new[] { A }).Ready);
        }

        [Test]
        public void EveryoneMustPickBeforeTheTeamMayLeave()
        {
            var players = new[] { A, B, C };
            foreach (ulong p in players) state.Wallet.Earn(p, 60, "test");
            Assert.IsTrue(state.Shop.Purchase(A, 1, Gear(A), id => Grant(A, id)).Ok);
            Assert.IsTrue(state.Shop.Purchase(C, 2, Gear(C), id => Grant(C, id)).Ok);
            var check = state.Progress.Check(players);
            Assert.IsFalse(check.Ready);
            CollectionAssert.AreEqual(new[] { B }, check.MissingPick, "Names exactly who still has to pick");
            StringAssert.Contains("Player 3", CastleText.GateReason(check.MissingPick, false, CastleText.PlayerLabel));
            Assert.IsTrue(state.Shop.Purchase(B, 3, Gear(B), id => Grant(B, id)).Ok);
            Assert.IsTrue(state.Progress.Check(players).Ready);
            Assert.IsFalse(state.Progress.Check(Array.Empty<ulong>()).Ready, "An empty team cannot depart");
        }

        [Test]
        public void ANewcomerToATrainedGroupIsWaitedForAndTheOthersStayFree()
        {
            foreach (ulong p in new[] { A, B, C }) { state.Wallet.Earn(p, 60, "t"); state.Shop.Purchase(p, 1, Gear(p), id => Grant(p, id)); }
            Depart(A, B, C);
            Wipe(RestoreCause.TeamWipe, A, B, C);
            state.EndSortieReturned();
            Assert.IsTrue(state.Progress.Check(new[] { A, B, C }).Ready, "The trained group is free");
            var withNewcomer = state.Progress.Check(new[] { A, B, C, D });
            Assert.IsFalse(withNewcomer.Ready, "The exit waits for the newcomer");
            CollectionAssert.AreEqual(new[] { D }, withNewcomer.MissingPick, "Only the newcomer is missing");
            state.Wallet.Earn(D, 60, "t");
            Assert.IsTrue(state.Shop.Purchase(D, 2, Gear(D), id => Grant(D, id)).Ok);
            Assert.IsTrue(state.Progress.Check(new[] { A, B, C, D }).Ready);
        }

        [Test]
        public void OverspendIsRefusedWithoutChangingAnything()
        {
            state.Wallet.Earn(A, 10, "test");
            bool granted = false;
            var result = state.Shop.Purchase(A, 1, Gear(A), id => granted = true);
            Assert.AreEqual(PurchaseStatus.Insufficient, result.Status);
            Assert.IsFalse(granted);
            Assert.AreEqual(10, state.Wallet.Balance(A));
            Assert.IsFalse(state.Wallet.TrySpend(A, 11, "direct"));
            Assert.IsFalse(state.Progress.HasFirstPick(A));
        }

        [Test]
        public void BuyingAnOwnedItemIsRefused()
        {
            state.Wallet.Earn(A, 100, "test");
            equipment[A] = Own(2);
            var result = state.Shop.Purchase(A, 2, Gear(A), id => Grant(A, id));
            Assert.AreEqual(PurchaseStatus.AlreadyOwned, result.Status);
            Assert.AreEqual(100, state.Wallet.Balance(A));
            Assert.AreEqual(PurchaseStatus.UnknownOffer, state.Shop.Purchase(A, 40, Gear(A), id => true).Status);
        }

        [Test]
        public void FailedGrantRefundsAndDoesNotCountAsAPick()
        {
            state.Wallet.Earn(A, 60, "test");
            var result = state.Shop.Purchase(A, 1, Gear(A), id => false);
            Assert.AreEqual(PurchaseStatus.GrantFailed, result.Status);
            Assert.AreEqual(60, state.Wallet.Balance(A));
            Assert.IsFalse(state.Progress.HasFirstPick(A));
        }

        [Test]
        public void FirstItemIsRememberedOnceAndForgottenWithThePlayer()
        {
            Assert.AreEqual(0, state.FirstItem(A));
            state.SetFirstItem(A, 3); state.SetFirstItem(A, 5);
            Assert.AreEqual(3, state.FirstItem(A), "Only the first bought item counts");
            state.RemovePlayer(A);
            Assert.AreEqual(0, state.FirstItem(A));
        }

        [Test]
        public void InspectionIsRememberedPerPlayerAndForgottenOnLeave()
        {
            Assert.IsFalse(state.Progress.HasInspected(A));
            Assert.IsTrue(state.Progress.MarkInspected(A));
            Assert.IsFalse(state.Progress.MarkInspected(A), "Second report changes nothing");
            Assert.IsFalse(state.Progress.HasInspected(B));
            state.RemovePlayer(A);
            Assert.IsFalse(state.Progress.HasInspected(A));
        }

        // ------------------------------------------------------------------ economy rules

        [Test]
        public void CharismaIsUnaffordableWithMainPathCurrencyOnly()
        {
            var rules = state.Rules;
            Assert.GreaterOrEqual(rules.PreShopMainPathTotal, rules.StarterPrice, "Main path funds one starter item");
            Assert.GreaterOrEqual(rules.PreShopMainPathWithoutLargestStep, rules.StarterPrice, "Even a skipped obstacle cannot strand a player without funds");
            Assert.IsTrue(rules.TryOffer(CharismaRule.ItemId, out var charisma));
            Assert.Less(rules.MainPathTotal, charisma.Price, "Charisma is above the whole main path");
            foreach (var step in rules.Steps) if (!step.Secret) state.TryReward(A, step.Step, out _);
            Assert.AreEqual(rules.MainPathTotal, state.Wallet.Balance(A));
            Assert.AreEqual(PurchaseStatus.Insufficient, state.Shop.Quote(A, CharismaRule.ItemId, Own()));
            Assert.AreEqual(PurchaseStatus.Ok, state.Shop.Quote(A, 1, Own()), "Starter items stay reachable");
        }

        [Test]
        public void CharismaIsReachableWithSecretCurrencyAfterAStarterItem()
        {
            var rules = state.Rules;
            foreach (var step in rules.Steps) state.TryReward(A, step.Step, out _);
            Assert.IsTrue(state.Shop.Purchase(A, 1, Gear(A), id => Grant(A, id)).Ok);
            Assert.AreEqual(PurchaseStatus.Ok, state.Shop.Quote(A, CharismaRule.ItemId, Gear(A)),
                "Secret currency lets the player afford Charisma on top of the mandatory first item");
        }

        [Test]
        public void InvalidTuningIsRejected()
        {
            var steps = new[] { new CastleRules.StepRule(TutorialStep.Secret, 5, true, false) };
            Assert.Throws<ArgumentException>(() => new CastleRules(steps, new[] { new CastleRules.Offer(1, 10), new CastleRules.Offer(1, 20) }));
            Assert.Throws<ArgumentException>(() => new CastleRules(steps, new[] { new CastleRules.Offer(1, 0) }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WalletLedger().Earn(A, 0, "x"));
        }

        // ------------------------------------------------------------------ checkpoints (card change of 11 November)

        [Test]
        public void DepartureIsTheFirstCheckpointAndALevelWithoutCheckpointsRestoresToIt()
        {
            state.Wallet.Earn(A, 100, "test");
            Depart(A);
            Assert.IsTrue(state.InSortie);
            Assert.AreEqual(CastleSessionState.DepartureId, state.Last.Id);
            Assert.AreSame(state.Departure, state.Last, "Without level checkpoints the last one is the departure");
            Assert.IsFalse(state.LevelHasCheckpoints);
            state.Wallet.Earn(A, 20, "found");
            Assert.IsTrue(state.Wallet.TrySpend(A, 30, "bought"));
            Assert.AreEqual(90, state.Wallet.Balance(A));
            Assert.IsTrue(Wipe(RestoreCause.TeamWipe, A).Applied);
            Assert.AreEqual(100, state.Wallet.Balance(A), "100 at departure, +20, -30, wipe: 100 again");
        }

        [Test]
        public void ALevelCheckpointCapturesTheEconomyAndAWipeRestoresToTheLastOne()
        {
            equipment[A] = Own(1);
            state.Wallet.Earn(A, 100, "test");
            Depart(A);
            state.Wallet.Earn(A, 20, "found");
            Grant(A, 2);
            Assert.IsTrue(Checkpoint("first", A));
            Assert.IsTrue(state.LevelHasCheckpoints);
            state.Wallet.Earn(A, 30, "found");
            Grant(A, 3);
            Assert.IsTrue(Checkpoint("second", A));
            state.Wallet.Earn(A, 500, "after the last checkpoint");
            Grant(A, 4);
            Assert.IsTrue(Wipe(RestoreCause.TeamWipe, A).Applied);
            Assert.AreEqual(150, state.Wallet.Balance(A), "Restored to the LAST checkpoint, not the departure");
            Assert.IsTrue(Gear(A).Owns(1) && Gear(A).Owns(2) && Gear(A).Owns(3), "Items of the last checkpoint stay");
            Assert.IsFalse(Gear(A).Owns(4), "The item found after it is gone");
        }

        [Test]
        public void FallsAndReturnsAreCountedAndSurviveTheRestore()
        {
            Depart(A);
            Checkpoint("c1", A); Checkpoint("c2", A);
            Assert.IsTrue(Wipe(RestoreCause.TeamWipe, A).Applied);
            Assert.IsTrue(Wipe(RestoreCause.LevelCheckpoint, A).Applied);
            var stats = state.Stats;
            Assert.AreEqual(2, stats.Falls, "Two team wipes");
            Assert.AreEqual(2, stats.Returns);
            Assert.AreEqual(2, stats.CheckpointsSaved, "Saving counts are statistics too and are never rolled back");
            Assert.IsTrue(Wipe(RestoreCause.VoluntaryReturn, A).Applied);
            Assert.AreEqual(2, state.Stats.Falls, "A voluntary return is not a fall");
            Assert.AreEqual(3, state.Stats.Returns);
        }

        [Test]
        public void VoluntaryReturnRestoresTheDepartureStateNotTheLastCheckpoint()
        {
            state.Wallet.Earn(A, 40, "test");
            Depart(A);
            state.Wallet.Earn(A, 10, "x"); Checkpoint("c1", A);
            state.Wallet.Earn(A, 10, "y");
            Assert.IsTrue(Wipe(RestoreCause.VoluntaryReturn, A).Applied);
            Assert.AreEqual(40, state.Wallet.Balance(A));
            Assert.AreSame(state.Departure, state.Last, "The later checkpoints are discarded");
        }

        [Test]
        public void DuplicateRestoreSignalsAreNoOpsButASecondRealWipeWorks()
        {
            state.Wallet.Earn(A, 100, "test");
            Depart(A);
            Checkpoint("c1", A);
            state.Wallet.Earn(A, 7, "x");
            clock = 500;
            Assert.IsTrue(state.TryRestore(RestoreCause.LevelCheckpoint, clock, new[] { A }, Restore).Applied);
            state.Wallet.Earn(A, 9, "after");
            Assert.IsFalse(state.TryRestore(RestoreCause.LevelCheckpoint, clock + .2, new[] { A }, Restore).Applied, "Same signal again");
            Assert.AreEqual(109, state.Wallet.Balance(A), "A duplicate restores nothing");
            Assert.AreEqual(1, state.Stats.Falls, "A duplicate counts nothing");
            Assert.IsTrue(state.TryRestore(RestoreCause.TeamWipe, clock + 5, new[] { A }, Restore).Applied, "A later wipe is a new event");
            Assert.AreEqual(100, state.Wallet.Balance(A));
            Assert.AreEqual(2, state.Stats.Falls);
        }

        [Test]
        public void DuplicateAndOutOfSortieCheckpointSignalsAreNoOps()
        {
            Assert.IsFalse(Checkpoint("c1", A), "No sortie");
            Assert.IsFalse(Wipe(RestoreCause.TeamWipe, A).Applied, "No sortie");
            Depart(A);
            Assert.IsFalse(Checkpoint("", A), "Empty id");
            Assert.IsTrue(Checkpoint("c1", A));
            state.Wallet.Earn(A, 50, "x");
            Assert.IsFalse(Checkpoint("c1", A), "Same id again does not re-capture the economy");
            Assert.IsFalse(Checkpoint(CastleSessionState.DepartureId, A), "The departure id is taken");
            Wipe(RestoreCause.TeamWipe, A);
            Assert.AreEqual(0, state.Wallet.Balance(A), "The first capture, not a second one, was restored");
            Assert.AreEqual(1, state.Stats.CheckpointsSaved);
        }

        [Test]
        public void SuccessCommitsTheLootAndLaterFailureSignalsAreIgnored()
        {
            state.Wallet.Earn(A, 10, "test");
            Depart(A);
            state.Wallet.Earn(A, 90, "loot");
            Grant(A, 5);
            Assert.IsTrue(state.EndSortieSuccess());
            Assert.IsTrue(state.Committed);
            Assert.IsFalse(state.EndSortieSuccess(), "Success is reported once");
            Assert.IsFalse(Wipe(RestoreCause.TeamWipe, A).Applied, "A failure after the success is ignored");
            Assert.AreEqual(100, state.Wallet.Balance(A), "The loot stays");
            Assert.IsTrue(Gear(A).Owns(5));
            Depart(A);
            Assert.IsFalse(state.Committed, "A new sortie starts uncommitted");
        }

        [Test]
        public void RestoreOnlyTouchesPlayersWhoAreStillPresent()
        {
            state.Wallet.Earn(A, 10, "t"); state.Wallet.Earn(B, 20, "t");
            Depart(A, B);
            state.Wallet.Earn(A, 5, "x");
            state.RemovePlayer(B);
            Assert.IsTrue(Wipe(RestoreCause.TeamWipe, A).Applied);
            Assert.AreEqual(10, state.Wallet.Balance(A));
            Assert.AreEqual(0, state.Wallet.Balance(B), "A leaver is not brought back by the restore");
            Assert.IsFalse(equipment.ContainsKey(B));
        }

        [Test]
        public void TransferredItemReturnsToItsOriginalOwnerWithoutDuplicate()
        {
            equipment[A] = Own(1);
            equipment[B] = Own();
            Depart(A, B);
            equipment[A] = Own();       // A handed it over during the sortie
            equipment[B] = Own(1);
            Assert.AreEqual(1, Owners(equipment, 1));
            Wipe(RestoreCause.TeamWipe, A, B);
            Assert.IsTrue(Gear(A).Owns(1), "Back with the original owner");
            Assert.IsFalse(Gear(B).Owns(1), "Receiver does not keep a copy");
            Assert.AreEqual(1, Owners(equipment, 1), "No duplicate anywhere");
        }

        [Test]
        public void TransferAcrossACheckpointRestoresOwnershipOfThatCheckpoint()
        {
            equipment[A] = Own(1); equipment[B] = Own();
            Depart(A, B);
            equipment[A] = Own(); equipment[B] = Own(1);       // handed over, then the level saves
            Checkpoint("c1", A, B);
            equipment[B] = Own(); equipment[A] = Own(1);       // handed back after the checkpoint
            Wipe(RestoreCause.TeamWipe, A, B);
            Assert.IsFalse(Gear(A).Owns(1)); Assert.IsTrue(Gear(B).Owns(1), "Ownership of the checkpoint, not of the departure");
            Assert.AreEqual(1, Owners(equipment, 1));
        }

        [Test]
        public void EquippedStateAndClassAreRestoredToo()
        {
            var start = Own(1); start.Head = 1; start.ClassId = 2;
            equipment[A] = start;
            Depart(A);
            var changed = Own(1, 4); changed.Head = 0; changed.Neck = 0; changed.ClassId = 3;
            equipment[A] = changed;
            Wipe(RestoreCause.TeamWipe, A);
            Assert.AreEqual(1, Gear(A).Head);
            Assert.AreEqual(2, Gear(A).ClassId);
            Assert.IsFalse(Gear(A).Owns(4));
        }

        [Test]
        public void TutorialPurchaseSurvivesAWipeAndTheTutorialIsNotRepeated()
        {
            state.TryReward(A, TutorialStep.PickupThrow, out _);
            state.TryReward(A, TutorialStep.Jump, out _);
            state.TryReward(A, TutorialStep.Stealth, out _);
            state.TryReward(A, TutorialStep.Crouch, out _);
            Assert.IsTrue(state.Shop.Purchase(A, 1, Gear(A), id => Grant(A, id)).Ok);
            Depart(A);
            Wipe(RestoreCause.TeamWipe, A);
            Assert.IsTrue(Gear(A).Owns(1), "Purchase made before departure is kept");
            Assert.IsTrue(state.Progress.HasFirstPick(A));
            Assert.IsTrue(state.Progress.Check(new[] { A }).Ready, "No second mandatory first purchase");
            Assert.IsFalse(state.TryReward(A, TutorialStep.PickupThrow, out _), "Tutorial steps are not paid again");
            Assert.AreEqual(5, state.Wallet.Balance(A), "55 earned, 50 spent, nothing duplicated");
        }

        [Test]
        public void SecondDepartureStartsANewSortieFromTheNewState()
        {
            equipment[A] = Own(1);
            Depart(A);
            var first = state.Departure;
            Checkpoint("c1", A);
            Wipe(RestoreCause.TeamWipe, A);
            state.EndSortieReturned();
            Grant(A, 2);                      // gear changed in the castle between sorties
            state.Wallet.Earn(A, 15, "test");
            Depart(A);
            Assert.AreNotSame(first, state.Departure);
            Assert.AreEqual(2, state.SortieId);
            Assert.AreEqual(0, state.Stats.Falls, "Statistics belong to one sortie");
            Assert.IsTrue(Checkpoint("c1", A), "The same checkpoint id may be used again in the next sortie");
            Grant(A, 5); state.Wallet.Earn(A, 99, "found");
            Assert.IsTrue(Wipe(RestoreCause.TeamWipe, A).Applied);
            Assert.IsTrue(Gear(A).Owns(1) && Gear(A).Owns(2), "Restored to the SECOND sortie");
            Assert.IsFalse(Gear(A).Owns(5));
            Assert.AreEqual(15, state.Wallet.Balance(A));
        }

        [Test]
        public void ReentrantDuplicateInsideRestoreIsIgnored()
        {
            Depart(A, B);
            int nested = 0;
            state.TryRestore(RestoreCause.TeamWipe, 1000, new[] { A, B }, (p, s) =>
            { if (state.TryRestore(RestoreCause.TeamWipe, 1000.1, new[] { A, B }, Restore).Applied) nested++; return true; });
            Assert.AreEqual(0, nested);
        }

        // ------------------------------------------------------------------ wipe detection

        [Test]
        public void WipeNeedsEveryPlayerDeadAndFiresOnceAfterTheGraceTime()
        {
            var tracker = new TeamWipeTracker(1.5);
            Assert.IsFalse(tracker.Tick(0, 3, 3, 2), "One player alive");
            Assert.IsFalse(tracker.Tick(1, 3, 3, 3), "All dead but no grace yet");
            Assert.IsFalse(tracker.Tick(2, 3, 3, 3));
            Assert.IsTrue(tracker.Tick(2.6, 3, 3, 3), "Stable for 1.5 s");
            Assert.IsFalse(tracker.Tick(5, 3, 3, 3), "Once per wipe");
            Assert.IsFalse(tracker.Tick(6, 3, 3, 1), "Somebody stands again");
            Assert.IsFalse(tracker.Tick(7, 3, 3, 3));
            Assert.IsTrue(tracker.Tick(8.6, 3, 3, 3), "A second wipe fires again");
        }

        [Test]
        public void ARevivedTeamInsideTheGraceTimeNeverFiresAndUnknownBodiesBlockIt()
        {
            var tracker = new TeamWipeTracker(1.5);
            Assert.IsFalse(tracker.Tick(0, 2, 2, 2));
            Assert.IsFalse(tracker.Tick(.8, 2, 2, 0), "The level revived the team itself");
            Assert.IsFalse(tracker.Tick(2.5, 2, 2, 2), "The timer restarted");
            Assert.IsFalse(new TeamWipeTracker(0).Tick(0, 2, 1, 1), "A body without a skeleton system is unknown, the team is not wiped");
            Assert.IsFalse(new TeamWipeTracker(0).Tick(0, 0, 0, 0), "Nobody connected");
        }

        // ------------------------------------------------------------------ return vote

        [Test]
        public void VoluntaryReturnNeedsEveryConnectedPlayer()
        {
            var team = new[] { A, B, C };
            var vote = new VoluntaryReturnVote();
            vote.Open(1);
            Assert.AreEqual(VoteStatus.Pending, vote.Cast(A, true, team));
            Assert.AreEqual(VoteStatus.Pending, vote.Cast(B, true, team), "A missing vote keeps the sortie going");
            Assert.AreEqual(VoteStatus.Passed, vote.Cast(C, true, team));
        }

        [Test]
        public void VoluntaryReturnSingleNoRejectsAndLateYesCannotRevive()
        {
            var team = new[] { A, B, C };
            var vote = new VoluntaryReturnVote();
            vote.Open(1);
            vote.Cast(A, true, team);
            Assert.AreEqual(VoteStatus.Rejected, vote.Cast(B, false, team));
            Assert.AreEqual(VoteStatus.Rejected, vote.Cast(C, true, team));
            vote.Open(1);
            Assert.AreEqual(VoteStatus.Pending, vote.Status, "A new vote can be started");
        }

        [Test]
        public void VoluntaryReturnIgnoresStrangersRecountsAfterALeaverAndTimesOut()
        {
            var vote = new VoluntaryReturnVote();
            vote.Open(1, 10);
            vote.Cast(A, true, new[] { A, B, C });
            vote.Cast(B, true, new[] { A, B, C });
            Assert.AreEqual(VoteStatus.Pending, vote.Cast(99, true, new[] { A, B, C }), "Not on the team");
            CollectionAssert.AreEquivalent(new[] { A, B }, vote.Votes.Keys.ToArray(), "Votes of the team are visible to everyone");
            Assert.IsFalse(vote.TimedOut(10 + VoluntaryReturnVote.TimeoutSeconds - 1));
            Assert.IsTrue(vote.TimedOut(10 + VoluntaryReturnVote.TimeoutSeconds), "A vote nobody finishes does not hang forever");
            Assert.AreEqual(VoteStatus.Passed, vote.Evaluate(new[] { A, B }), "The leaver no longer has to confirm");
        }

        // ------------------------------------------------------------------ corridors

        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void EachPlayerGetsTheirOwnCorridorAndTheOthersStayEmpty(int players)
        {
            var corridors = new CorridorAllocator(4);
            var seen = new HashSet<int>();
            for (ulong id = 10; id < 10 + (ulong)players; id++) Assert.IsTrue(seen.Add(corridors.GetOrAssign(id)), "Unique corridor");
            Assert.AreEqual(players, corridors.Count);
            for (int corridor = 0; corridor < 4; corridor++)
                Assert.AreEqual(corridor < players, corridors.TryGetPlayer(corridor, out _), $"Corridor {corridor} with {players} players");
            Assert.IsTrue(seen.All(c => c >= 0 && c < 4));
        }

        [Test]
        public void CorridorsAreStableFreedOnLeaveAndReusedByANewcomer()
        {
            var corridors = new CorridorAllocator(4);
            for (ulong id = 10; id < 14; id++) corridors.GetOrAssign(id);
            int mine = corridors.GetOrAssign(11);
            Assert.AreEqual(mine, corridors.GetOrAssign(11), "Stable assignment");
            corridors.Reconcile(new ulong[] { 10, 12, 13 });
            Assert.IsFalse(corridors.TryGet(11, out _));
            Assert.AreEqual(mine, corridors.GetOrAssign(20), "The newcomer takes the freed corridor");
            Assert.IsTrue(corridors.TryGetPlayer(mine, out ulong owner) && owner == 20);
            Assert.AreEqual(0, new CorridorAllocator(4).GetOrAssign(7), "A solo player takes the first corridor");
        }
    }
}
