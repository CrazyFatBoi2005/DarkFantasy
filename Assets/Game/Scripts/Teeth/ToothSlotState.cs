using System;
using System.Collections.Generic;

namespace DarkFantasy.Teeth
{
    /// <summary>Stable occupancy and reward deduplication; random choice is supplied by the authority.</summary>
    public sealed class ToothSlotState
    {
        readonly int capacity;
        readonly HashSet<string> grants = new HashSet<string>(StringComparer.Ordinal);
        public ulong Mask { get; private set; }
        public int Capacity => capacity;
        public int FreeCount
        {
            get { int n = 0; for (int i = 0; i < capacity; i++) if ((Mask & (1UL << i)) == 0) n++; return n; }
        }
        public ToothSlotState(int capacity)
        {
            if (capacity < 1 || capacity > 64) throw new ArgumentOutOfRangeException(nameof(capacity));
            this.capacity = capacity;
        }
        public bool TryGrant(string grantId, int freeIndex, out int slot)
        {
            slot = -1;
            if (string.IsNullOrEmpty(grantId) || grants.Contains(grantId) || freeIndex < 0 || freeIndex >= FreeCount) return false;
            for (int i = 0; i < capacity; i++)
            {
                if ((Mask & (1UL << i)) != 0) continue;
                if (freeIndex-- != 0) continue;
                Mask |= 1UL << i; grants.Add(grantId); slot = i; return true;
            }
            return false;
        }
        public string[] CaptureGrants() { var a = new string[grants.Count]; grants.CopyTo(a); Array.Sort(a, StringComparer.Ordinal); return a; }
        public void Restore(ulong mask, IEnumerable<string> grantIds)
        {
            ulong valid = capacity == 64 ? ulong.MaxValue : (1UL << capacity) - 1;
            if ((mask & ~valid) != 0) throw new ArgumentOutOfRangeException(nameof(mask));
            Mask = mask; grants.Clear();
            if (grantIds != null) foreach (string id in grantIds) if (!string.IsNullOrEmpty(id)) grants.Add(id);
        }
    }
}
