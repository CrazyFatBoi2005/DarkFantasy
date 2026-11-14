using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Map
{
    public sealed class MapExploration
    {
        private readonly MapDefinition definition;
        private readonly ulong[] words;
        private readonly List<Vector4> circles = new List<Vector4>();
        public IReadOnlyList<Vector4> Circles => circles;
        public ulong[] Words => words;
        public int Revision { get; private set; }
        public int CircleGeneration { get; private set; }
        public MapExploration(MapDefinition definition)
        {
            if (definition == null || !definition.IsValid) throw new ArgumentException("Invalid map definition");
            this.definition = definition;
            words = new ulong[(definition.Width * definition.Height * definition.Floors.Length + 63) / 64];
        }
        public static bool InCircle(Vector2 point, Vector2 centre, float radius)
            => radius >= 0f && (point - centre).sqrMagnitude <= radius * radius;
        public bool Reveal(int floor, Vector2 centre, float radius)
        {
            if (floor < 0 || floor >= definition.Floors.Length || !Finite(centre) || !float.IsFinite(radius) || radius < 0f) return false;
            var bounds = definition.WorldBounds;
            float size = definition.CellSize;
            int left = Mathf.Max(0, Mathf.FloorToInt((centre.x - radius - bounds.xMin) / size));
            int right = Mathf.Min(definition.Width - 1, Mathf.FloorToInt((centre.x + radius - bounds.xMin) / size));
            int bottom = Mathf.Max(0, Mathf.FloorToInt((centre.y - radius - bounds.yMin) / size));
            int top = Mathf.Min(definition.Height - 1, Mathf.FloorToInt((centre.y + radius - bounds.yMin) / size));
            bool changed = false;
            for (int y = bottom; y <= top; y++) for (int x = left; x <= right; x++)
            {
                var point = new Vector2(bounds.xMin + (x + .5f) * size, bounds.yMin + (y + .5f) * size);
                if (!InCircle(point, centre, radius)) continue;
                int index = (floor * definition.Height + y) * definition.Width + x;
                ulong bit = 1UL << (index & 63);
                if ((words[index >> 6] & bit) != 0) continue;
                words[index >> 6] |= bit;
                changed = true;
            }
            if (changed) { circles.Add(new Vector4(centre.x, centre.y, radius, floor)); Revision++; }
            return changed;
        }
        public bool IsRevealed(int floor, int x, int y)
        {
            if (floor < 0 || floor >= definition.Floors.Length || x < 0 || y < 0 || x >= definition.Width || y >= definition.Height) return false;
            int index = (floor * definition.Height + y) * definition.Width + x;
            return (words[index >> 6] & (1UL << (index & 63))) != 0;
        }
        public bool IsRevealed(int floor, Vector2 point)
        {
            var b = definition.WorldBounds;
            return IsRevealed(floor, Mathf.FloorToInt((point.x - b.xMin) / definition.CellSize),
                Mathf.FloorToInt((point.y - b.yMin) / definition.CellSize));
        }
        public void SetCircles(IReadOnlyList<Vector4> values)
        {
            bool samePrefix = circles.Count <= values.Count;
            for (int i = 0; samePrefix && i < circles.Count; i++) samePrefix = circles[i].Equals(values[i]);
            if (!samePrefix) CircleGeneration++;
            circles.Clear();
            for (int i = 0; i < values.Count; i++) circles.Add(values[i]);
            Revision++;
        }
        public void SetWord(int index, ulong value)
        {
            if (index < 0 || index >= words.Length || words[index] == value) return;
            words[index] = value; Revision++;
        }
        public static bool Finite(Vector2 value) => float.IsFinite(value.x) && float.IsFinite(value.y);
        [Serializable] private sealed class Save
        {
            public int format = 2;
            public Vector4[] circles;
            public string location;
            public int layout;
            public int width;
            public int height;
            public Rect bounds;
            public float cellSize;
            public string[] floors;
            public string bits;
        }
        public string ToJson()
        {
            byte[] bytes = new byte[words.Length * 8];
            Buffer.BlockCopy(words, 0, bytes, 0, bytes.Length);
            var ids = new string[definition.Floors.Length];
            for (int i = 0; i < ids.Length; i++) ids[i] = definition.Floors[i].Id;
            return JsonUtility.ToJson(new Save { location = definition.LocationId, layout = definition.LayoutVersion,
                circles = circles.ToArray(), width = definition.Width, height = definition.Height, bounds = definition.WorldBounds, cellSize = definition.CellSize, floors = ids, bits = Convert.ToBase64String(bytes) });
        }
        public bool TryLoad(string json)
        {
            try
            {
                var save = JsonUtility.FromJson<Save>(json);
                if (save == null || (save.format != 1 && save.format != 2) || save.location != definition.LocationId || save.layout != definition.LayoutVersion
                    || save.bounds != definition.WorldBounds || save.cellSize != definition.CellSize
                    || save.width != definition.Width || save.height != definition.Height || save.floors == null || save.floors.Length != definition.Floors.Length) return false;
                for (int i = 0; i < save.floors.Length; i++) if (save.floors[i] != definition.Floors[i].Id) return false;
                var bytes = Convert.FromBase64String(save.bits);
                if (bytes.Length != words.Length * 8) return false;
                var loadedCircles = new List<Vector4>();
                if (save.format == 2)
                {
                    if (save.circles == null || save.circles.Length > definition.Width * definition.Height * definition.Floors.Length) return false;
                    foreach (var c in save.circles)
                    {
                        if (!Finite(new Vector2(c.x,c.y)) || !float.IsFinite(c.z) || c.z < 0 || !float.IsFinite(c.w)
                            || c.w != Mathf.Floor(c.w) || c.w < 0 || c.w >= definition.Floors.Length) return false;
                        loadedCircles.Add(c);
                    }
                }
                else
                {
                    // Legacy saves have no path centres; preserve their coverage with small overlapping disks.
                    var b = definition.WorldBounds;
                    for (int f = 0; f < definition.Floors.Length; f++)
                        for (int y = 0; y < definition.Height; y++) for (int x = 0; x < definition.Width; x++)
                        {
                            int index = (f * definition.Height + y) * definition.Width + x;
                            if ((bytes[index >> 3] & (1 << (index & 7))) == 0) continue;
                            loadedCircles.Add(new Vector4(b.xMin + (x + .5f) * definition.CellSize,
                                b.yMin + (y + .5f) * definition.CellSize, definition.CellSize * .707107f, f));
                        }
                }
                Buffer.BlockCopy(bytes, 0, words, 0, bytes.Length);
                SetCircles(loadedCircles); return true;
            }
            catch (Exception e) when (e is ArgumentException || e is FormatException) { return false; }
        }
    }
}
