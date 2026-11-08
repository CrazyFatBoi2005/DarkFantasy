using System.Collections.Generic;
using UnityEngine;
namespace DarkFantasy.Noise
{
    public sealed class NoiseCalibration
    {
        readonly List<float> levels = new List<float>();
        public int Count => levels.Count;
        public void Clear() => levels.Clear();
        public void Add(float rms) { if (!float.IsNaN(rms) && !float.IsInfinity(rms)) levels.Add(Mathf.Clamp01(rms)); }
        public static float ResolveFloor(float percentile) => Mathf.Clamp(percentile * 1.25f + .001f, .001f, .95f);
        public bool TryFinish(out float floor)
        {
            floor = 0;
            if (levels.Count < 10) return false;
            levels.Sort();
            floor = ResolveFloor(levels[Mathf.Min(levels.Count - 1, Mathf.FloorToInt(levels.Count * .9f))]);
            return true;
        }
    }
}
