using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Hints
{
    public enum HintSignalState : byte { Inactive = 0, Active = 1, Completed = 2, Removed = 3 }

    public enum HintSignalConditionKind : byte
    {
        /// <summary>Only a script ends it.</summary>
        Manual = 0,
        /// <summary>Met when ReportTaskDone(RefId, client) was reported.</summary>
        TaskDone = 1,
        /// <summary>Met when the barrier RefId admits the client.</summary>
        BarrierAdmitted = 2,
    }

    [Serializable]
    public struct HintSignalCondition
    {
        public HintSignalConditionKind Kind;
        public string RefId;
        public static HintSignalCondition TaskDone(string encounterId) => new HintSignalCondition { Kind = HintSignalConditionKind.TaskDone, RefId = encounterId };
        public static HintSignalCondition BarrierAdmitted(string barrierId) => new HintSignalCondition { Kind = HintSignalConditionKind.BarrierAdmitted, RefId = barrierId };
    }

    /// <summary>
    /// The data contract of one target signal. A world marker and a future map mark both refer to the SAME record, so they always
    /// agree about target, recipients and state. The data has no picture, no label and no map coordinates: the future map adapter
    /// decides those. <see cref="Anchor"/> is the world position of the target.
    /// </summary>
    public sealed class HintSignalData
    {
        /// <summary>Stable signal id.</summary>
        public string Id;
        /// <summary>Id of the thing this signal points at (an item, a door, a zone). Shared with the future map mark.</summary>
        public string TargetId;
        public Vector3 Anchor;
        /// <summary>Who may ever see the signal. Null means everybody.</summary>
        public HintClientSet Recipients;
        /// <summary>When met for a client the signal becomes Completed for that client.</summary>
        public HintSignalCondition Completion;
        /// <summary>If true a completed signal is removed (disappears) for that client at once.</summary>
        public bool RemoveOnCompletion = true;
    }

    /// <summary>What a consumer (map adapter, test) sees for one signal and one client.</summary>
    public readonly struct HintSignalView : IEquatable<HintSignalView>
    {
        public readonly string Id;
        public readonly string TargetId;
        public readonly Vector3 Anchor;
        public readonly HintSignalState State;
        public readonly float Intensity;
        public HintSignalView(string id, string targetId, Vector3 anchor, HintSignalState state, float intensity)
        { Id = id; TargetId = targetId; Anchor = anchor; State = state; Intensity = intensity; }
        public bool Equals(HintSignalView o) => Id == o.Id && TargetId == o.TargetId && Anchor == o.Anchor && State == o.State && Mathf.Approximately(Intensity, o.Intensity);
        public override bool Equals(object obj) => obj is HintSignalView v && Equals(v);
        public override int GetHashCode() => Id != null ? Id.GetHashCode() : 0;
        public override string ToString() => Id + "->" + TargetId + " " + State + " x" + Intensity.ToString("0.##");
    }

    /// <summary>
    /// Receiver of signal data for one client. The future map implements this. It is called only when the view for the client
    /// actually changed, and once for every signal when the sink is attached.
    /// </summary>
    public interface IHintSignalSink
    {
        void OnSignalChanged(in HintSignalView view);
    }

    /// <summary>Test and lab sink: records everything it receives.</summary>
    public sealed class HintSignalRecordingSink : IHintSignalSink
    {
        public readonly List<HintSignalView> History = new List<HintSignalView>();
        private readonly Dictionary<string, HintSignalView> latest = new Dictionary<string, HintSignalView>();
        public event Action Changed;
        public IReadOnlyDictionary<string, HintSignalView> Latest => latest;
        public void OnSignalChanged(in HintSignalView view)
        {
            History.Add(view); latest[view.Id] = view; Changed?.Invoke();
        }
        public HintSignalState StateOf(string id) => latest.TryGetValue(id, out var v) ? v.State : HintSignalState.Inactive;
    }

    /// <summary>
    /// All signals known on one machine. The server registry is authoritative. A client registry gets the same sets by replication.
    /// Per signal and client the state is: Removed, else Completed, else Active (if active and addressed), else Inactive.
    /// </summary>
    public sealed class HintSignalRegistry
    {
        internal sealed class Record
        {
            public HintSignalData Data;
            public readonly HintClientSet Active = new HintClientSet();
            public readonly HintClientSet Completed = new HintClientSet();
            public readonly HintClientSet Removed = new HintClientSet();
            public float Intensity = 1f;
        }

        private readonly Dictionary<string, Record> records = new Dictionary<string, Record>();
        private readonly List<(IHintSignalSink sink, ulong client, Dictionary<string, HintSignalView> sent)> sinks
            = new List<(IHintSignalSink, ulong, Dictionary<string, HintSignalView>)>();

        internal IEnumerable<KeyValuePair<string, Record>> Records => records;
        public IEnumerable<string> Ids => records.Keys;
        public bool Contains(string id) => id != null && records.ContainsKey(id);

        public void Register(HintSignalData data)
        {
            if (data == null || !HintIds.IsValid(data.Id)) throw new ArgumentException("Signal id is missing or too long.");
            if (!records.TryGetValue(data.Id, out var record)) records[data.Id] = record = new Record();
            record.Data = data;
            Notify(data.Id);
        }

        public bool Unregister(string id)
        {
            if (!records.Remove(id ?? "")) return false;
            foreach (var s in sinks) s.sent.Remove(id);
            return true;
        }

        public HintSignalData GetData(string id) => records.TryGetValue(id ?? "", out var r) ? r.Data : null;

        public float GetIntensity(string id) => records.TryGetValue(id ?? "", out var r) ? r.Intensity : 0f;

        public HintSignalState GetState(string id, ulong clientId)
        {
            if (!records.TryGetValue(id ?? "", out var r)) return HintSignalState.Inactive;
            if (r.Removed.Has(clientId)) return HintSignalState.Removed;
            if (r.Completed.Has(clientId)) return HintSignalState.Completed;
            bool addressed = r.Data.Recipients == null || r.Data.Recipients.Has(clientId);
            return addressed && r.Active.Has(clientId) ? HintSignalState.Active : HintSignalState.Inactive;
        }

        public HintSignalView GetView(string id, ulong clientId)
        {
            var r = records[id];
            return new HintSignalView(id, r.Data.TargetId, r.Data.Anchor, GetState(id, clientId), r.Intensity);
        }

        // ------------------------------------------------------------------ mutation (server side, or replication on a client)

        public bool SetActive(string id, ulong clientId, bool active)
        {
            if (!records.TryGetValue(id ?? "", out var r)) return false;
            bool changed = active ? r.Active.Add(clientId) : r.Active.Remove(clientId);
            if (changed) Notify(id);
            return changed;
        }

        public bool SetActiveAll(string id, bool active)
        {
            if (!records.TryGetValue(id ?? "", out var r)) return false;
            bool changed = active ? r.Active.AddAll() : r.Active.Clear();
            if (changed) Notify(id);
            return changed;
        }

        public bool SetIntensity(string id, float intensity)
        {
            if (!records.TryGetValue(id ?? "", out var r) || float.IsNaN(intensity) || float.IsInfinity(intensity)) return false;
            intensity = Mathf.Clamp01(intensity);
            if (Mathf.Approximately(r.Intensity, intensity)) return false;
            r.Intensity = intensity; Notify(id); return true;
        }

        /// <summary>Marks the signal completed for the client and removes it if the data says so. Idempotent.</summary>
        public bool Complete(string id, ulong clientId)
        {
            if (!records.TryGetValue(id ?? "", out var r)) return false;
            bool changed = r.Completed.Add(clientId);
            if (r.Data.RemoveOnCompletion) changed |= r.Removed.Add(clientId);
            if (changed) Notify(id);
            return changed;
        }

        public bool Remove(string id, ulong clientId)
        {
            if (!records.TryGetValue(id ?? "", out var r)) return false;
            bool changed = r.Removed.Add(clientId);
            if (changed) Notify(id);
            return changed;
        }

        /// <summary>Forgets completion and removal for the client (restored progress says the condition is not met).</summary>
        public bool Reopen(string id, ulong clientId)
        {
            if (!records.TryGetValue(id ?? "", out var r)) return false;
            bool changed = r.Completed.Remove(clientId);
            changed |= r.Removed.Remove(clientId);
            if (changed) Notify(id);
            return changed;
        }

        /// <summary>Called when a task is reported: completes every signal whose completion condition is that task.</summary>
        public int NotifyTaskDone(string encounterId, ulong clientId)
        {
            int n = 0;
            foreach (var kv in new List<KeyValuePair<string, Record>>(records))
            {
                var c = kv.Value.Data.Completion;
                if (c.Kind == HintSignalConditionKind.TaskDone && c.RefId == encounterId && Complete(kv.Key, clientId)) n++;
            }
            return n;
        }

        public int NotifyBarrierAdmitted(string barrierId, ulong clientId)
        {
            int n = 0;
            foreach (var kv in new List<KeyValuePair<string, Record>>(records))
            {
                var c = kv.Value.Data.Completion;
                if (c.Kind == HintSignalConditionKind.BarrierAdmitted && c.RefId == barrierId && Complete(kv.Key, clientId)) n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ replication support (client side)

        internal void ClearReplicated(string id)
        {
            if (!records.TryGetValue(id, out var r)) return;
            r.Active.Clear(); r.Completed.Clear(); r.Removed.Clear(); r.Intensity = 1f;
        }

        internal void RestoreSet(string id, int which, byte op, ulong clientId)
        {
            if (!records.TryGetValue(id, out var r)) return;
            (which == 0 ? r.Active : which == 1 ? r.Completed : r.Removed).Restore(op, clientId);
        }

        internal void RestoreIntensity(string id, float value)
        {
            if (records.TryGetValue(id, out var r)) r.Intensity = value;
        }

        // ------------------------------------------------------------------ sinks

        /// <summary>Attaches a sink for one client. It immediately receives the current view of every signal.</summary>
        public void AddSink(IHintSignalSink sink, ulong clientId)
        {
            if (sink == null) return;
            var sent = new Dictionary<string, HintSignalView>();
            sinks.Add((sink, clientId, sent));
            foreach (var id in new List<string>(records.Keys)) NotifyOne(sink, clientId, sent, id);
        }

        public void RemoveSink(IHintSignalSink sink) => sinks.RemoveAll(s => s.sink == sink);

        /// <summary>Re-sends changed views. Call after replication replaced sets without going through the mutators.</summary>
        public void NotifyAll() { foreach (var id in new List<string>(records.Keys)) Notify(id); }

        private void Notify(string id)
        {
            foreach (var s in sinks.ToArray()) NotifyOne(s.sink, s.client, s.sent, id);
        }

        private void NotifyOne(IHintSignalSink sink, ulong client, Dictionary<string, HintSignalView> sent, string id)
        {
            if (!records.ContainsKey(id)) return;
            var view = GetView(id, client);
            if (sent.TryGetValue(id, out var old) && old.Equals(view)) return;
            // A signal that never was visible and is not visible now is not worth a message, except for the first replay.
            sent[id] = view;
            sink.OnSignalChanged(view);
        }
    }
}
