using System;
using UnityEngine;

namespace DarkFantasy.Noise
{
    public readonly struct NoiseEvent
    {
        public readonly string Source;
        public readonly NoiseKind Kind;
        public readonly Vector3 Position;
        public readonly double Time;
        public readonly float Intensity;
        public NoiseEvent(string source, Vector3 position, double time, float intensity, NoiseKind kind = NoiseKind.Other)
        { Kind = kind; Source = source; Position = position; Time = time; Intensity = intensity; }
    }

    public sealed class NoiseGate
    {
        public float Level { get; private set; }
        float held;
        bool latched;
        public void Reset() { Level = 0; held = 0; latched = false; }
        public static float Normalize(float rms, float floor, float ceiling) =>
            Mathf.Clamp01((rms - floor) / Mathf.Max(0.0001f, ceiling - floor));

        public bool Step(float input, float dt, float smoothing, float threshold, float hysteresis, float duration)
        {
            dt = Mathf.Max(0, dt);
            Level = Mathf.Lerp(Level, Mathf.Clamp01(input), 1 - Mathf.Exp(-dt / Mathf.Max(.001f, smoothing)));
            if (Level < Mathf.Max(0.001f, threshold - hysteresis)) { latched = false; held = 0; }
            if (latched) return false;
            if (Level < threshold) { held = 0; return false; }
            held += dt;
            if (held < duration) return false;
            latched = true;
            return true;
        }
    }
}
