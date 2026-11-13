using System;
using System.Collections.Generic;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// "One reward per key per player per scope". Tutorial claims live in <see cref="TutorialScope"/> and are never
    /// dropped. Claims made during a sortie belong to the checkpoint segment they were made in, so returning to a
    /// checkpoint drops exactly the claims made after it and the player can earn them again.
    /// </summary>
    public sealed class RewardLedger
    {
        public const int TutorialScope = 0;
        private readonly HashSet<(int scope, ulong player, string key)> claimed = new HashSet<(int, ulong, string)>();

        public static string StepKey(TutorialStep step) => "step:" + step;

        public bool TryClaim(int scope, ulong player, TutorialStep step) => TryClaim(scope, player, StepKey(step));
        public bool TryClaim(int scope, ulong player, string key) => claimed.Add((scope, player, key ?? string.Empty));
        public bool Has(int scope, ulong player, TutorialStep step) => claimed.Contains((scope, player, StepKey(step)));
        public bool Has(int scope, ulong player, string key) => claimed.Contains((scope, player, key ?? string.Empty));
        /// <summary>True if the player claimed this key in any scope accepted by the predicate.</summary>
        public bool HasKey(Func<int, bool> scopePredicate, ulong player, string key)
        {
            foreach (var c in claimed) if (c.player == player && c.key == key && scopePredicate(c.scope)) return true;
            return false;
        }
        public void DropScope(int scope) => claimed.RemoveWhere(c => c.scope == scope);
        public void DropScopes(Func<int, bool> predicate) => claimed.RemoveWhere(c => c.scope != TutorialScope && predicate(c.scope));
        public void RemovePlayer(ulong player) => claimed.RemoveWhere(c => c.player == player);
        public int Count => claimed.Count;
    }
}
