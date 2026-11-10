using UnityEngine;

namespace DarkFantasy.Rendering
{
    // Baked editor output; water builders consume it without runtime terrain queries.
    public sealed class CoastalCliffProfile : ScriptableObject
    {
        [SerializeField] private float waterY = -29.7f;
        [SerializeField] private Vector2[] samples = new Vector2[0];
        public float WaterY => waterY;
        public int SampleCount => samples.Length;
        public float StartZ => samples.Length == 0 ? 0 : samples[0].x;
        public float EndZ => samples.Length == 0 ? 0 : samples[samples.Length - 1].x;
        public float EvaluateFootX(float z)
        {
            if (samples.Length == 0) throw new System.InvalidOperationException("Coast profile has no samples.");
            if (z <= StartZ) return samples[0].y;
            if (z >= EndZ) return samples[samples.Length - 1].y;
            int lo = 0, hi = samples.Length - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (samples[mid].x < z) lo = mid; else hi = mid; }
            return Mathf.Lerp(samples[lo].y, samples[hi].y, Mathf.InverseLerp(samples[lo].x, samples[hi].x, z));
        }
    }
}
