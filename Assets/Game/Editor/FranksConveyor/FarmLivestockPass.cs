using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Imports a separated two-animal atlas and places farm animals in existing pens.</summary>
    public static class FarmLivestockPass
    {
        private const string Source = "Assets/Game/Art/FarmLivestock";
        private const string Generated = Source + "/Generated";
        private const string Output = "output/farm-livestock";
        private const string PlacementName = "Farm livestock | static pig and hen review";

        [MenuItem("Dark Fantasy/Franks Conveyor/Import Farm Livestock")]
        public static void Import()
        {
            RequireEditMode();
            const string fbx = Source + "/FarmLivestock.fbx";
            const string png = Source + "/albedo.png";
            if (!File.Exists(fbx) || !File.Exists(png)) throw new IOException("FarmLivestock.fbx and albedo.png are required.");
            var model = AssetImporter.GetAtPath(fbx) as ModelImporter;
            var texture = AssetImporter.GetAtPath(png) as TextureImporter;
            if (!model || !texture) throw new InvalidOperationException("Let Unity import the source files before generating prefabs.");
            if (!model.isReadable || model.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                model.isReadable = true;
                model.materialImportMode = ModelImporterMaterialImportMode.None;
                model.SaveAndReimport();
            }
            if (texture.maxTextureSize != 512 || texture.filterMode != FilterMode.Point ||
                texture.textureCompression != TextureImporterCompression.Uncompressed || !texture.sRGBTexture)
            {
                texture.maxTextureSize = 512;
                texture.filterMode = FilterMode.Point;
                texture.textureCompression = TextureImporterCompression.Uncompressed;
                texture.sRGBTexture = true;
                texture.SaveAndReimport();
            }

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
            if (!asset || !atlas) throw new InvalidOperationException("Imported model or texture missing.");
            var source = Combine(asset);
            try
            {
                var vertices = source.vertices;
                var uv = source.uv;
                if (uv.Length != vertices.Length) throw new InvalidOperationException("The generated model has no complete UV atlas.");
                var all = source.GetTriangles(0);
                var islands = FindIslands(vertices, all, source.bounds);
                var split = Split(islands, source.bounds);
                if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder(Source, "Generated");
                var material = MaterialFor(atlas);
                var report = new List<string>
                {
                    "Normal farm animals, static visual review. Identify the numeric parts visually before placement.",
                    $"Source {source.bounds.size:F3}, triangles={all.Length / 3}, islands={islands.Count}, atlas={atlas.width}x{atlas.height}",
                    $"Split axis={(split.axis == 0 ? "X" : "Z")} gap={split.gap:F4}"
                };
                for (int i = 0; i < 2; i++)
                {
                    var group = i == 0 ? split.first : split.second;
                    WritePart(i + 1, source, group.SelectMany(item => item.indices).ToArray(), material, report);
                }
                AssetDatabase.SaveAssets();
                WriteReport("import.txt", report);
                Debug.Log("[DarkFantasy] Imported two livestock prefabs; confirm which part is pig before applying scene placement.");
            }
            finally { Object.DestroyImmediate(source); }
        }

        public static void PlacePigHen(int pigPart, int henPart)
        {
            RequireEditMode();
            if (pigPart < 1 || pigPart > 2 || henPart < 1 || henPart > 2 || pigPart == henPart)
                throw new ArgumentException("Identify each species visually: use one of parts 1 and 2 for each.");
            var scene = SceneManager.GetActiveScene();
            if (scene.name != "FranksConveyor" || scene.isDirty || string.IsNullOrEmpty(scene.path))
                throw new InvalidOperationException("Save the active FranksConveyor scene first.");
            var farm = scene.GetRootGameObjects().Single(root => root.name == "04 | Spacious surface farm");
            if (farm.transform.Find(PlacementName))
            {
                Debug.Log("[DarkFantasy] Farm livestock already placed; existing instance edits were preserved.");
                return;
            }
            var terrain = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshCollider>(true))
                .Single(collider => collider.name == "Relief | Continuous authoritative terrain");
            Physics.SyncTransforms();
            var sidePairs = farm.GetComponentsInChildren<Collider>()
                .Where(collider => collider.name == "Pen side")
                .GroupBy(collider => Mathf.RoundToInt(collider.bounds.center.z))
                .Where(group => group.Count() == 2).OrderBy(group => group.Key).ToArray();
            if (sidePairs.Length < 2) throw new InvalidOperationException("Two intact surface animal pens were not found.");
            var pig = Prefab(pigPart);
            var hen = Prefab(henPart);
            Directory.CreateDirectory(Output);
            File.Copy(scene.path, Output + "/before-placement-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".unity");

            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Place normal livestock in existing pens");
            var report = new List<string> { $"Livestock: pig part={pigPart}, hen part={henPart}. Sheep and pen geometry unchanged." };
            try
            {
                var container = new GameObject(PlacementName);
                Undo.RegisterCreatedObjectUndo(container, "Create livestock review group");
                container.transform.SetParent(farm.transform, false);
                Place(container.transform, pig, terrain, PenPosition(sidePairs[0], -3.2f, -1.6f), "Pig 1", 1.15f, -35, report);
                Place(container.transform, pig, terrain, PenPosition(sidePairs[0], -3.7f, 2.4f), "Pig 2", 1.01f, 160, report);
                Place(container.transform, hen, terrain, PenPosition(sidePairs[1], -2.5f, -2.2f), "Hen 1", .39f, 20, report);
                Place(container.transform, hen, terrain, PenPosition(sidePairs[1], -3.4f, -.25f), "Hen 2", .35f, -98, report);
                Place(container.transform, hen, terrain, PenPosition(sidePairs[1], -2.2f, 2.25f), "Hen 3", .37f, 145, report);
                if (pig.GetComponent<FarmPig>()) FarmPigSetup.ConfigurePen(scene);
                if (hen.GetComponent<FarmHen>()) FarmHenSetup.ConfigureYardRoutes(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Unable to save livestock placement.");
                Undo.CollapseUndoOperations(undo);
                WriteReport("placement.txt", report);
                Debug.Log("[DarkFantasy] Placed two pigs and three hens in existing pens.");
            }
            catch { Undo.RevertAllDownToGroup(undo); throw; }
        }

        private static void RequireEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Use stable Edit Mode.");
        }

        private static Mesh Combine(GameObject asset)
        {
            var inputs = new List<CombineInstance>();
            foreach (var filter in asset.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                for (int slot = 0; slot < mesh.subMeshCount; slot++)
                {
                    if (mesh.GetTopology(slot) != MeshTopology.Triangles) continue;
                    inputs.Add(new CombineInstance { mesh = mesh, subMeshIndex = slot, transform = filter.transform.localToWorldMatrix });
                }
            }
            if (inputs.Count == 0) throw new InvalidOperationException("No triangular mesh in the model.");
            var source = new Mesh { indexFormat = IndexFormat.UInt32 };
            source.CombineMeshes(inputs.ToArray(), true, true);
            return source;
        }

        private sealed class Island
        {
            internal readonly List<int> indices = new List<int>();
            internal Bounds bounds;
        }

        private static List<Island> FindIslands(Vector3[] vertices, int[] triangles, Bounds bounds)
        {
            int[] parents = Enumerable.Range(0, vertices.Length).ToArray();
            int Find(int x) { while (parents[x] != x) { parents[x] = parents[parents[x]]; x = parents[x]; } return x; }
            void Join(int a, int b) { a = Find(a); b = Find(b); if (a != b) parents[Mathf.Max(a, b)] = Mathf.Min(a, b); }
            var seen = new Dictionary<Vector3Int, int>();
            float step = Mathf.Max(.0000001f, bounds.size.magnitude * .000001f);
            for (int i = 0; i < vertices.Length; i++)
            {
                var key = Vector3Int.RoundToInt((vertices[i] - bounds.min) / step);
                if (seen.TryGetValue(key, out int prior)) Join(prior, i);
                else seen.Add(key, i);
            }
            for (int i = 0; i < triangles.Length; i += 3) { Join(triangles[i], triangles[i + 1]); Join(triangles[i], triangles[i + 2]); }
            var parts = new Dictionary<int, Island>();
            foreach (int index in triangles)
            {
                int root = Find(index);
                if (!parts.TryGetValue(root, out var island))
                {
                    island = new Island { bounds = new Bounds(vertices[index], Vector3.zero) };
                    parts.Add(root, island);
                }
                island.bounds.Encapsulate(vertices[index]);
                island.indices.Add(index);
            }
            return parts.Values.ToList();
        }

        private static (Island[] first, Island[] second, int axis, float gap) Split(List<Island> islands, Bounds source)
        {
            int total = islands.Sum(island => island.indices.Count);
            var best = (first: (Island[])null, second: (Island[])null, axis: 0, gap: 0f);
            float bestScore = 0;
            foreach (int axis in new[] { 0, 2 })
            {
                var sorted = islands.OrderBy(island => island.bounds.min[axis]).ToArray();
                float max = float.NegativeInfinity;
                int firstCount = 0;
                for (int i = 1; i < sorted.Length; i++)
                {
                    var before = sorted[i - 1];
                    firstCount += before.indices.Count;
                    max = Mathf.Max(max, before.bounds.max[axis]);
                    int minority = Mathf.Min(firstCount, total - firstCount);
                    if (minority < total * .08f) continue;
                    float gap = sorted[i].bounds.min[axis] - max;
                    float score = gap / Mathf.Max(.0001f, source.size[axis]);
                    if (score <= bestScore || score < .015f) continue;
                    bestScore = score;
                    best = (sorted.Take(i).ToArray(), sorted.Skip(i).ToArray(), axis, gap);
                }
            }
            if (best.first == null)
                throw new InvalidOperationException($"Could not find a clean horizontal gap between two substantial animal groups ({islands.Count} islands). No model was arbitrarily cut.");
            return best;
        }

        private static Material MaterialFor(Texture2D atlas)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("URP Lit shader not available.");
            string path = Generated + "/LivestockAtlas.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            material.SetTexture("_BaseMap", atlas);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", 0);
            material.SetFloat("_Smoothness", .08f);
            material.SetFloat("_SpecularHighlights", 0);
            material.SetFloat("_EnvironmentReflections", 0);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void WritePart(int index, Mesh source, int[] indices, Material atlas, List<string> report)
        {
            var sourceVertices = source.vertices;
            var sourceNormals = source.normals;
            var sourceUv = source.uv;
            var bounds = new Bounds(sourceVertices[indices[0]], Vector3.zero);
            foreach (int original in indices) bounds.Encapsulate(sourceVertices[original]);
            var pivot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var remap = new Dictionary<int, int>();
            for (int i = 0; i < indices.Length; i++)
            {
                int original = indices[i];
                if (!remap.TryGetValue(original, out int next))
                {
                    remap.Add(original, next = vertices.Count);
                    vertices.Add(sourceVertices[original] - pivot);
                    if (sourceNormals.Length == sourceVertices.Length) normals.Add(sourceNormals[original]);
                    uv.Add(sourceUv[original]);
                }
                indices[i] = next;
            }
            string name = "LivestockPart0" + index;
            string path = Generated + "/" + name;
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path + ".asset");
            if (!mesh) { mesh = new Mesh { name = name }; AssetDatabase.CreateAsset(mesh, path + ".asset"); }
            mesh.Clear();
            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            if (normals.Count == vertices.Count) mesh.SetNormals(normals);
            else mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab");
            if (index == 1 && existing && existing.GetComponent<FarmHen>())
            {
                FarmHenSetup.RigPrefab();
                return;
            }
            if (index == 2 && existing && existing.GetComponent<FarmPig>())
            {
                FarmPigSetup.RigPrefab();
                return;
            }
            var root = new GameObject(name);
            try
            {
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                root.AddComponent<MeshRenderer>().sharedMaterial = atlas;
                if (!PrefabUtility.SaveAsPrefabAsset(root, path + ".prefab")) throw new IOException("Unable to save " + name);
            }
            finally { Object.DestroyImmediate(root); }
            report.Add($"{name}: source center={bounds.center:F3}, size={bounds.size:F3}, triangles={indices.Length / 3}");
        }

        private static GameObject Prefab(int part)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Generated + $"/LivestockPart0{part}.prefab");
            if (!prefab || !VisibleMesh(prefab))
                throw new InvalidOperationException("Import the livestock prefabs before placing them.");
            return prefab;
        }

        private static Mesh VisibleMesh(GameObject prefab) => prefab.TryGetComponent<SkinnedMeshRenderer>(out var skin)
            ? skin.sharedMesh : prefab.GetComponent<MeshFilter>()?.sharedMesh;

        private static Vector3 PenPosition(IEnumerable<Collider> sides, float inset, float z)
        {
            var right = sides.OrderByDescending(collider => collider.bounds.center.x).First().bounds;
            return new Vector3(right.min.x + inset, 0, right.center.z + z);
        }

        private static void Place(Transform parent, GameObject prefab, Collider ground, Vector3 point, string name, float length, float yaw, List<string> report)
        {
            var mesh = VisibleMesh(prefab);
            var size = mesh.bounds.size;
            float scale = length / Mathf.Max(size.x, size.z);
            if (scale <= 0 || float.IsInfinity(scale)) throw new InvalidOperationException("Invalid livestock dimensions: " + name);
            var rotation = Quaternion.Euler(0, yaw, 0);
            var samples = new List<float>();
            foreach (float x in new[] { -.34f, .34f })
            foreach (float z in new[] { -.34f, .34f })
            {
                Vector3 foot = point + rotation * new Vector3(size.x * x * scale, 0, size.z * z * scale);
                if (!ground.Raycast(new Ray(foot + Vector3.up * 8, Vector3.down), out var hit, 20))
                    throw new InvalidOperationException("No authoritative ground beneath " + name);
                samples.Add(hit.point.y);
            }
            if (samples.Max() - samples.Min() > .18f) throw new InvalidOperationException("Pen terrain is too uneven at " + name);
            point.y = samples.Max() + .01f;
            var animal = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            Undo.RegisterCreatedObjectUndo(animal, "Place " + name);
            animal.name = name + " | static candidate";
            animal.transform.SetPositionAndRotation(point, rotation);
            animal.transform.localScale = Vector3.one * scale;
            report.Add($"{name}: {point:F2}, yaw={yaw}, size={size * scale:F2}, terrain variation={samples.Max() - samples.Min():F3}");
        }

        private static void WriteReport(string filename, IEnumerable<string> lines)
        {
            Directory.CreateDirectory(Output);
            File.WriteAllLines(Output + "/" + filename, lines);
        }
    }
}
