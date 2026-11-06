using System;
using UnityEngine;

namespace UHPA.Anatomy
{
    /// <summary>Eight descending bands, metres in the bind root rotation frame. Empty means uncalibrated.</summary>
    [Serializable]
    public struct ArmClearanceProfile
    {
        public const int BandCount = 8;
        [SerializeField] private float[] bandHeights, lateral, front, back;
        public float[] BandHeights => bandHeights == null ? Array.Empty<float>() : (float[])bandHeights.Clone();
        public float[] Lateral => lateral == null ? Array.Empty<float>() : (float[])lateral.Clone();
        public float[] Front => front == null ? Array.Empty<float>() : (float[])front.Clone();
        public float[] Back => back == null ? Array.Empty<float>() : (float[])back.Clone();
        public bool IsCalibrated => bandHeights != null && bandHeights.Length == BandCount
            && lateral != null && lateral.Length == BandCount && front != null && front.Length == BandCount
            && back != null && back.Length == BandCount;
        public ArmClearanceProfile(float[] heights, float[] widths, float[] fronts, float[] backs)
        {
            if (heights == null || widths == null || fronts == null || backs == null
                || heights.Length != BandCount || widths.Length != BandCount
                || fronts.Length != BandCount || backs.Length != BandCount)
                throw new ArgumentException("Arm clearance requires eight bands per side.");
            for (int i = 0; i < BandCount; i++)
                if (!Finite(heights[i]) || !Finite(widths[i]) || !Finite(fronts[i]) || !Finite(backs[i])
                    || widths[i] < 0 || fronts[i] < backs[i] || (i > 0 && heights[i] >= heights[i - 1]))
                    throw new ArgumentException("Arm clearance bands must be finite, descending and ordered.");
            bandHeights = (float[])heights.Clone(); lateral = (float[])widths.Clone();
            front = (float[])fronts.Clone(); back = (float[])backs.Clone();
        }
        public ArmClearanceProfile Copy() => IsCalibrated
            ? new ArmClearanceProfile(bandHeights, lateral, front, back) : default;
        private static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
