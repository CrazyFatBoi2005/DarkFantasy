using System;
using UnityEngine;

namespace DarkFantasy.Map
{
    [CreateAssetMenu(menuName = "Dark Fantasy/Map Definition")]
    public sealed class MapDefinition : ScriptableObject
    {
        public enum LandmarkKind { Legacy, Door, Lock, Stairs, Lift, Lever, Station, Object, Exit }

        [Serializable]
        public sealed class Landmark
        {
            [SerializeField] private string id;
            [SerializeField] private string label;
            [SerializeField] private Vector2 position;
            [SerializeField] private LandmarkKind kind;
            public string Id => id;
            public LandmarkKind Kind => kind;
            public string Label => label;
            public Vector2 Position => position;
        }
        [Serializable]
        public sealed class Floor
        {
            [SerializeField] private string id;
            [SerializeField] private string label;
            [SerializeField] private float minHeight;
            [SerializeField] private float maxHeight = 4f;
            [Tooltip("World height of pings on this floor, including unvisited points.")]
            [SerializeField] private float markerHeight = 1f;
            [SerializeField] private Texture2D plan;
            [Tooltip("Optional cartographic base. Exploration still controls routes and landmarks.")]
            [SerializeField] private Texture2D terrain;
            [Tooltip("Optional finished map artwork covering the definition's world bounds.")]
            [SerializeField] private Texture2D illustration;
            [SerializeField] private Texture2D localPlan;
            [Tooltip("World XZ bounds of optional replacement artwork within the floor.")]
            [SerializeField] private Rect localPlanBounds;
            [Tooltip("Optional bounds of the floor content used to set the opening scale and frame inactive floors.")]
            [SerializeField] private Rect overviewBounds;
            [SerializeField] private Landmark[] landmarks = Array.Empty<Landmark>();
            public string Id => id;
            public string Label => label;
            public float MinHeight => minHeight;
            public float MaxHeight => maxHeight;
            public float MarkerHeight => markerHeight;
            public Texture2D Plan => plan;
            public Texture2D Terrain => terrain;
            public Texture2D Illustration => illustration;
            public Texture2D LocalPlan => localPlan;
            public Rect LocalPlanBounds => localPlanBounds;
            public Rect OverviewBounds => overviewBounds;
            public Landmark[] Landmarks => landmarks;
        }
        [SerializeField] private string locationId = "location";
        [Tooltip("Increment when floor geometry changes. Old exploration is not applied to a new layout.")]
        [SerializeField] private int layoutVersion = 1;
        [SerializeField] private Rect worldBounds = new Rect(-32, -32, 64, 64);
        [Min(.25f)] [SerializeField] private float cellSize = 1f;
        [SerializeField] private Floor[] floors = Array.Empty<Floor>();
        public string LocationId => locationId;
        public int LayoutVersion => layoutVersion;
        public Rect WorldBounds => worldBounds;
        public float CellSize => cellSize;
        public Floor[] Floors => floors;
        public int Width => Mathf.CeilToInt(worldBounds.width / Mathf.Max(.25f, cellSize));
        public int Height => Mathf.CeilToInt(worldBounds.height / Mathf.Max(.25f, cellSize));
        public bool IsValid => floors != null && floors.Length > 0 && floors.Length <= 16
            && Width > 0 && Height > 0 && (long)Width * Height * floors.Length <= 131072
            && !string.IsNullOrWhiteSpace(locationId);
        public int FloorAt(float height)
        {
            for (int i = 0; i < floors.Length; i++)
                if (height >= floors[i].MinHeight && height < floors[i].MaxHeight) return i;
            return -1;
        }
        public Vector2 WorldToUv(Vector2 point) => new Vector2(
            (point.x - worldBounds.xMin) / worldBounds.width,
            (point.y - worldBounds.yMin) / worldBounds.height);
        public Vector2 UvToWorld(Vector2 uv) => new Vector2(
            worldBounds.xMin + uv.x * worldBounds.width,
            worldBounds.yMin + uv.y * worldBounds.height);
    }
}
