using System;
using System.Collections.Generic;
using UHPA.Locomotion;
using UnityEngine;

namespace UHPA.Baked
{
    /// <summary>
    /// Main-thread profile leases. Acquire/Release are lifetime operations, not frame work.
    /// A revision keeps its own snapshot until the last owner releases it.
    /// </summary>
    public static class UHPARigDataRegistry
    {
        private sealed class Entry
        {
            internal readonly UHPARigData Data;
            internal int References = 1;

            internal Entry(UHPARigData data)
            {
                Data = data;
            }
        }

        private static readonly List<Entry> entries = new List<Entry>();
        internal static int LiveCount => entries.Count;

        // Domain reload is handled by UHPA.Editor (RigDataReloadGuard) so Runtime never references UnityEditor.
        static UHPARigDataRegistry()
        {
            Application.quitting += DisposeAll;
        }

        public static UHPARigData Acquire(HumanoidMeasurements measurements)
        {
            if (measurements == null)
                throw new ArgumentNullException(nameof(measurements));
            var definition = measurements.Rig.Definition;
            foreach (var entry in entries)
            {
                var data = entry.Data;
                if (data.IsCreated && ReferenceEquals(data.Definition, definition)
                    && data.Revision == definition.Revision
                    && string.Equals(data.Fingerprint, definition.Fingerprint, StringComparison.Ordinal)
                    && SameScale(data.Body.RootScaleAtBind, measurements.RootScaleAtBind))
                {
                    entry.References++;
                    return data;
                }
            }

            var baked = UHPARigData.Bake(measurements);
            entries.Add(new Entry(baked));
            return baked;
        }

        public static void Release(UHPARigData data)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (!ReferenceEquals(entry.Data, data))
                    continue;
                entry.References--;
                if (entry.References == 0)
                {
                    entry.Data.Dispose();
                    entries.RemoveAt(i);
                }
                return;
            }
        }

        // Measurements are in metres, so one profile on differently scaled instances needs separate snapshots.
        private static bool SameScale(Unity.Mathematics.float3 baked, Vector3 captured)
        {
            const float relativeTolerance = 1e-5f;
            var current = new Unity.Mathematics.float3(captured.x, captured.y, captured.z);
            var difference = Unity.Mathematics.math.abs(baked - current);
            var limit = relativeTolerance * Unity.Mathematics.math.max(Unity.Mathematics.math.abs(baked), 1e-6f);
            return Unity.Mathematics.math.all(difference <= limit);
        }

        // With domain reload disabled the list survives play sessions; never carry stale leases in.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void DisposeAll()
        {
            foreach (var entry in entries)
                entry.Data.Dispose();
            entries.Clear();
        }
    }
}
