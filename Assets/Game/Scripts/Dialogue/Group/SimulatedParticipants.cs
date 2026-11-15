using System;
using System.Collections.Generic;

namespace DarkFantasy.Dialogue
{
    /// <summary>How simulated voters pick an answer.</summary>
    public enum SimulatedVotePlan : byte
    {
        /// <summary>Each simulated voter picks a random answer.</summary>
        Random,
        /// <summary>Each simulated voter copies the first confirmed human vote (waits for one).</summary>
        FollowHuman,
        /// <summary>Voter number N votes for answer <see cref="SimulatedParticipants.FixedPicks"/>[N] (clamped to the node's answers).</summary>
        Fixed
    }

    /// <summary>
    /// Laboratory and test seam: server-side fake participants ("bots") that join the Group roster of a session and
    /// vote by a plan. They exist only on the server, have no player body, are never sent anywhere as clients and are
    /// invisible to production code: with <see cref="Count"/> = 0 (the default) the director behaves exactly as without
    /// this class. Never enable them in a shipping scene; only the dialogue lab and tests do.
    /// </summary>
    public sealed class SimulatedParticipants
    {
        public const int MaxCount = 8;
        /// <summary>Simulated ids live at the top of the id range so they can never collide with real client ids.</summary>
        public const ulong FirstId = ulong.MaxValue - 1000UL;

        private readonly HashSet<int> charisma = new HashSet<int>();
        private int count;

        public int Count => count;
        public SimulatedVotePlan Plan = SimulatedVotePlan.Random;
        /// <summary>Answer indices for <see cref="SimulatedVotePlan.Fixed"/>, one per bot in order.</summary>
        public int[] FixedPicks = Array.Empty<int>();
        /// <summary>Seconds a bot waits after voting opened before it votes (random in this range, server time).</summary>
        public float MinDelay = .8f, MaxDelay = 2.2f;

        public static bool IsSimulated(ulong clientId) => clientId >= FirstId;
        public static ulong IdOf(int index) => FirstId + (ulong)index;
        public static int IndexOf(ulong clientId) => (int)(clientId - FirstId);
        public static string NameOf(ulong clientId) => "Бот " + (IndexOf(clientId) + 1);

        public void SetCount(int value) { count = Math.Max(0, Math.Min(MaxCount, value)); charisma.RemoveWhere(i => i >= count); }
        public void SetCharisma(int index, bool value) { if (index < 0 || index >= count) return; if (value) charisma.Add(index); else charisma.Remove(index); }
        public bool HasCharisma(int index) => charisma.Contains(index);
        public void Clear() { count = 0; charisma.Clear(); Plan = SimulatedVotePlan.Random; FixedPicks = Array.Empty<int>(); }

        /// <summary>Vote weight of a bot: 2 while its Charisma flag is on, otherwise 1 (same numbers as the real rule).</summary>
        public int WeightOf(ulong clientId) => charisma.Contains(IndexOf(clientId)) ? 2 : 1;

        /// <summary>Answer index this bot picks, or -1 when it has to wait (a follower with no human vote yet).</summary>
        public int Pick(int botIndex, int choiceCount, int humanPick, Random random)
        {
            if (choiceCount <= 0) return -1;
            switch (Plan)
            {
                case SimulatedVotePlan.FollowHuman: return humanPick >= 0 ? Math.Min(humanPick, choiceCount - 1) : -1;
                case SimulatedVotePlan.Fixed:
                    if (FixedPicks == null || FixedPicks.Length == 0) return 0;
                    return Math.Max(0, Math.Min(choiceCount - 1, FixedPicks[Math.Min(botIndex, FixedPicks.Length - 1)]));
                default: return random.Next(choiceCount);
            }
        }
    }
}
