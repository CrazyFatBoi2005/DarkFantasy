using System;
using System.Collections.Generic;

namespace DarkFantasy.Castle
{
    /// <summary>Per-player currency balances. Pure; the server owns the only instance.</summary>
    public sealed class WalletLedger
    {
        public readonly struct Entry
        {
            public readonly ulong Player;
            public readonly int Delta;
            public readonly string Reason;
            public Entry(ulong player, int delta, string reason) { Player = player; Delta = delta; Reason = reason; }
        }

        private const int LogCap = 256;
        private readonly Dictionary<ulong, int> balances = new Dictionary<ulong, int>();
        private readonly List<Entry> log = new List<Entry>();

        public IReadOnlyList<Entry> Log => log;
        public int Balance(ulong player) => balances.TryGetValue(player, out int value) ? value : 0;

        public void Earn(ulong player, int amount, string reason)
        {
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
            balances[player] = Balance(player) + amount;
            Record(player, amount, reason);
        }

        /// <summary>Overspend is rejected without changing anything.</summary>
        public bool TrySpend(ulong player, int amount, string reason)
        {
            if (amount <= 0 || Balance(player) < amount) return false;
            balances[player] = Balance(player) - amount;
            Record(player, -amount, reason);
            return true;
        }

        /// <summary>Rollback entry point: sets the balance exactly, whatever happened since.</summary>
        public void Restore(ulong player, int balance)
        {
            if (balance < 0) throw new ArgumentOutOfRangeException(nameof(balance));
            int delta = balance - Balance(player);
            balances[player] = balance;
            Record(player, delta, "rollback");
        }

        public void Remove(ulong player) => balances.Remove(player);

        private void Record(ulong player, int delta, string reason)
        {
            if (log.Count >= LogCap) log.RemoveAt(0);
            log.Add(new Entry(player, delta, reason ?? string.Empty));
        }
    }
}
