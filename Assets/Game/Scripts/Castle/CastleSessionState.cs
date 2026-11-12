using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Whole castle economy and sortie rollback as one pure object. The server keeps one instance for the
    /// session (it must outlive the hub scene, see <see cref="CastleSessionRuntime"/>).
    ///
    /// Consumables: this project has no consumable system, so the checkpoint stores no counts. Extension point:
    /// add a per-player count table to <see cref="PlayerCheckpoint"/>, capture it in <see cref="BeginDeparture"/>
    /// and restore it in <see cref="TryFail"/> next to the wallet.
    /// </summary>
    public sealed class CastleSessionState
    {
        public CastleRules Rules { get; }
        public WalletLedger Wallet { get; } = new WalletLedger();
        public RewardLedger Rewards { get; } = new RewardLedger();
        public TutorialProgress Progress { get; } = new TutorialProgress();
        public CastleShop Shop { get; }
        /// <summary>Id of the latest departure; 0 before the first one.</summary>
        public int AttemptId { get; private set; }
        public bool InSortie { get; private set; }
        public TeamCheckpoint Checkpoint { get; private set; }

        public CastleSessionState(CastleRules rules)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            Shop = new CastleShop(rules, Wallet, Progress);
        }

        /// <summary>Pays a tutorial step once per player; sortie-phase claims are scoped to the running attempt.</summary>
        public bool TryReward(ulong player, TutorialStep step, out int amount)
        {
            amount = 0;
            if (!Rules.TryStep(step, out var rule)) return false;
            int attempt = InSortie ? AttemptId : RewardLedger.TutorialAttempt;
            if (!Rewards.TryClaim(attempt, player, step)) return false;
            if (attempt == RewardLedger.TutorialAttempt) Progress.MarkStep(player, step);
            amount = rule.Reward;
            if (amount > 0) Wallet.Earn(player, amount, "step:" + step);
            return true;
        }

        /// <summary>Captures a fresh checkpoint (never reusing an older one) and starts a new attempt.</summary>
        public TeamCheckpoint BeginDeparture(IReadOnlyCollection<ulong> players, Func<ulong, EquipmentSnapshot> equipmentOf)
        {
            AttemptId++;
            Progress.CompleteTeam();
            var checkpoint = new TeamCheckpoint(AttemptId, true);
            foreach (ulong player in players)
                checkpoint.Players[player] = new PlayerCheckpoint(Wallet.Balance(player), equipmentOf(player), Progress.HasFirstPick(player));
            Checkpoint = checkpoint;
            InSortie = true;
            return checkpoint;
        }

        /// <summary>
        /// Full team rollback. Idempotent by attempt id: a repeated or stale signal changes nothing, so no
        /// item or currency is restored twice. Restoring every player's snapshot also moves a transferred
        /// item back to its original owner and removes it from the receiver in the same pass.
        /// </summary>
        public FailureReport TryFail(int attemptId, Func<ulong, EquipmentSnapshot, bool> restoreEquipment)
        {
            if (!InSortie || Checkpoint == null || attemptId != AttemptId || attemptId != Checkpoint.AttemptId)
                return FailureReport.NotApplied;
            InSortie = false; // before any callback, so a re-entrant duplicate signal is a no-op
            var failed = new List<ulong>();
            int restored = 0;
            foreach (var pair in Checkpoint.Players)
            {
                Wallet.Restore(pair.Key, pair.Value.Balance);
                Progress.SetFirstPick(pair.Key, pair.Value.FirstPick);
                if (restoreEquipment != null && restoreEquipment(pair.Key, pair.Value.Equipment)) restored++;
                else failed.Add(pair.Key);
            }
            Rewards.DropAttempt(attemptId);
            return new FailureReport(true, attemptId, restored, failed);
        }

        /// <summary>
        /// A sortie that ended well keeps its loot. When that is committed is an open design question
        /// (spec 9.4); this hook only prevents a later failure signal from rolling a finished attempt back.
        /// </summary>
        public bool EndSortieSuccess(int attemptId)
        {
            if (!InSortie || attemptId != AttemptId) return false;
            InSortie = false;
            return true;
        }

        public void RemovePlayer(ulong player)
        {
            Wallet.Remove(player);
            Progress.RemovePlayer(player);
            Rewards.RemovePlayer(player);
        }
    }
}
