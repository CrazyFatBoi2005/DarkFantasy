using System;
using UnityEngine;

namespace DarkFantasy.Noise
{
    public enum NoiseKind { Microphone, Footstep, Impact, Creature, Mechanism, Other }

    /// <summary>Scene-scoped event channel. Producers and consumers do not reference each other.</summary>
    public sealed class NoiseChannel : MonoBehaviour
    {
        public event Action<NoiseEvent> Submitted;
        public event Action<NoiseEvent> Confirmed;
        public static bool IsValid(NoiseEvent value) =>
            !string.IsNullOrEmpty(value.Source) && Enum.IsDefined(typeof(NoiseKind), value.Kind) &&
            IsFinite(value.Intensity) && value.Intensity >= 0 && value.Intensity <= 1 &&
            IsFinite(value.Position.x) && IsFinite(value.Position.y) && IsFinite(value.Position.z) &&
            !double.IsNaN(value.Time) && !double.IsInfinity(value.Time);
        static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        public bool Submit(NoiseEvent value)
        {
            if (!IsValid(value)) return false;
            Submitted?.Invoke(value);
            return true;
        }
        // Call only from authoritative simulation or a validated transport adapter.
        public bool Confirm(NoiseEvent value)
        {
            if (!IsValid(value)) return false;
            Confirmed?.Invoke(value);
            return true;
        }
    }
}
