using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Map
{
    // Shared per session/floor: four readers must not allocate four full-size exploration masks.
    [DisallowMultipleComponent]
    public sealed class MapPaperSurface : MonoBehaviour
    {
        private sealed class Surface
        {
            public Material Material;
            public Texture2D Fog;
            public MapFogRaster Raster;
            public MapExploration Exploration;
            public int Revision = -1;
        }
        private readonly Dictionary<int, Surface> floors = new Dictionary<int, Surface>();
        private MapDefinition definition;
        public Material Get(MapSession session, int floor)
        {
            if (!session || !session.Definition || session.Exploration == null || floor < 0 || floor >= session.Definition.Floors.Length) return null;
            if (definition != session.Definition) { Clear(); definition = session.Definition; }
            if (!floors.TryGetValue(floor, out var surface))
            {
                var shader = Resources.Load<Shader>("Map/ReadingPaper");
                if (!shader) return null;
                surface = new Surface { Material = new Material(shader) { name = "Map paper floor " + floor } };
                surface.Raster = new MapFogRaster(definition.WorldBounds, 512);
                surface.Fog = new Texture2D(surface.Raster.Width, surface.Raster.Height, TextureFormat.RGBA32, false)
                { name = "Physical map fog " + floor, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                surface.Material.SetTexture("_Plan", definition.Floors[floor].Plan ? definition.Floors[floor].Plan : Texture2D.blackTexture);
                surface.Material.SetTexture("_Fog", surface.Fog);
                floors.Add(floor, surface);
            }
            if (surface.Exploration != session.Exploration || surface.Revision != session.Exploration.Revision)
            {
                if (surface.Exploration != session.Exploration) surface.Raster.Reset();
                surface.Raster.Apply(session.Exploration, floor);
                surface.Fog.SetPixels32(surface.Raster.Pixels); surface.Fog.Apply(false);
                surface.Exploration = session.Exploration; surface.Revision = session.Exploration.Revision;
            }
            return surface.Material;
        }
        private void Clear()
        {
            foreach (var surface in floors.Values)
            {
                if (surface.Material) Destroy(surface.Material);
                if (surface.Fog) Destroy(surface.Fog);
            }
            floors.Clear();
        }
        private void OnDestroy() => Clear();
    }
}
