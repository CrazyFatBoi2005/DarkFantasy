using UnityEngine;

namespace DarkFantasy.Map
{
    public sealed class MapReadingMotion
    {
        public float Progress { get; private set; }
        public bool Requested { get; private set; }
        public bool ScreenReady => Requested && Progress >= 1f;
        public void SetReading(bool value, bool immediate = false)
        {
            Requested = value;
            if (immediate) Progress = value ? 1f : 0f;
        }
        public void Step(float deltaTime, float openSeconds, float closeSeconds)
            => Progress = Advance(Progress, Requested, deltaTime, openSeconds, closeSeconds);
        public static float Advance(float progress, bool reading, float deltaTime, float openSeconds, float closeSeconds)
        {
            if (!float.IsFinite(progress)) progress = 0f;
            if (!float.IsFinite(deltaTime) || deltaTime <= 0f) return Mathf.Clamp01(progress);
            float seconds = reading ? openSeconds : closeSeconds;
            if (!float.IsFinite(seconds) || seconds <= 0f) return reading ? 1f : 0f;
            return Mathf.MoveTowards(Mathf.Clamp01(progress), reading ? 1f : 0f, deltaTime / seconds);
        }
        public static float Segment(float progress, float start, float end)
            => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, progress));
    }
}
