using System;
using System.Collections.Generic;

namespace DarkFantasy
{
    /// <summary>Inject one registry per live session; never share it across NetworkManagers.</summary>
    public sealed class ArtifactCooldownGroups
    {
        private readonly Dictionary<(ulong Actor, string Group), double> ready = new Dictionary<(ulong, string), double>();
        public double ReadyAt(ulong actor, string group)
            => !string.IsNullOrEmpty(group) && ready.TryGetValue((actor, group), out var value) ? value : 0;
        public void Set(ulong actor, string group, double until)
        {
            if (string.IsNullOrEmpty(group)) return;
            if (!ArtifactUseProfile.FiniteNonnegative(until)) throw new ArgumentOutOfRangeException(nameof(until));
            ready[(actor, group)] = Math.Max(ReadyAt(actor, group), until);
        }
        public void Expire(double now)
        {
            if (!ArtifactUseProfile.FiniteNonnegative(now)) return;
            var expired = new List<(ulong, string)>();
            foreach (var pair in ready) if (pair.Value <= now) expired.Add(pair.Key);
            foreach (var key in expired) ready.Remove(key);
        }
        public void RemoveActor(ulong actor)
        {
            var removed = new List<(ulong, string)>();
            foreach (var pair in ready) if (pair.Key.Actor == actor) removed.Add(pair.Key);
            foreach (var key in removed) ready.Remove(key);
        }
        public void Clear() => ready.Clear();
    }
}
