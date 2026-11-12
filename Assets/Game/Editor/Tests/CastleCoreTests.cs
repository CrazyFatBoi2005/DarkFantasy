using System;
using System.Collections.Generic;
using DarkFantasy.Castle;
using DarkFantasy.Equipment;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    /// <summary>EditMode tests of the pure castle core (castle-tutorial-spec section 8), no networking involved.</summary>
    public class CastleCoreTests
    {
        private const ulong A = 1, B = 2, C = 3;
        private CastleSessionState state;
        private Dictionary<ulong, EquipmentSnapshot> equipment;
        private int restoreCalls;

        [SetUp]
        public void SetUp()
        {
            state = new CastleSessionState(CastleRules.Default());
            equipment = new Dictionary<ulong, EquipmentSnapshot>();
            restoreCalls = 0;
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
        private static int Owners(Dictionary<ulong, EquipmentSnapshot> world, ushort item)
        { int n = 0; foreach (var s in world.Values) if (s.Owns(item)) n++; return n; }

        [Test]
        public void StepRewardIsPaidOncePerStepPerPlayer()
        {
            Assert.IsTrue(state.TryReward(A, TutorialStep.PickupThrow, out int paid));
            Assert.AreEqual(20, paid);
            Assert.IsFalse(state.TryReward(A, TutorialStep.PickupThrow, out int again));
            Assert.AreEqual(0, again);
            Assert.AreEqual(20, state.Wallet.Balance(A), "Repeating a step does not farm currency");
            Assert.IsTrue(state.TryReward(B, TutorialStep.PickupThrow, out _), "Another player is paid for the same step");
            Assert.IsTrue(state.TryReward(A, TutorialStep.StealthPass, out _), "Another step is paid separately");
            Assert.IsTrue(state.Progress.HasStep(A, TutorialStep.PickupThrow));
        }

        [Test]
        public void SortieRewardsAreScopedToTheAttemptAndReturnInTheNextOne()
        {
            Depart(A);
            Assert.IsTrue(state.TryReward(A, TutorialStep.Secret, out _));
            Assert.IsFalse(state.TryReward(A, TutorialStep.Secret, out _));
            state.TryFail(state.AttemptId, Restore);
            Depart(A);
            Assert.IsTrue(state.TryReward(A, TutorialStep.Secret, out _), "A new attempt may pay the same secret again");
            Assert.AreEqual(80, state.Wallet.Balance(A), "Only the new attempt's reward remains");
        }

        [Test]
        public void OpeningTheMenuIsNotAPick()
        {
            state.Wallet.Earn(A, 60, "test");
            var quote = state.Shop.Quote(A, 1, Own());
            Assert.AreEqual(PurchaseStatus.Ok, quote, "The UI may offer the button");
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
            StringAssert.Contains("Игрок 3", CastleText.GateReason(check.MissingPick, false, CastleText.PlayerLabel));
            Assert.IsTrue(state.Shop.Purchase(B, 3, Gear(B), id => Grant(B, id)).Ok);
            Assert.IsTrue(state.Progress.Check(players).Ready);
            Assert.IsFalse(state.Progress.Check(Array.Empty<ulong>()).Ready, "An empty team cannot depart");
        }

        [Test]
        public void BalanceReturnsToTheDepartureValueAfterFailure()
        {
            state.Wallet.Earn(A, 100, "test");
            Depart(A);
            state.Wallet.Earn(A, 20, "found");
            Assert.IsTrue(state.Wallet.TrySpend(A, 30, "bought"));
            Assert.AreEqual(90, state.Wallet.Balance(A));
            Assert.IsTrue(state.TryFail(state.AttemptId, Restore).Applied);
            Assert.AreEqual(100, state.Wallet.Balance(A));
        }

        [Test]
        public void ItemFoundOrBoughtInTheAttemptIsGoneAfterFailure()
        {
            equipment[A] = Own(1);
            state.Wallet.Earn(A, 100, "test");
            Depart(A);
            Grant(A, 2);                                  // found
            state.Shop.Purchase(A, 3, Gear(A), id => Grant(A, id)); // bought
            Assert.IsTrue(Gear(A).Owns(2) && Gear(A).Owns(3));
            state.TryFail(state.AttemptId, Restore);
            Assert.IsTrue(Gear(A).Owns(1), "Departure item stays");
            Assert.IsFalse(Gear(A).Owns(2), "Found item cancelled");
            Assert.IsFalse(Gear(A).Owns(3), "Bought item cancelled");
            Assert.AreEqual(100, state.Wallet.Balance(A), "Purchase currency returned");
        }

        [Test]
        public void EquippedStateAndClassAreRestoredToo()
        {
            var start = Own(1); start.Head = 1; start.ClassId = 2;
            equipment[A] = start;
            Depart(A);
            var changed = Own(1, 4); changed.Head = 0; changed.Neck = 0; changed.ClassId = 3;
            equipment[A] = changed;
            state.TryFail(state.AttemptId, Restore);
            Assert.AreEqual(1, Gear(A).Head);
            Assert.AreEqual(2, Gear(A).ClassId);
            Assert.IsFalse(Gear(A).Owns(4));
        }

        [Test]
        public void TransferredItemReturnsToItsOriginalOwnerWithoutDuplicate()
        {
            equipment[A] = Own(1);
            equipment[B] = Own();
            Depart(A, B);
            equipment[A] = Own();       // A handed it over during the attempt
            equipment[B] = Own(1);
            Assert.AreEqual(1, Owners(equipment, 1));
            state.TryFail(state.AttemptId, Restore);
            Assert.IsTrue(Gear(A).Owns(1), "Back with the original owner");
            Assert.IsFalse(Gear(B).Owns(1), "Receiver does not keep a copy");
            Assert.AreEqual(1, Owners(equipment, 1), "No duplicate anywhere");
        }

        [Test]
        public void TutorialPurchaseSurvivesFailureAndTheTutorialIsNotRepeated()
        {
            state.TryReward(A, TutorialStep.PickupThrow, out _);
            state.TryReward(A, TutorialStep.MoveJumpCrouch, out _);
            state.TryReward(A, TutorialStep.StealthPass, out _);
            Assert.IsTrue(state.Shop.Purchase(A, 1, Gear(A), id => Grant(A, id)).Ok);
            Depart(A);
            state.TryFail(state.AttemptId, Restore);
            Assert.IsTrue(Gear(A).Owns(1), "Purchase made before departure is kept");
            Assert.IsTrue(state.Progress.HasFirstPick(A));
            Assert.IsTrue(state.Progress.TeamComplete, "Tutorial stays completed");
            Assert.IsTrue(state.Progress.Check(new[] { A }).Ready, "No second mandatory first purchase");
            Assert.IsFalse(state.TryReward(A, TutorialStep.PickupThrow, out _), "Tutorial steps are not paid again");
            Assert.AreEqual(10, state.Wallet.Balance(A), "60 earned, 50 spent, nothing duplicated");
        }

        [Test]
        public void SecondDepartureCreatesANewCheckpoint()
        {
            equipment[A] = Own(1);
            Depart(A);
            var first = state.Checkpoint;
            state.TryFail(first.AttemptId, Restore);
            Grant(A, 2);                      // gear changed in the castle between attempts
            state.Wallet.Earn(A, 15, "test");
            Depart(A);
            Assert.AreNotSame(first, state.Checkpoint);
            Assert.AreEqual(first.AttemptId + 1, state.Checkpoint.AttemptId);
            Grant(A, 5);
            state.Wallet.Earn(A, 99, "found");
            Assert.IsFalse(state.TryFail(first.AttemptId, Restore).Applied, "A stale attempt id never rolls back");
            Assert.IsTrue(state.TryFail(state.AttemptId, Restore).Applied);
            Assert.IsTrue(Gear(A).Owns(1) && Gear(A).Owns(2), "Restored to the SECOND departure");
            Assert.IsFalse(Gear(A).Owns(5));
            Assert.AreEqual(15, state.Wallet.Balance(A));
        }

        [Test]
        public void DuplicateFailureSignalIsANoOp()
        {
            equipment[A] = Own(1); equipment[B] = Own();
            state.Wallet.Earn(A, 40, "test");
            Depart(A, B);
            int attempt = state.AttemptId;
            Grant(B, 6);
            Assert.IsTrue(state.TryFail(attempt, Restore).Applied);
            Assert.AreEqual(2, restoreCalls);
            Grant(B, 4);                       // state after the rollback
            state.Wallet.Earn(A, 7, "after");
            Assert.IsFalse(state.TryFail(attempt, Restore).Applied, "Second delivery of the same signal");
            Assert.AreEqual(2, restoreCalls, "Nothing restored twice");
            Assert.IsTrue(Gear(B).Owns(4), "Post-rollback changes untouched");
            Assert.AreEqual(47, state.Wallet.Balance(A));
        }

        [Test]
        public void ReentrantDuplicateInsideRestoreIsIgnored()
        {
            Depart(A, B);
            int attempt = state.AttemptId, nested = 0;
            state.TryFail(attempt, (p, s) => { if (state.TryFail(attempt, Restore).Applied) nested++; return true; });
            Assert.AreEqual(0, nested);
        }

        [Test]
        public void FailureWithoutASortieDoesNothing()
        {
            state.Wallet.Earn(A, 10, "test");
            Assert.IsFalse(state.TryFail(0, Restore).Applied);
            Depart(A);
            Assert.IsTrue(state.EndSortieSuccess(state.AttemptId));
            Assert.IsFalse(state.TryFail(state.AttemptId, Restore).Applied, "A finished sortie keeps its loot");
        }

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
        public void VoluntaryReturnIgnoresStrangersAndRecountsAfterALeaver()
        {
            var vote = new VoluntaryReturnVote();
            vote.Open(1);
            vote.Cast(A, true, new[] { A, B, C });
            vote.Cast(B, true, new[] { A, B, C });
            Assert.AreEqual(VoteStatus.Pending, vote.Cast(99, true, new[] { A, B, C }), "Not on the team");
            Assert.AreEqual(VoteStatus.Passed, vote.Evaluate(new[] { A, B }), "The leaver no longer has to confirm");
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
        public void CharismaIsUnaffordableWithMainPathCurrencyOnly()
        {
            var rules = state.Rules;
            Assert.GreaterOrEqual(rules.PreShopMainPathTotal, rules.StarterPrice, "Main path funds one starter item");
            Assert.Less(rules.MainPathTotal, rules.Offers[rules.Offers.Count - 1].Price, "Charisma is above the whole main path");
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
        public void DepartureMarksTheTutorialComplete()
        {
            Assert.IsFalse(state.Progress.TeamComplete);
            Depart(A);
            Assert.IsTrue(state.Progress.TeamComplete);
            Assert.IsTrue(state.InSortie);
            Assert.AreEqual(1, state.AttemptId);
        }

        [Test]
        public void CorridorsAreUniquePerPlayerAndFreedOnLeave()
        {
            var corridors = new CorridorAllocator(4);
            var seen = new HashSet<int>();
            for (ulong id = 10; id < 14; id++) Assert.IsTrue(seen.Add(corridors.GetOrAssign(id)));
            Assert.AreEqual(corridors.GetOrAssign(11), corridors.GetOrAssign(11), "Stable assignment");
            corridors.Reconcile(new ulong[] { 10, 12, 13 });
            int reused = corridors.GetOrAssign(20);
            Assert.IsFalse(corridors.TryGet(11, out _));
            Assert.IsTrue(reused >= 0 && reused < 4);
            Assert.AreEqual(0, new CorridorAllocator(4).GetOrAssign(7), "A solo player takes the first corridor");
        }

        [Test]
        public void InvalidTuningIsRejected()
        {
            var steps = new[] { new CastleRules.StepRule(TutorialStep.Secret, 5, true, false) };
            Assert.Throws<ArgumentException>(() => new CastleRules(steps, new[] { new CastleRules.Offer(1, 10), new CastleRules.Offer(1, 20) }));
            Assert.Throws<ArgumentException>(() => new CastleRules(steps, new[] { new CastleRules.Offer(1, 0) }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WalletLedger().Earn(A, 0, "x"));
        }
    }
}
