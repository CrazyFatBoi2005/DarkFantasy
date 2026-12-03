using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Paths;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class ConveyorMeadowDensityBake
    {
        private const string ScenePath = "Assets/Game/Scenes/FranksConveyor.unity";
        private const string MapPath = "Assets/Game/Art/MeadowPathSources/ConveyorGrassDensity.png";
        private const string MeshPath = "Assets/Game/Art/MeadowPathSources/ConveyorGrassDensityMeshes.asset";
        private const string GroupName = "Meadow | F6 grass density";
        private const int Seed = 65517;
        private const int Width = 240;
        private const int Height = 792;
        private const int MaxTufts = 9000;
        private const float CellSize = .42f;
        private const float TileSize = 18f;
        // Fixed world coordinates keep painted pixels in place when the route mask is rebaked.
        private static readonly Rect MapBounds = new(-32, -170, 80, 264);

        [MenuItem("Dark Fantasy/Environment/Conveyor Grass/Generate Density Map")]
        public static void GenerateMap()
        {
            var site = new Site();
            var distances = GetDistanceFromPath(site);
            var pixels = new Color32[Width * Height];
            int path = 0, footprints = 0, growth = 0;
            float metresPerPixel = MapBounds.width / Width;
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int index = y * Width + x;
                byte shade = 0;
                Vector2 world = PixelToWorld(x, y);
                float distance = distances[index] * metresPerPixel;
                if (distance == 0)
                    path++;
                else if (distance < 35 && site.TryGround(world, out var hit))
                {
                    if (site.IsOccupied(hit.point))
                        footprints++;
                    else
                    {
                        float broadPatches = Mathf.PerlinNoise(world.x * .18f + 35f, world.y * .18f + 79f);
                        float smallerPatches = Mathf.PerlinNoise(world.x * .44f + 110f, world.y * .44f + 93f);
                        float patches = Smooth(.26f, .73f, .78f * broadPatches + .22f * smallerPatches);
                        float verge = Smooth(.42f, 1.48f, distance) * Mathf.Lerp(1, .26f, Smooth(7f, 28f, distance));
                        float slope = Smooth(.73f, .915f, hit.normal.y);
                        shade = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(verge * slope * (.20f + .87f * patches)));
                        if (shade > 0) growth++;
                    }
                }
                pixels[index] = new Color32(shade, shade, shade, 255);
            }

            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false, true);
            try
            {
                texture.SetPixels32(pixels);
                texture.Apply();
                File.WriteAllBytes(MapPath, texture.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(texture); }
            AssetDatabase.ImportAsset(MapPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(MapPath);
            importer.sRGBTexture = false;
            importer.isReadable = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            Debug.Log($"Conveyor grass density map: {Width} × {Height}; {path} road pixels and {footprints} occupied pixels at zero; {growth} pixels with vegetation.");
        }

        [MenuItem("Dark Fantasy/Environment/Conveyor Grass/Bake Meadow from Density Map")]
        public static void Bake()
        {
            var site = new Site();
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(MapPath);
            if (!map || !map.isReadable || map.width != Width || map.height != Height)
                throw new InvalidOperationException($"Expected a readable {Width} × {Height} density map at {MapPath}.");

            var tileChoices = SelectTufts(site, map);
            var existingRoot = site.Layer.transform.Find(GroupName);
            var root = existingRoot ? existingRoot.gameObject : new GameObject(GroupName);
            if (!existingRoot)
            {
                Undo.RegisterCreatedObjectUndo(root, "Add F6 density meadow");
                Undo.SetTransformParent(root.transform, site.Layer.transform, "Group F6 density meadow");
            }

            var originalChunks = site.Layer.Chunks.Where(chunk => !chunk.target.transform.IsChildOf(root.transform)).ToList();
            var material = originalChunks[0].target.GetComponent<MeshRenderer>().sharedMaterial;
            if (!material || material.GetFloat("_UseConveyorBladeAlbedo") < .5f)
                throw new InvalidOperationException("The existing meadow cards must have the F6 blade paint enabled.");
            var meshes = AssetDatabase.LoadAllAssetsAtPath(MeshPath).OfType<Mesh>().ToDictionary(mesh => mesh.name);
            var activeTiles = new HashSet<Transform>();
            int bakedTufts = 0;
            bool updateAssets = meshes.Count > 0;
            if (updateAssets)
                AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var tile in tileChoices)
                {
                    string tileName = $"Density {tile.Key.x} {tile.Key.y}";
                    var child = root.transform.Find(tileName);
                    GameObject obj;
                    if (child)
                    {
                        obj = child.gameObject;
                        Undo.RecordObject(obj, "Update meadow density tile");
                        obj.SetActive(true);
                    }
                    else
                    {
                        obj = new GameObject(tileName, typeof(MeshFilter), typeof(MeshRenderer));
                        Undo.RegisterCreatedObjectUndo(obj, "Add meadow density tile");
                        Undo.SetTransformParent(obj.transform, root.transform, "Group meadow density tile");
                    }
                    activeTiles.Add(obj.transform);

                    var source = MakeCards(obj.transform, tile.ToArray(), tile.Key);
                    var localToWorld = obj.transform.localToWorldMatrix;
                    source.triangles = MeadowRouteExclusionBuilder.Filter(source, localToWorld, site.IsOccupied);
                    var visible = Object.Instantiate(source);
                    visible.triangles = MeadowRouteExclusionBuilder.Filter(source, localToWorld,
                        point => MeadowRouteExclusionBuilder.Covered(site.Route, point));
                    bakedTufts += visible.triangles.Length / 12;
                    source = SaveMesh(source, tileName + " source", meshes);
                    visible = SaveMesh(visible, tileName + " visible", meshes);
                    var renderer = obj.GetComponent<MeshRenderer>();
                    var filter = obj.GetComponent<MeshFilter>();
                    Undo.RecordObjects(new Object[] { renderer, filter }, "Bind meadow density tile");
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    filter.sharedMesh = visible;
                    originalChunks.Add(new MeadowRouteExclusion.Chunk { source = source, filtered = visible, target = filter });
                }

            }
            finally
            {
                if (updateAssets)
                    AssetDatabase.StopAssetEditing();
            }
            if (AssetDatabase.LoadMainAssetAtPath(MeshPath))
                AssetDatabase.SaveAssetIfDirty(AssetDatabase.GUIDFromAssetPath(MeshPath));

            foreach (var child in root.transform.Cast<Transform>().Where(child => !activeTiles.Contains(child)).ToArray())
                Undo.DestroyObjectImmediate(child.gameObject);
            Undo.RecordObject(site.Layer, "Register meadow density tiles");
            site.Layer.Configure(site.Route, originalChunks.ToArray());
            EditorSceneManager.MarkSceneDirty(site.Scene);
            if (!EditorSceneManager.SaveScene(site.Scene))
                throw new IOException("Could not save the conveyor scene.");
            Debug.Log($"Conveyor grass: baked {bakedTufts} visible F6 tufts ({bakedTufts * 4} triangles) in {activeTiles.Count} tiles.");
        }

        private static IEnumerable<IGrouping<Vector2Int, (Vector3 root, float density)>> SelectTufts(Site site, Texture2D map)
        {
            var random = new System.Random(Seed);
            var candidates = new List<(Vector3 root, float density, double priority)>();
            for (float x = MapBounds.xMin; x < MapBounds.xMax; x += CellSize)
            for (float z = MapBounds.yMin; z < MapBounds.yMax; z += CellSize)
            {
                float px = x + (.15f + .70f * (float)random.NextDouble()) * CellSize;
                float pz = z + (.15f + .70f * (float)random.NextDouble()) * CellSize;
                float density = map.GetPixelBilinear((px - MapBounds.xMin) / MapBounds.width,
                    (pz - MapBounds.yMin) / MapBounds.height).r;
                double roll = random.NextDouble();
                double priority = random.NextDouble();
                if (roll >= Mathf.Pow(density, 1.55f)) continue;
                if (!site.TryGround(new Vector2(px, pz), out var hit) || site.BlocksTileEdge(hit.point)) continue;
                candidates.Add((hit.point - Vector3.up * .017f, density, priority));
            }
            return candidates.OrderBy(candidate => candidate.priority).Take(MaxTufts)
                .Select(candidate => (candidate.root, candidate.density))
                .GroupBy(choice => new Vector2Int(Mathf.FloorToInt(choice.root.x / TileSize), Mathf.FloorToInt(choice.root.z / TileSize)))
                .OrderBy(tile => tile.Key.y).ThenBy(tile => tile.Key.x);
        }

        private static Mesh MakeCards(Transform parent, (Vector3 root, float density)[] tufts, Vector2Int tile)
        {
            var random = new System.Random(Seed + tile.x * 283 + tile.y * 1301);
            var mesh = MeadowCardPass.Cards(parent, tufts.Select(tuft => tuft.root).ToList(), random);
            var vertices = mesh.vertices;
            var wind = mesh.uv;
            var colors = mesh.colors32;
            for (int tuft = 0; tuft < tufts.Length; tuft++)
            {
                float density = tufts[tuft].density;
                // The existing meadow shader reserves vertex alpha below .5 for F6 tufts.
                byte paint = (byte)random.Next(45, 124);
                for (int point = 0; point < 8; point++)
                {
                    int index = tuft * 8 + point;
                    float height = wind[index].y;
                    float taller = height * .93f + density * .13f;
                    if (point % 4 >= 2)
                        vertices[index] += parent.InverseTransformVector(Vector3.up * (taller - height));
                    wind[index].y = taller;
                    colors[index].a = paint;
                }
            }
            mesh.vertices = vertices;
            mesh.uv = wind;
            mesh.colors32 = colors;
            mesh.RecalculateBounds();
            var bounds = mesh.bounds;
            bounds.Expand(.6f);
            mesh.bounds = bounds;
            return mesh;
        }

        private static Mesh SaveMesh(Mesh mesh, string name, Dictionary<string, Mesh> existing)
        {
            mesh.name = name;
            if (existing.TryGetValue(name, out var target))
            {
                EditorUtility.CopySerialized(mesh, target);
                EditorUtility.SetDirty(target);
                Object.DestroyImmediate(mesh);
                mesh = target;
            }
            else if (AssetDatabase.LoadMainAssetAtPath(MeshPath))
                AssetDatabase.AddObjectToAsset(mesh, MeshPath);
            else
                AssetDatabase.CreateAsset(mesh, MeshPath);
            return mesh;
        }

        private static float[] GetDistanceFromPath(Site site)
        {
            var distances = new float[Width * Height];
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                Vector2 world = PixelToWorld(x, y);
                distances[y * Width + x] = MeadowRouteExclusionBuilder.Covered(site.Route, new Vector3(world.x, 0, world.y))
                    ? 0 : float.PositiveInfinity;
            }
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                Relax(x, y, 1);
            for (int y = Height - 1; y >= 0; y--)
            for (int x = Width - 1; x >= 0; x--)
                Relax(x, y, -1);
            return distances;

            void Relax(int x, int y, int step)
            {
                int index = y * Width + x;
                float Lower(int sx, int sy, float cost) => sx >= 0 && sx < Width && sy >= 0 && sy < Height
                    ? distances[sy * Width + sx] + cost : float.PositiveInfinity;
                distances[index] = Mathf.Min(distances[index], Lower(x - step, y, 1));
                distances[index] = Mathf.Min(distances[index], Lower(x, y - step, 1));
                distances[index] = Mathf.Min(distances[index], Lower(x - step, y - step, 1.414214f));
                distances[index] = Mathf.Min(distances[index], Lower(x + step, y - step, 1.414214f));
            }
        }

        private static Vector2 PixelToWorld(int x, int y) =>
            new(MapBounds.xMin + (x + .5f) * MapBounds.width / Width, MapBounds.yMin + (y + .5f) * MapBounds.height / Height);

        private static float Smooth(float minimum, float maximum, float value) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(minimum, maximum, value));

        private sealed class Site
        {
            public readonly Scene Scene = SceneManager.GetActiveScene();
            public readonly MeadowRouteExclusion Layer;
            public GroundPathMask Route => Layer.Ground;
            private readonly MeshCollider ground;
            private readonly Bounds[] hardSurfaces;
            private readonly Bounds[] water;
            private readonly RaycastHit[] overhead = new RaycastHit[24];

            public Site()
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || Scene.path != ScenePath || Scene.isDirty)
                    throw new InvalidOperationException("Open the saved Frank’s Conveyor scene in Edit Mode.");
                Layer = Scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeadowRouteExclusion>()).Single();
                ground = Route.GetComponent<MeshCollider>();
                if (!ground || !Route.Mask || !Route.Mask.isReadable)
                    throw new InvalidOperationException("The meadow needs the terrain collider and readable baked road mask.");

                var surfaces = Scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshRenderer>())
                    .Where(renderer => renderer.enabled).ToArray();
                hardSurfaces = surfaces.Where(renderer => IsHardSurface(renderer.name)).Select(renderer => renderer.bounds).ToArray();
                water = surfaces.Where(renderer => renderer.name.StartsWith("Open water", StringComparison.OrdinalIgnoreCase))
                    .Select(renderer => renderer.bounds).ToArray();
                Physics.SyncTransforms();
            }

            public bool TryGround(Vector2 world, out RaycastHit hit)
            {
                var bounds = ground.bounds;
                var origin = new Vector3(world.x, bounds.max.y + 1, world.y);
                return ground.Raycast(new Ray(origin, Vector3.down), out hit, bounds.size.y + 2) &&
                    hit.normal.y >= .73f && hit.point.y > -10 && hit.triangleIndex < ground.sharedMesh.GetIndexCount(0) / 3;
            }

            public bool IsOccupied(Vector3 p)
            {
                foreach (var surface in hardSurfaces)
                    if (ContainsXZ(surface, p, .05f) && p.y >= surface.min.y - 2.5f && p.y <= surface.max.y + .30f)
                        return true;
                foreach (var surface in water)
                    if (ContainsXZ(surface, p, 0) && p.y <= surface.max.y + .035f)
                        return true;
                int count = Physics.RaycastNonAlloc(p + Vector3.up * 8f, Vector3.down, overhead,
                    7.93f, ~0, QueryTriggerInteraction.Ignore);
                for (int index = 0; index < count; index++)
                    if (overhead[index].collider != ground)
                        return true;
                return false;
            }

            public bool BlocksTileEdge(Vector3 p) =>
                MeadowRouteExclusionBuilder.Covered(Route, p) || IsOccupied(p);

            private static bool ContainsXZ(Bounds bounds, Vector3 p, float pad) =>
                p.x >= bounds.min.x - pad && p.x <= bounds.max.x + pad &&
                p.z >= bounds.min.z - pad && p.z <= bounds.max.z + pad;

            private static bool IsHardSurface(string name) =>
                name.Contains("floor", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("foundation", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("paving", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("paved base", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Stone threshold", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Reused garden bed", StringComparison.OrdinalIgnoreCase);
        }
    }
}
