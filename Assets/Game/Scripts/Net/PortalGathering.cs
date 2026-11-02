using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Net
{
    /// <summary>Server-side gathering timer. Membership, loading and exits break continuity.</summary>
    public sealed class PortalGathering
    {
        readonly HashSet<ulong> roster = new HashSet<ulong>();
        public float Elapsed { get; private set; }
        public const float HoldSeconds = 3f;
        public float Progress => Mathf.Clamp01(Elapsed / HoldSeconds);
        public bool Complete => Elapsed >= HoldSeconds;

        public void Tick(IReadOnlyList<ulong> connected, int inside, bool allSpawnedAndSynchronized, float delta)
        {
            bool changed = roster.Count != connected.Count;
            for (int i = 0; i < connected.Count; i++) changed |= !roster.Contains(connected[i]);
            if (changed)
            {
                roster.Clear();
                for (int i = 0; i < connected.Count; i++) roster.Add(connected[i]);
                Elapsed = 0f;
            }
            if (connected.Count == 0 || inside != connected.Count || !allSpawnedAndSynchronized)
                Elapsed = 0f;
            else Elapsed = Mathf.Min(HoldSeconds, Elapsed + Mathf.Max(0f, delta));
        }

        public static bool Contains(Vector3 position) =>
            new Bounds(new Vector3(-25.8f, 1.7f, 0f), new Vector3(3.6f, 3.2f, 3.6f)).Contains(position);
    }
}
