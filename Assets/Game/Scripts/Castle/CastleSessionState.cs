using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Whole castle economy as one pure object: wallet, one-time rewards, tutorial progress, shop, mistakes and
    /// the checkpoint model of a sortie. The server keeps one instance for the session (it has to outlive the hub
    /// scene, see <see cref="CastleSessionRuntime"/>).
    ///
    /// Checkpoint model (card change of 11 November): the departure from the castle is the first checkpoint,
    /// a level may save more through <see cref="SaveCheckpoint"/>. A team wipe restores currency, owned and
    /// equipped items and ownership to the LAST checkpoint; falls and returns are counted in
    /// <see cref="Stats"/> and are never rolled back. A voluntary return restores the departure state.
    ///
    /// Consumables: this project has no consumable system, so the checkpoint stores no counts. Extension point:
    /// add a per-player count table to <see cref="PlayerCheckpoint"/>, capture it in <c>Capture</c> and restore it
    /// in <see cref="TryRestore"/> next to the wallet.
    /// </summary>
    public sealed class CastleSessionState
    {
        public const string DepartureId = "departure";
        /// <summary>A second restore signal for the same checkpoint inside this window is a duplicate and does nothing.</summary>
        public const double DuplicateWindowSeconds = 1.0;

        public CastleRules Rules { get; }
        public WalletLedger Wallet { get; } = new WalletLedger();
        public RewardLedger Rewards { get; } = new RewardLedger();
        public TutorialProgress Progress { get; } = new TutorialProgress();
        public CastleShop Shop { get; }

        /// <summary>Id of the latest departure; 0 before the first one.</summary>
        public int SortieId { get; private set; }
        public bool InSortie { get; private set; }
        /// <summary>The last sortie ended well and its loot was kept.</summary>
        public bool Committed { get; private set; }
        public TeamCheckpoint Departure { get; private set; }
        public TeamCheckpoint Last { get; private set; }
        /// <summary>True when the level saved at least one checkpoint of its own in this sortie.</summary>
        public bool LevelHasCheckpoints => InSortie && Last != null && Last.Segment > 0;
        public SortieStatistics Stats => new SortieStatistics(falls, returns, saved);

        private int serialCounter, segment, falls, returns, saved;
        private int lastRestoreSerial = -1;
        private double lastRestoreAt = double.NegativeInfinity;
        private readonly HashSet<string> usedCheckpointIds = new HashSet<string>();
        private readonly Dictionary<(ulong player, TutorialStep step), int> mistakes = new Dictionary<(ulong, TutorialStep), int>();
        private readonly HashSet<(ulong player, TutorialStep step)> entered = new HashSet<(ulong, TutorialStep)>();
        private readonly Dictionary<ulong, ushort> firstItems = new Dictionary<ulong, ushort>();

        public CastleSessionState(CastleRules rules)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            Shop = new CastleShop(rules, Wallet, Progress);
        }

        // ------------------------------------------------------------------ rewards and tutorial bookkeeping

        /// <summary>The item a player bought as their first pick (0 before it). Kept for the inspect-and-equip lesson.</summary>
        public ushort FirstItem(ulong player) => firstItems.TryGetValue(player, out ushort id) ? id : (ushort)0;
        public void SetFirstItem(ulong player, ushort itemId) { if (itemId != 0 && !firstItems.ContainsKey(player)) firstItems[player] = itemId; }

        /// <summary>Pays a tutorial step once per player, for good. A sortie never pays tutorial steps again.</summary>
        public bool TryReward(ulong player, TutorialStep step, out int amount)
        {
            amount = 0;
            if (!Rules.TryStep(step, out var rule)) return false;
            if (!Rewards.TryClaim(RewardLedger.TutorialScope, player, step)) return false;
            Progress.MarkStep(player, step);
            amount = rule.Reward;
            if (amount > 0) Wallet.Earn(player, amount, "step:" + step);
            return true;
        }

        /// <summary>
        /// Level-side award (a found secret, a done action) once per key per player per checkpoint segment. It vanishes
        /// with a restore to the checkpoint it was earned after, so the player can earn it again.
        /// </summary>
        public bool TryAward(ulong player, string key, int amount)
        {
            if (!InSortie || amount <= 0 || string.IsNullOrEmpty(key)) return false;
            int sortie = SortieId;
            // An award from before a checkpoint stays claimed after a restore; only awards made after it vanish (their scope is dropped).
            if (Rewards.HasKey(scope => scope / 1000 == sortie, player, key)) return false;
            if (!Rewards.TryClaim(SegmentScope(SortieId, segment), player, key)) return false;
            Wallet.Earn(player, amount, "award:" + key);
            return true;
        }

        /// <summary>First time a player reaches the start of an obstacle. Later calls return false.</summary>
        public bool MarkObstacleEntered(ulong player, TutorialStep step) => entered.Add((player, step));
        public bool HasEntered(ulong player, TutorialStep step) => entered.Contains((player, step));

        /// <summary>
        /// A mistake only counts. It never touches currency, completed steps or rewards: the caller moves the
        /// player back to the start of the current obstacle.
        /// </summary>
        public int RecordMistake(ulong player, TutorialStep step)
        {
            mistakes.TryGetValue((player, step), out int n);
            mistakes[(player, step)] = ++n;
            return n;
        }
        public int Mistakes(ulong player, TutorialStep step) => mistakes.TryGetValue((player, step), out int n) ? n : 0;
        public int MistakesTotal(ulong player)
        {
            int total = 0;
            foreach (var pair in mistakes) if (pair.Key.player == player) total += pair.Value;
            return total;
        }

        // ------------------------------------------------------------------ checkpoints

        private static int SegmentScope(int sortie, int seg) => sortie * 1000 + seg + 1;

        private TeamCheckpoint Capture(string id, int seg, IReadOnlyCollection<ulong> players, Func<ulong, EquipmentSnapshot> equipmentOf)
        {
            var checkpoint = new TeamCheckpoint(id, ++serialCounter, seg);
            foreach (ulong player in players)
                checkpoint.Players[player] = new PlayerCheckpoint(Wallet.Balance(player), equipmentOf(player), Progress.HasFirstPick(player));
            return checkpoint;
        }

        /// <summary>Starts a sortie. The departure is the first checkpoint; it replaces the previous one and resets the statistics.</summary>
        public TeamCheckpoint BeginDeparture(IReadOnlyCollection<ulong> players, Func<ulong, EquipmentSnapshot> equipmentOf)
        {
            SortieId++;
            InSortie = true; Committed = false;
            segment = 0; falls = returns = saved = 0;
            usedCheckpointIds.Clear(); usedCheckpointIds.Add(DepartureId);
            lastRestoreSerial = -1; lastRestoreAt = double.NegativeInfinity;
            Departure = Capture(DepartureId, 0, players, equipmentOf);
            Last = Departure;
            return Departure;
        }

        /// <summary>
        /// A level reports a checkpoint. Ignored outside a sortie, for an empty id and for an id already saved in this
        /// sortie, so duplicate signals do nothing.
        /// </summary>
        public bool SaveCheckpoint(string id, IReadOnlyCollection<ulong> players, Func<ulong, EquipmentSnapshot> equipmentOf)
        {
            if (!InSortie || string.IsNullOrEmpty(id) || !usedCheckpointIds.Add(id)) return false;
            segment++; saved++;
            Last = Capture(id, segment, players, equipmentOf);
            return true;
        }

        /// <summary>
        /// Returns the economy to a checkpoint: the LAST one for a team wipe or a level restore, the departure for a
        /// voluntary return. Duplicate signals (same checkpoint again inside <see cref="DuplicateWindowSeconds"/>) and
        /// signals outside a sortie change nothing. Only players still present are restored, so nobody who left is
        /// brought back. Restoring every snapshot also moves a transferred item back to its original owner and removes
        /// it from the receiver in the same pass.
        /// </summary>
        public RestoreReport TryRestore(RestoreCause cause, double now, IReadOnlyCollection<ulong> present,
            Func<ulong, EquipmentSnapshot, bool> restoreEquipment)
        {
            if (!InSortie || Last == null || Departure == null) return RestoreReport.NotApplied;
            var target = cause == RestoreCause.VoluntaryReturn ? Departure : Last;
            if (lastRestoreSerial == target.Serial && now - lastRestoreAt < DuplicateWindowSeconds) return RestoreReport.NotApplied;
            lastRestoreSerial = target.Serial; lastRestoreAt = now;   // before any callback: a re-entrant duplicate is a no-op

            var failed = new List<ulong>();
            int restored = 0;
            var here = present == null ? null : new HashSet<ulong>(present);
            foreach (var pair in target.Players)
            {
                if (here != null && !here.Contains(pair.Key)) continue;
                Wallet.Restore(pair.Key, pair.Value.Balance);
                Progress.SetFirstPick(pair.Key, pair.Value.FirstPick);
                if (restoreEquipment != null && restoreEquipment(pair.Key, pair.Value.Equipment)) restored++;
                else failed.Add(pair.Key);
            }

            if (target == Departure)
            {
                int sortie = SortieId;
                Rewards.DropScopes(scope => scope / 1000 == sortie);
                Last = Departure; segment = 0;
            }
            else Rewards.DropScope(SegmentScope(SortieId, segment));

            returns++;
            if (cause != RestoreCause.VoluntaryReturn) falls++;
            return new RestoreReport(true, target.Id, restored, failed);
        }

        /// <summary>The sortie ended well: the loot stays, later failure signals are ignored.</summary>
        public bool EndSortieSuccess()
        {
            if (!InSortie) return false;
            InSortie = false; Committed = true;
            return true;
        }

        /// <summary>The team is back in the castle; the sortie is over (its economy was restored by <see cref="TryRestore"/>).</summary>
        public bool EndSortieReturned()
        {
            if (!InSortie) return false;
            InSortie = false;
            return true;
        }

        public void RemovePlayer(ulong player)
        {
            Wallet.Remove(player);
            Progress.RemovePlayer(player);
            Rewards.RemovePlayer(player);
            foreach (var key in new List<(ulong, TutorialStep)>(mistakes.Keys)) if (key.Item1 == player) mistakes.Remove(key);
            entered.RemoveWhere(e => e.player == player);
            firstItems.Remove(player);
            Departure?.Players.Remove(player);
            if (Last != null && Last != Departure) Last.Players.Remove(player);
        }
    }
}
