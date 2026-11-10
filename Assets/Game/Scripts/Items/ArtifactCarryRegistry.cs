using System.Collections.Generic;

namespace DarkFantasy.Items
{
    /// <summary>One serialized authority path for physical item occupancy and transfer.</summary>
    public sealed class ArtifactCarryRegistry
    {
        public const ulong Nobody = ulong.MaxValue;
        public readonly struct Entry
        {
            public readonly ulong Instance, Carrier, Revision;
            public Entry(ulong instance, ulong carrier, ulong revision) { Instance = instance; Carrier = carrier; Revision = revision; }
        }
        private readonly Dictionary<ulong, Entry> items = new Dictionary<ulong, Entry>();
        private readonly Dictionary<ulong, ulong> carriers = new Dictionary<ulong, ulong>();
        public bool Register(ulong instance) { if (items.ContainsKey(instance)) return false; items.Add(instance, new Entry(instance, Nobody, 1)); return true; }
        public bool TryGet(ulong instance, out Entry entry) => items.TryGetValue(instance, out entry);
        public bool HasItem(ulong carrier) => carriers.ContainsKey(carrier);
        public bool IsHolder(ulong instance, ulong carrier, ulong revision) => items.TryGetValue(instance, out var entry) && entry.Carrier == carrier && entry.Revision == revision;
        public bool Take(ulong instance, ulong carrier, ulong revision)
        {
            if (carrier == Nobody || !items.TryGetValue(instance, out var entry) || entry.Revision != revision || entry.Carrier != Nobody || carriers.ContainsKey(carrier)) return false;
            items[instance] = new Entry(instance, carrier, entry.Revision + 1); carriers.Add(carrier, instance); return true;
        }
        public bool Release(ulong instance, ulong carrier, ulong revision)
        {
            if (!IsHolder(instance, carrier, revision)) return false;
            carriers.Remove(carrier); items[instance] = new Entry(instance, Nobody, revision + 1); return true;
        }
        public bool Transfer(ulong instance, ulong from, ulong to, ulong revision)
        {
            if (to == Nobody || to == from || carriers.ContainsKey(to) || !IsHolder(instance, from, revision)) return false;
            carriers.Remove(from); carriers.Add(to, instance); items[instance] = new Entry(instance, to, revision + 1); return true;
        }
        public void Remove(ulong instance) { if (!items.TryGetValue(instance, out var entry)) return; if (entry.Carrier != Nobody) carriers.Remove(entry.Carrier); items.Remove(instance); }
        public void Clear() { items.Clear(); carriers.Clear(); }
    }
}
