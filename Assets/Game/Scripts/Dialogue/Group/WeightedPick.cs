using System;
using System.Collections.Generic;

namespace DarkFantasy.Dialogue
{
    public interface IVoteRandom { int Next(int maxExclusive); }

    public sealed class SystemVoteRandom : IVoteRandom
    {
        private readonly Random random;
        public SystemVoteRandom() { random = new Random(Guid.NewGuid().GetHashCode()); }
        public SystemVoteRandom(int seed) { random = new Random(seed); }
        public int Next(int maxExclusive) => random.Next(maxExclusive);
    }

    /// <summary>One wheel sector per participant; its size is the voter's weight, not a percentage.</summary>
    public readonly struct WheelSector
    {
        public readonly ulong ClientId;
        public readonly int ChoiceIndex;
        public readonly int Weight;
        /// <summary>First integer unit owned by this sector inside [0, TotalWeight).</summary>
        public readonly int StartUnit;
        public WheelSector(ulong clientId, int choiceIndex, int weight, int startUnit)
        { ClientId = clientId; ChoiceIndex = choiceIndex; Weight = weight; StartUnit = startUnit; }
    }

    /// <summary>
    /// The server-decided wheel: sectors, the exact unit that was drawn and the winning sector. Clients only
    /// animate this value; they never roll.
    /// </summary>
    public sealed class WheelLayout
    {
        public IReadOnlyList<WheelSector> Sectors { get; }
        public int TotalWeight { get; }
        public int WinningUnit { get; }
        public int WinnerSector { get; }
        public WheelSector Winner => Sectors[WinnerSector];

        public WheelLayout(IReadOnlyList<WheelSector> sectors, int winningUnit)
        {
            if (sectors == null || sectors.Count == 0) throw new ArgumentException("Wheel needs sectors.");
            var copy = new WheelSector[sectors.Count]; int total = 0;
            for (int i = 0; i < copy.Length; i++) { copy[i] = sectors[i]; total += sectors[i].Weight; }
            if (winningUnit < 0 || winningUnit >= total) throw new ArgumentOutOfRangeException(nameof(winningUnit));
            Sectors = copy; TotalWeight = total; WinningUnit = winningUnit;
            WinnerSector = SectorAtUnit(copy, winningUnit);
        }

        public static int SectorAtUnit(IReadOnlyList<WheelSector> sectors, int unit)
        {
            for (int i = 0; i < sectors.Count; i++)
                if (unit >= sectors[i].StartUnit && unit < sectors[i].StartUnit + sectors[i].Weight) return i;
            return -1;
        }

        public float StartDegrees(int sector) => 360f * Sectors[sector].StartUnit / TotalWeight;
        public float SweepDegrees(int sector) => 360f * Sectors[sector].Weight / TotalWeight;
        /// <summary>Clockwise angle from the pointer position (top) of the middle of the drawn unit.</summary>
        public float WinningUnitDegrees => 360f * (WinningUnit + .5f) / TotalWeight;
    }

    public static class WeightedPick
    {
        /// <summary>Builds sectors in participant order. Zero-weight choices simply own no sector.</summary>
        public static IReadOnlyList<WheelSector> BuildSectors(VoteRound round)
        {
            var list = new List<WheelSector>(round.VoterCount); int start = 0;
            for (int i = 0; i < round.VoterCount; i++)
            {
                var voter = round.VoterAt(i);
                list.Add(new WheelSector(voter.ClientId, round.PickOfVoter(i), voter.Weight, start));
                start += voter.Weight;
            }
            return list;
        }

        /// <summary>
        /// Spec 7: one integer unit in [0, total) selects the interval of one voter and that voter's answer wins.
        /// The generator is injected so tests are exact instead of statistical.
        /// </summary>
        public static WheelLayout Pick(VoteRound round, IVoteRandom random)
        {
            if (!round.Complete) throw new InvalidOperationException("Cannot pick before every participant voted.");
            int unit = random.Next(round.TotalWeight);
            if (unit < 0 || unit >= round.TotalWeight) throw new InvalidOperationException("Random source returned a unit outside the total weight.");
            return new WheelLayout(BuildSectors(round), unit);
        }
    }
}
