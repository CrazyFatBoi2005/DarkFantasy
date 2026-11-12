using System;
using System.Collections.Generic;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// "One reward per step per player per attempt". Tutorial-phase claims use <see cref="TutorialAttempt"/>
    /// and are never dropped; claims made during a sortie use its attempt id and vanish with a rollback.
    /// </summary>
    public sealed class RewardLedger
    {
        public const int TutorialAttempt = 0;
        private readonly HashSet<(int attempt, ulong player, TutorialStep step)> claimed =
            new HashSet<(int, ulong, TutorialStep)>();

        public bool TryClaim(int attempt, ulong player, TutorialStep step) => claimed.Add((attempt, player, step));
        public bool Has(int attempt, ulong player, TutorialStep step) => claimed.Contains((attempt, player, step));
        public void DropAttempt(int attempt) => claimed.RemoveWhere(c => c.attempt == attempt);
        public void RemovePlayer(ulong player) => claimed.RemoveWhere(c => c.player == player);
    }
}
