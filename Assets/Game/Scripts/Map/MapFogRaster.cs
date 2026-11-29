using System;
using UnityEngine;

namespace DarkFantasy.Map
{
    // Independent of exploration cells: each sample measures distance to an actual path-centred circle.
    public sealed class MapFogRaster
    {
        public int Width { get; }
        public int Height { get; }
        public Color32[] Pixels { get; }
        private readonly Rect bounds;
        private readonly float pixelWidth, pixelHeight;
        private int applied;
        private int generation = -1;
        public MapFogRaster(Rect bounds, int longestSide = 2048)
        {
            this.bounds = bounds;
            float scale = longestSide / Mathf.Max(bounds.width, bounds.height);
            Width = Mathf.Max(1, Mathf.CeilToInt(bounds.width * scale));
            Height = Mathf.Max(1, Mathf.CeilToInt(bounds.height * scale));
            pixelWidth = bounds.width / Width; pixelHeight = bounds.height / Height;
            Pixels = new Color32[Width * Height]; Reset();
        }
        public void Reset()
        {
            Array.Fill(Pixels, new Color32(255, 255, 255, 255)); applied = 0;
        }
        public void Apply(MapExploration exploration, int floor)
        {
            if (generation != exploration.CircleGeneration) { Reset(); generation = exploration.CircleGeneration; }
            for (; applied < exploration.Circles.Count; applied++)
            {
                var c = exploration.Circles[applied];
                if ((int)c.w != floor) continue;
                float edge = Mathf.Max(pixelWidth, pixelHeight);
                int left = Mathf.Clamp(Mathf.FloorToInt((c.x - c.z - edge - bounds.xMin) / pixelWidth), 0, Width - 1);
                int right = Mathf.Clamp(Mathf.CeilToInt((c.x + c.z + edge - bounds.xMin) / pixelWidth), 0, Width - 1);
                int bottom = Mathf.Clamp(Mathf.FloorToInt((c.y - c.z - edge - bounds.yMin) / pixelHeight), 0, Height - 1);
                int top = Mathf.Clamp(Mathf.CeilToInt((c.y + c.z + edge - bounds.yMin) / pixelHeight), 0, Height - 1);
                for (int y = bottom; y <= top; y++) for (int x = left; x <= right; x++)
                {
                    int index = y * Width + x;
                    if (Pixels[index].a == 0) continue;
                    var point = new Vector2(bounds.xMin + (x + .5f) * pixelWidth, bounds.yMin + (y + .5f) * pixelHeight);
                    byte alpha = FogAlpha(point, new Vector2(c.x, c.y), c.z, edge);
                    if (alpha < Pixels[index].a) Pixels[index].a = alpha;
                }
            }
        }
        public bool IsRevealed(Vector2 point)
        {
            if (!MapExploration.Finite(point) || !bounds.Contains(point)) return false;
            int x = Mathf.Clamp(Mathf.FloorToInt((point.x - bounds.xMin) / pixelWidth), 0, Width - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt((point.y - bounds.yMin) / pixelHeight), 0, Height - 1);
            return Pixels[y * Width + x].a <= 127;
        }

        public static byte FogAlpha(Vector2 point, Vector2 centre, float radius, float edge)
            => (byte)Mathf.RoundToInt(255 * Mathf.Clamp01((Vector2.Distance(point, centre) - radius) / edge + .5f));
    }
}
