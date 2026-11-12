using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class NightMeshyImportPass
    {
        private const string Source = "Assets/Game/Art/NightMeshy";
        private const string Generated = Source + "/Generated";
        private const string Report = "output/night-meshy/import-report.txt";
        private static readonly (string name, int groups)[] Kits =
        {
            ("Tree", 1), ("HouseProps", 4), ("Porch", 1), ("ConveyorKit", 3), ("Animals", 3)
        };

        [MenuItem("Dark Fantasy/Franks Conveyor/Import Night Meshy prefabs")]
        public static void ImportAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Use stable Edit Mode for model import.");
            if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder(Source, "Generated");
            var report = new StringBuilder("Night Meshy native prefab import; no scene placement\n");
            int written = 0;
            try
            {
                foreach (var kit in Kits)
                {
                    string folder = Source + "/" + kit.name;
                    string path = folder + "/" + kit.name + ".fbx";
                    if (!File.Exists(path)) { report.AppendLine(kit.name + ": source not present"); continue; }
                    try { written += ImportKit(kit.name, kit.groups, folder, path, report); }
                    catch (Exception error) { report.AppendLine(kit.name + ": FAILED: " + error); Debug.LogException(error); }
                }
                AssetDatabase.SaveAssets();
            }
            finally
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Report));
                File.WriteAllText(Report, report.ToString());
                Debug.Log($"[DarkFantasy] Night Meshy: {written} prefabs written. See {Report}.");
            }
        }

        private static int ImportKit(string name, int expected, string folder, string path, StringBuilder report)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (!importer) { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport); importer = AssetImporter.GetAtPath(path) as ModelImporter; }
            if (!importer) throw new InvalidOperationException("ModelImporter missing for " + path);
            if (!importer.isReadable || importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.isReadable = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }
            var texture = LoadAtlas(folder + "/" + name + "_base_color.png");
            bool tree = name == "Tree";
            if (!tree && !texture) throw new InvalidOperationException("Base-color atlas missing.");
            string output = Generated + "/" + name;
            if (!AssetDatabase.IsValidFolder(output)) AssetDatabase.CreateFolder(Generated, name);
            var material = SaveMaterial(output, tree ? "Bark" : name + "_Atlas", texture, tree, tree ? new Color32(72, 51, 41, 255) : Color.white);
            var crown = tree ? SaveMaterial(output, "Crown", null, true, new Color32(69, 77, 54, 255)) : null;
            var data = ReadMesh(AssetDatabase.LoadAssetAtPath<GameObject>(path), report);
            var islands = BuildIslands(data);
            var all = GetBounds(data.vertices, data.indices);
            report.AppendLine($"{name}: source center={all.center:F3}, size={all.size:F3}, triangles={data.indices.Count / 3}, islands={islands.Count}, atlas={texture?.width}x{texture?.height}");
            if (tree)
            {
                var bark = islands.Where(island => island.bounds.min.y < all.min.y + all.size.y * .08f).SelectMany(island => island.indices).ToList();
                var leaves = islands.Where(island => island.bounds.min.y >= all.min.y + all.size.y * .08f).SelectMany(island => island.indices).ToList();
                if (bark.Count == 0 || leaves.Count == 0) throw new InvalidOperationException("Cannot separate grounded trunk from crown.");
                WritePrefab(output, name, data, new[] { bark, leaves }, new[] { material, crown }, true, report);
                report.AppendLine($"  bark triangles={bark.Count / 3}; crown triangles={leaves.Count / 3}");
                return 1;
            }

            WritePrefab(output, name + "_Full", data, new[] { data.indices }, new[] { material }, false, report);
            if (expected == 1) return 1;
            var groups = Cluster(islands, expected);
            if (groups.Count != expected) report.AppendLine($"  NOTE: requested {expected} objects; found {groups.Count} spatially separable groups. Tiny islands merged into nearest parent. Do not assume missing items were separable.");
            for (int i = 0; i < groups.Count; i++)
            {
                var part = groups[i].SelectMany(island => island.indices).ToList();
                WritePrefab(output, $"{name}_Part{i + 1:00}", data, new[] { part }, new[] { material }, false, report);
            }
            foreach (var entry in islands.Select((island, i) => (island, i)).OrderByDescending(x => x.island.indices.Count).Take(24))
                report.AppendLine($"  island {entry.i:000}: center={entry.island.bounds.center:F3} size={entry.island.bounds.size:F3} tris={entry.island.indices.Count / 3}");
            return 1 + groups.Count;
        }

        private static Texture2D LoadAtlas(string path)
        {
            if (!File.Exists(path)) return null;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport); importer = AssetImporter.GetAtPath(path) as TextureImporter; }
            if (!importer) throw new InvalidOperationException("TextureImporter missing for " + path);
            if (importer.maxTextureSize != 512 || importer.filterMode != FilterMode.Point || !importer.sRGBTexture ||
                importer.textureCompression != TextureImporterCompression.Uncompressed || !importer.mipmapEnabled)
            {
                importer.maxTextureSize = 512;
                importer.filterMode = FilterMode.Point;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material SaveMaterial(string folder, string name, Texture texture, bool wind, Color color)
        {
            var shader = Shader.Find(wind ? "DarkFantasy/Vegetation Wind Lit" : "Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("Required matte shader missing.");
            string path = folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(shader) { name = name }; AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Metallic", 0);
            material.SetFloat("_Smoothness", .06f);
            material.SetFloat("_SpecularHighlights", 0);
            material.SetFloat("_EnvironmentReflections", 0);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(material);
            return material;
        }

        private sealed class MeshData
        {
            internal readonly List<Vector3> vertices = new List<Vector3>();
            internal readonly List<Vector3> normals = new List<Vector3>();
            internal readonly List<Vector2> uv = new List<Vector2>();
            internal readonly List<int> indices = new List<int>();
            internal bool validNormals = true;
        }

        private static MeshData ReadMesh(GameObject model, StringBuilder report)
        {
            if (!model) throw new InvalidOperationException("Imported model missing.");
            var data = new MeshData();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                var matrix = filter.transform.localToWorldMatrix;
                var normals = mesh.normals;
                var vertices = mesh.vertices;
                var uv = mesh.uv;
                int offset = data.vertices.Count;
                bool validNormals = normals.Length == vertices.Length;
                data.validNormals &= validNormals;
                var normalMatrix = matrix.inverse.transpose;
                for (int i = 0; i < vertices.Length; i++)
                {
                    data.vertices.Add(matrix.MultiplyPoint3x4(vertices[i]));
                    data.normals.Add(validNormals ? normalMatrix.MultiplyVector(normals[i]).normalized : Vector3.zero);
                    data.uv.Add(i < uv.Length ? uv[i] : Vector2.zero);
                }
                int countBefore = data.indices.Count;
                bool mirrored = matrix.determinant < 0;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
                    var indices = mesh.GetTriangles(sub);
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        data.indices.Add(indices[i] + offset);
                        data.indices.Add(indices[i + (mirrored ? 2 : 1)] + offset);
                        data.indices.Add(indices[i + (mirrored ? 1 : 2)] + offset);
                    }
                }
                report.AppendLine($"  mesh {filter.name}: size={GetBounds(data.vertices, data.indices.Skip(countBefore)):F3}; tris={(data.indices.Count - countBefore) / 3}");
            }
            if (data.indices.Count == 0) throw new InvalidOperationException("No triangular meshes.");
            return data;
        }

        private sealed class Island
        {
            internal readonly List<int> indices = new List<int>();
            internal Bounds bounds;
        }

        private static List<Island> BuildIslands(MeshData data)
        {
            var union = new Union(data.vertices.Count);
            var bounds = GetBounds(data.vertices, data.indices);
            float step = Mathf.Max(bounds.size.magnitude * .000001f, .0000001f);
            var seen = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < data.vertices.Count; i++)
            {
                var key = Vector3Int.RoundToInt((data.vertices[i] - bounds.min) / step);
                if (seen.TryGetValue(key, out int previous)) union.Join(previous, i);
                else seen.Add(key, i);
            }
            for (int i = 0; i < data.indices.Count; i += 3)
            {
                union.Join(data.indices[i], data.indices[i + 1]);
                union.Join(data.indices[i], data.indices[i + 2]);
            }
            var byRoot = new Dictionary<int, Island>();
            foreach (int index in data.indices)
            {
                int root = union.Find(index);
                if (!byRoot.TryGetValue(root, out var island)) byRoot.Add(root, island = new Island());
                island.indices.Add(index);
            }
            foreach (var island in byRoot.Values) island.bounds = GetBounds(data.vertices, island.indices);
            return byRoot.Values.ToList();
        }

        private static List<List<Island>> Cluster(List<Island> islands, int expected)
        {
            if (islands.Count <= expected) return islands.Select(x => new List<Island> { x }).ToList();
            var union = new Union(islands.Count);
            var edges = new List<(int a, int b, float gap)>();
            for (int i = 0; i < islands.Count; i++)
                for (int j = 0; j < i; j++)
                    edges.Add((i, j, Gap(islands[i].bounds, islands[j].bounds)));
            edges.Sort((a, b) => a.gap != b.gap ? a.gap.CompareTo(b.gap) : a.a != b.a ? a.a.CompareTo(b.a) : a.b.CompareTo(b.b));
            int count = islands.Count;
            foreach (var edge in edges)
            {
                if (union.Join(edge.a, edge.b)) count--;
                if (count == expected) break;
            }
            var groups = islands.Select((island, index) => (island, index))
                .GroupBy(entry => union.Find(entry.index)).Select(group => group.Select(entry => entry.island).ToList()).ToList();
            int tiny = Mathf.Max(12, Mathf.RoundToInt(islands.Sum(x => x.indices.Count) * .025f));
            foreach (var group in groups.Where(g => g.Sum(x => x.indices.Count) < tiny).ToArray())
            {
                if (groups.Count == 1 || !groups.Remove(group)) continue;
                groups.OrderBy(other => group.Min(a => other.Min(b => Gap(a.bounds, b.bounds)))).First().AddRange(group);
            }
            return groups.OrderBy(g => GroupCenter(g).x).ThenByDescending(g => GroupCenter(g).y).ThenBy(g => GroupCenter(g).z).ToList();
        }

        private static Vector3 GroupCenter(List<Island> group)
        {
            var bounds = group[0].bounds;
            foreach (var island in group) bounds.Encapsulate(island.bounds);
            return bounds.center;
        }

        private static float Gap(Bounds a, Bounds b)
        {
            var delta = a.center - b.center;
            var span = a.extents + b.extents;
            return new Vector3(Mathf.Max(0, Mathf.Abs(delta.x) - span.x),
                Mathf.Max(0, Mathf.Abs(delta.y) - span.y), Mathf.Max(0, Mathf.Abs(delta.z) - span.z)).sqrMagnitude;
        }

        private static Bounds GetBounds(List<Vector3> vertices, IEnumerable<int> indices)
        {
            using var iterator = indices.GetEnumerator();
            if (!iterator.MoveNext()) return default;
            var bounds = new Bounds(vertices[iterator.Current], Vector3.zero);
            while (iterator.MoveNext()) bounds.Encapsulate(vertices[iterator.Current]);
            return bounds;
        }

        private static void WritePrefab(string folder, string name, MeshData data, List<int>[] slots, Material[] materials, bool wind, StringBuilder report)
        {
            var sourceBounds = GetBounds(data.vertices, slots.SelectMany(slot => slot));
            var pivot = new Vector3(sourceBounds.center.x, sourceBounds.min.y, sourceBounds.center.z);
            var map = new Dictionary<int, int>();
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>[slots.Length];
            for (int s = 0; s < slots.Length; s++)
            {
                triangles[s] = new List<int>(slots[s].Count);
                foreach (int old in slots[s])
                {
                    if (!map.TryGetValue(old, out int index))
                    {
                        map.Add(old, index = vertices.Count);
                        vertices.Add(data.vertices[old] - pivot);
                        normals.Add(data.normals[old]);
                        uv.Add(data.uv[old]);
                    }
                    triangles[s].Add(index);
                }
            }
            string path = folder + "/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh) { mesh = new Mesh { name = name }; AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear();
            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            if (data.validNormals) mesh.SetNormals(normals);
            mesh.subMeshCount = slots.Length;
            for (int s = 0; s < slots.Length; s++) mesh.SetTriangles(triangles[s], s);
            if (!data.validNormals) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var root = new GameObject(name);
            try
            {
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = root.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                if (wind) root.AddComponent<VegetationWind>().Configure(new Renderer[] { renderer }, mesh.bounds, mesh.bounds.size.y * .025f, mesh.bounds.size.y * .003f);
                string prefab = folder + "/" + name + ".prefab";
                if (!PrefabUtility.SaveAsPrefabAsset(root, prefab)) throw new InvalidOperationException("Unable to save " + prefab);
                report.AppendLine($"  {prefab}: source pivot={pivot:F3}, center={sourceBounds.center:F3}, local bounds min={mesh.bounds.min:F3} max={mesh.bounds.max:F3}, size={mesh.bounds.size:F3}, tris={slots.Sum(slot => slot.Count) / 3}");
            }
            finally { Object.DestroyImmediate(root); }
        }

        private sealed class Union
        {
            private readonly int[] parent;
            internal Union(int count) { parent = Enumerable.Range(0, count).ToArray(); }
            internal int Find(int index)
            {
                while (parent[index] != index) { parent[index] = parent[parent[index]]; index = parent[index]; }
                return index;
            }
            internal bool Join(int a, int b)
            {
                a = Find(a); b = Find(b);
                if (a == b) return false;
                parent[Mathf.Max(a, b)] = Mathf.Min(a, b);
                return true;
            }
        }
    }
}
