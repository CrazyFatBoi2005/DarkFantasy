using System.Collections.Generic;

namespace DarkFantasy.Castle
{
    /// <summary>Gives each connected player their own tutorial corridor (lowest free index, wrapping past capacity).</summary>
    public sealed class CorridorAllocator
    {
        private readonly int count;
        private readonly Dictionary<ulong, int> assigned = new Dictionary<ulong, int>();
        public CorridorAllocator(int corridorCount) { count = corridorCount < 1 ? 1 : corridorCount; }

        public bool TryGet(ulong player, out int corridor) => assigned.TryGetValue(player, out corridor);

        /// <summary>The player who currently owns a corridor, if any.</summary>
        public bool TryGetPlayer(int corridor, out ulong player)
        {
            foreach (var pair in assigned) if (pair.Value == corridor) { player = pair.Key; return true; }
            player = default; return false;
        }

        public int Count => assigned.Count;

        public int GetOrAssign(ulong player)
        {
            if (assigned.TryGetValue(player, out int existing)) return existing;
            var used = new HashSet<int>(assigned.Values);
            int pick = -1;
            for (int i = 0; i < count; i++) if (!used.Contains(i)) { pick = i; break; }
            if (pick < 0) pick = assigned.Count % count;
            assigned[player] = pick;
            return pick;
        }

        /// <summary>Frees corridors of players who left.</summary>
        public void Reconcile(IReadOnlyCollection<ulong> connected)
        {
            var gone = new List<ulong>();
            var present = new HashSet<ulong>(connected);
            foreach (ulong p in assigned.Keys) if (!present.Contains(p)) gone.Add(p);
            foreach (ulong p in gone) assigned.Remove(p);
        }
    }
}
