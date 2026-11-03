using System;

namespace DarkFantasy.Equipment
{
    public readonly struct DiceCheckResult
    {
        public readonly int Natural, Modifier, Total, Difficulty;
        public bool Success => Total >= Difficulty;
        public DiceCheckResult(int natural, int modifier, int difficulty)
        { Natural = natural; Modifier = modifier; Total = checked(natural + modifier); Difficulty = difficulty; }
    }

    public static class DiceCheck
    {
        public static DiceCheckResult Resolve(int first, int second, bool advantage, bool disadvantage,
            int modifier, int difficulty)
        {
            if (first < 1 || first > 20) throw new ArgumentOutOfRangeException(nameof(first));
            if (second < 1 || second > 20) throw new ArgumentOutOfRangeException(nameof(second));
            int natural = advantage == disadvantage ? first : advantage ? Math.Max(first, second) : Math.Min(first, second);
            return new DiceCheckResult(natural, modifier, difficulty);
        }
    }
}
