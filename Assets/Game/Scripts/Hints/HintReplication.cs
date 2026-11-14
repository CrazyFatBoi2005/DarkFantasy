using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;

namespace DarkFantasy.Hints
{
    /// <summary>One replicated fact about a barrier, world text or signal. Small and value-comparable so a NetworkList can diff it.</summary>
    public struct HintStateEntry : INetworkSerializable, IEquatable<HintStateEntry>
    {
        public const byte DomainBarrierAdmitted = 1, DomainTextShown = 2, DomainSignalActive = 3,
            DomainSignalCompleted = 4, DomainSignalRemoved = 5, DomainSignalIntensity = 6;
        public const byte OpAll = 0, OpInclude = 1, OpExclude = 2, OpValue = 3;

        public byte Domain;
        public byte Op;
        public FixedString64Bytes Id;
        public ulong Client;
        public float Amount;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Domain);
            serializer.SerializeValue(ref Op);
            serializer.SerializeValue(ref Id);
            serializer.SerializeValue(ref Client);
            serializer.SerializeValue(ref Amount);
        }

        public bool Equals(HintStateEntry o) => Domain == o.Domain && Op == o.Op && Id.Equals(o.Id) && Client == o.Client && Amount == o.Amount;
        public override bool Equals(object obj) => obj is HintStateEntry e && Equals(e);
        public override int GetHashCode() => unchecked(((Domain * 397) ^ Op) * 397 ^ Id.GetHashCode() ^ Client.GetHashCode());
        public override string ToString() => Domain + "/" + Op + " " + Id + " c" + Client + " " + Amount;
    }

    /// <summary>Replicated override of the words of a world text.</summary>
    public struct HintTextEntry : INetworkSerializable, IEquatable<HintTextEntry>
    {
        public FixedString64Bytes Id;
        public FixedString512Bytes Text;
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Id);
            serializer.SerializeValue(ref Text);
        }
        public bool Equals(HintTextEntry o) => Id.Equals(o.Id) && Text.Equals(o.Text);
        public override bool Equals(object obj) => obj is HintTextEntry e && Equals(e);
        public override int GetHashCode() => Id.GetHashCode();
    }

    /// <summary>
    /// Everything about barriers, world texts and signals that must reach every client, including late joiners.
    /// The server mutates it; a client replaces it from the replicated entries. It has no engine objects: components only read it.
    /// </summary>
    public sealed class HintStateModel
    {
        private readonly Dictionary<string, HintClientSet> barriers = new Dictionary<string, HintClientSet>();
        private readonly Dictionary<string, HintClientSet> texts = new Dictionary<string, HintClientSet>();
        private readonly Dictionary<string, string> textOverrides = new Dictionary<string, string>();
        public HintSignalRegistry Signals { get; } = new HintSignalRegistry();
        /// <summary>Raised after any barrier or text change. Views refresh from the model.</summary>
        public int Revision { get; private set; }
        public void Touch() { Revision++; }

        public HintClientSet Barrier(string id) => Get(barriers, id);
        public HintClientSet Text(string id) => Get(texts, id);
        public bool TryGetTextOverride(string id, out string text) => textOverrides.TryGetValue(id, out text);
        public IEnumerable<string> BarrierIds => barriers.Keys;
        public IEnumerable<string> TextIds => texts.Keys;
        public IReadOnlyDictionary<string, string> TextOverrides => textOverrides;

        /// <summary>Client side: replaces all word overrides by the replicated ones.</summary>
        public void ReplaceTextOverrides(IEnumerable<KeyValuePair<string, string>> items)
        {
            textOverrides.Clear();
            foreach (var kv in items) textOverrides[kv.Key] = kv.Value;
            Revision++;
        }

        public bool SetTextOverride(string id, string text)
        {
            if (textOverrides.TryGetValue(id, out var old) && old == text) return false;
            textOverrides[id] = text; Revision++; return true;
        }

        private HintClientSet Get(Dictionary<string, HintClientSet> map, string id)
        {
            if (!map.TryGetValue(id, out var set)) map[id] = set = new HintClientSet();
            return set;
        }
    }

    /// <summary>Pure conversion between <see cref="HintStateModel"/> and replicated entries, plus the minimal diff for a NetworkList.</summary>
    public static class HintReplication
    {
        public static void Encode(HintStateModel model, List<HintStateEntry> output)
        {
            output.Clear();
            foreach (var id in model.BarrierIds) EncodeSet(HintStateEntry.DomainBarrierAdmitted, id, model.Barrier(id), output);
            foreach (var id in model.TextIds) EncodeSet(HintStateEntry.DomainTextShown, id, model.Text(id), output);
            foreach (var kv in model.Signals.Records)
            {
                EncodeSet(HintStateEntry.DomainSignalActive, kv.Key, kv.Value.Active, output);
                EncodeSet(HintStateEntry.DomainSignalCompleted, kv.Key, kv.Value.Completed, output);
                EncodeSet(HintStateEntry.DomainSignalRemoved, kv.Key, kv.Value.Removed, output);
                if (!UnityEngine.Mathf.Approximately(kv.Value.Intensity, 1f))
                    output.Add(new HintStateEntry { Domain = HintStateEntry.DomainSignalIntensity, Op = HintStateEntry.OpValue, Id = kv.Key, Amount = kv.Value.Intensity });
            }
        }

        private static void EncodeSet(byte domain, string id, HintClientSet set, List<HintStateEntry> output)
        {
            if (set.IsAll) output.Add(new HintStateEntry { Domain = domain, Op = HintStateEntry.OpAll, Id = id });
            foreach (var c in set.Included) output.Add(new HintStateEntry { Domain = domain, Op = HintStateEntry.OpInclude, Id = id, Client = c });
            foreach (var c in set.Excluded) output.Add(new HintStateEntry { Domain = domain, Op = HintStateEntry.OpExclude, Id = id, Client = c });
        }

        /// <summary>Replaces all replicated sets of the model by the entries. Registered signal data is kept.</summary>
        public static void Decode(IEnumerable<HintStateEntry> entries, HintStateModel model)
        {
            foreach (var id in new List<string>(model.BarrierIds)) model.Barrier(id).Clear();
            foreach (var id in new List<string>(model.TextIds)) model.Text(id).Clear();
            foreach (var id in new List<string>(model.Signals.Ids))
                model.Signals.ClearReplicated(id);
            foreach (var e in entries)
            {
                string id = e.Id.ToString();
                switch (e.Domain)
                {
                    case HintStateEntry.DomainBarrierAdmitted: model.Barrier(id).Restore(e.Op, e.Client); break;
                    case HintStateEntry.DomainTextShown: model.Text(id).Restore(e.Op, e.Client); break;
                    case HintStateEntry.DomainSignalActive: model.Signals.RestoreSet(id, 0, e.Op, e.Client); break;
                    case HintStateEntry.DomainSignalCompleted: model.Signals.RestoreSet(id, 1, e.Op, e.Client); break;
                    case HintStateEntry.DomainSignalRemoved: model.Signals.RestoreSet(id, 2, e.Op, e.Client); break;
                    case HintStateEntry.DomainSignalIntensity: model.Signals.RestoreIntensity(id, e.Amount); break;
                }
            }
            model.Signals.NotifyAll();
            model.Touch();
        }

        /// <summary>Minimal change from <paramref name="current"/> to <paramref name="desired"/>.</summary>
        public static void Diff(IReadOnlyList<HintStateEntry> current, IReadOnlyList<HintStateEntry> desired,
            List<HintStateEntry> toRemove, List<HintStateEntry> toAdd)
        {
            toRemove.Clear(); toAdd.Clear();
            var want = new HashSet<HintStateEntry>(desired);
            var have = new HashSet<HintStateEntry>(current);
            foreach (var e in current) if (!want.Contains(e)) toRemove.Add(e);
            foreach (var e in desired) if (!have.Contains(e)) toAdd.Add(e);
        }
    }
}
