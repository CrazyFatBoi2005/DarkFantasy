using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class CoastalCliffFinishPass
    {
        public const string RootName = "Coastal cliff | broken headland finish";
        public const string Art = "Assets/Game/Art/CoastalCliffFinish";
        public const string ProfileAssetPath = Art + "/CoastFootProfile.asset";
        public const string ReportPath = "output/coastal-cliff-finish/report.txt";
        public const float WaterY = -29.70f;
        private static readonly float[] Depths = { 0, .045f, .14f, .28f, .32f, .50f, .56f, .79f, 1.07f };
        private static readonly float[] Offsets = { 0, .65f, 1.6f, 2.0f, 4.0f, 3.1f, 6.0f, 7.0f, 8.5f };
        private static readonly float[] MacroWeight = { 0, .35f, .6f, .75f, 1, .8f, 1.1f, 1.15f, 1.25f };
        private static readonly float[] Lobes = { -180, -157, -133, -107, -81, -54, -27, 3, 29, 53, 78, 101 };
        private static readonly float[] LobeWidths = { 9, 12, 8, 13, 10, 11, 12, 9, 10, 11, 9, 7 };
        private static readonly float[] LobeSizes = { 3.1f, 5.3f, 3.5f, 6.0f, 4.2f, 5.7f, 3.7f, 5.1f, 4.0f, 6.1f, 4.8f, 3.4f };

        public sealed class Result
        {
            public Mesh Terrain;
            public Mesh Talus;
            public Vector2[] FootSamples;
            public int RimVertices;
            public int Boulders;
            public int CoastalTriangles;
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Finish Coastal Cliff Geometry")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Saved, clean FranksConveyor in Edit mode is required.");
            if (scene.GetRootGameObjects().Any(o => o.name == RootName))
            { Debug.Log("[DarkFantasy] Coastal finish is already installed; no objects changed."); return; }
            var terrainRoot = scene.GetRootGameObjects().Single(o => o.name == TerrainRemodelPass.RootName && o.activeSelf);
            var filter = terrainRoot.transform.Find("Relief | Continuous authoritative terrain").GetComponent<MeshFilter>();
            var collider = filter.GetComponent<MeshCollider>(); var renderer = filter.GetComponent<MeshRenderer>();
            if (!filter.sharedMesh || !filter.sharedMesh.isReadable || !collider || collider.sharedMesh != filter.sharedMesh ||
                !filter.transform.localToWorldMatrix.Equals(Matrix4x4.identity) || !renderer || renderer.sharedMaterials.Length < 2)
                throw new InvalidOperationException("Expected the current identity-space authoritative terrain and its two material slots.");
            var source = filter.sharedMesh;
            // Every current transform, including the user's castle pose, is a protected input.
            var protectedTransforms = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Transform>(true))
                .ToDictionary(t => t, t => t.localToWorldMatrix);
            var result = Build(source);
            if (!PreservesTop(source, result.Terrain)) throw new InvalidOperationException("Coastal build altered protected terrain vertices/top indices.");
            Directory.CreateDirectory(Art); Directory.CreateDirectory(Path.GetDirectoryName(ReportPath)); AssetDatabase.Refresh();
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            File.Copy(scene.path, "output/coastal-cliff-finish/Before_" + stamp + ".unity", false);
            var createdAssets = new List<string>();
            var existingProfile = AssetDatabase.LoadAssetAtPath<CoastalCliffProfile>(ProfileAssetPath);
            if (File.Exists(ProfileAssetPath) && !existingProfile) throw new InvalidOperationException("Unexpected asset occupies coast profile path.");
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Finish coastal rock forms only");
            try
            {
                string terrainPath = AssetDatabase.GenerateUniqueAssetPath(Art + "/CurrentTerrainWithCoast.asset");
                string talusPath = AssetDatabase.GenerateUniqueAssetPath(Art + "/Talus.asset");
                AssetDatabase.CreateAsset(result.Terrain, terrainPath); createdAssets.Add(terrainPath);
                AssetDatabase.CreateAsset(result.Talus, talusPath); createdAssets.Add(talusPath);
                var profile = existingProfile ? existingProfile : ScriptableObject.CreateInstance<CoastalCliffProfile>();
                if (existingProfile) Undo.RecordObject(profile, "Rebake coast waterline profile");
                var serialized = new SerializedObject(profile);
                serialized.FindProperty("waterY").floatValue = WaterY;
                var samples = serialized.FindProperty("samples"); samples.arraySize = result.FootSamples.Length;
                for (int i = 0; i < samples.arraySize; i++) samples.GetArrayElementAtIndex(i).vector2Value = result.FootSamples[i];
                serialized.ApplyModifiedPropertiesWithoutUndo();
                if (!existingProfile) { AssetDatabase.CreateAsset(profile, ProfileAssetPath); createdAssets.Add(ProfileAssetPath); }
                EditorUtility.SetDirty(profile);
                Undo.RecordObjects(new Object[] { filter, collider }, "Replace only terrain coastal submesh");
                filter.sharedMesh = result.Terrain; collider.sharedMesh = null; collider.sharedMesh = result.Terrain;
                var root = new GameObject(RootName); SceneManager.MoveGameObjectToScene(root, scene);
                Undo.RegisterCreatedObjectUndo(root, "Create coastal talus group");
                var stones = new GameObject("Disconnected waterline talus", typeof(MeshFilter), typeof(MeshRenderer));
                Undo.RegisterCreatedObjectUndo(stones, "Create baked waterline rocks"); stones.transform.SetParent(root.transform, false);
                stones.GetComponent<MeshFilter>().sharedMesh = result.Talus;
                stones.GetComponent<MeshRenderer>().sharedMaterial = renderer.sharedMaterials[1];
                Physics.SyncTransforms();
                foreach (var pair in protectedTransforms)
                    if (!pair.Key || !pair.Key.localToWorldMatrix.Equals(pair.Value)) throw new InvalidOperationException("Protected scene transform changed: " + pair.Key);
                AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save coastal scene.");
                string report = DateTime.UtcNow.ToString("O") + "\nSource=" + AssetDatabase.GetAssetPath(source) +
                    "\nAll original vertices and top indices retained exactly; all preexisting transforms unchanged." +
                    "\nOuter rim=" + result.RimVertices + "; new coast triangles=" + result.CoastalTriangles +
                    "; talus boulders=" + result.Boulders + "; talus triangles=" + result.Talus.triangles.Length / 3 +
                    "\nProfile=" + ProfileAssetPath + "; samples=" + profile.SampleCount + "; z=" + profile.StartZ + ".." + profile.EndZ +
                    "; waterY=" + WaterY + "\n2 renderers total (existing terrain + one talus); no CPU frame update. Talus is non-walkable visual-only." +
                    "\nWater owner must rebake shore/spray/open-water start from this profile. Native visual/ray/route checks pending.";
                File.WriteAllText(ReportPath, report); Undo.CollapseUndoOperations(group); Debug.Log("[DarkFantasy] " + report);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                foreach (string path in createdAssets) AssetDatabase.DeleteAsset(path);
                AssetDatabase.SaveAssets();
                throw;
            }
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Rebake Coastal Forms Only")]
        public static void Rebake()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Saved clean FranksConveyor in Edit mode required.");
            var marker = scene.GetRootGameObjects().Single(o => o.name == RootName);
            var terrainRoot = scene.GetRootGameObjects().Single(o => o.name == TerrainRemodelPass.RootName && o.activeSelf);
            var filter = terrainRoot.transform.Find("Relief | Continuous authoritative terrain").GetComponent<MeshFilter>();
            string sourcePath = File.ReadLines(ReportPath).First(line => line.StartsWith("Source=")).Substring(7);
            var source = AssetDatabase.LoadAssetAtPath<Mesh>(sourcePath);
            if (!source || !PreservesTop(source, filter.sharedMesh)) throw new InvalidOperationException("Current protected top no longer matches recorded source; stop rather than restoring stale terrain.");
            var result = Build(source);
            var talus = marker.transform.Find("Disconnected waterline talus").GetComponent<MeshFilter>().sharedMesh;
            var profile = AssetDatabase.LoadAssetAtPath<CoastalCliffProfile>(ProfileAssetPath);
            if (!profile || !AssetDatabase.GetAssetPath(filter.sharedMesh).StartsWith(Art + "/") || !AssetDatabase.GetAssetPath(talus).StartsWith(Art + "/"))
                throw new InvalidOperationException("Expected only owned coast meshes/profile.");
            File.Copy(scene.path, "output/coastal-cliff-finish/BeforeCorrection_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + ".unity", false);
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Break continuous coastal ledges");
            var collider = filter.GetComponent<MeshCollider>();
            try
            {
                Undo.RegisterCompleteObjectUndo(new Object[] { filter.sharedMesh, talus, profile, collider }, "Rebake coastal forms only");
                EditorUtility.CopySerialized(result.Terrain, filter.sharedMesh); EditorUtility.CopySerialized(result.Talus, talus);
                var serialized = new SerializedObject(profile); var samples = serialized.FindProperty("samples"); samples.arraySize = result.FootSamples.Length;
                for (int i = 0; i < samples.arraySize; i++) samples.GetArrayElementAtIndex(i).vector2Value = result.FootSamples[i];
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(filter.sharedMesh); EditorUtility.SetDirty(talus); EditorUtility.SetDirty(profile);
                collider.sharedMesh = null; collider.sharedMesh = filter.sharedMesh; Physics.SyncTransforms();
                if (!PreservesTop(source, filter.sharedMesh)) throw new InvalidOperationException("Protected upper terrain changed.");
                AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Coast correction scene save failed.");
                File.AppendAllText(ReportPath, "\n" + DateTime.UtcNow.ToString("O") + " Correction2: native-ray localized tapered/sheared lower toes at z10..22 and23.5..30.5; prior irregular ledges retained. Protected top exact. Coast triangles=" + result.CoastalTriangles + "; talus=" + result.Talus.triangles.Length / 3 + ". Water rebake/captures pending.");
                Undo.CollapseUndoOperations(group);
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
            finally { Object.DestroyImmediate(result.Terrain); Object.DestroyImmediate(result.Talus); }
        }

        public static Result Build(Mesh source)
        {
            if (!source || source.subMeshCount != 2) throw new ArgumentException("Two-submesh current terrain is required.");
            var original = source.vertices; var top = source.GetTriangles(0); var rim = OuterRim(original, top);
            if (rim.Count < 4 || rim.Count > 2400) throw new InvalidOperationException("Unexpected outer rim size " + rim.Count);
            var vertices = new List<Vector3>(original); var normals = new List<Vector3>(source.normals);
            if (normals.Count != vertices.Count) normals = Enumerable.Repeat(Vector3.up, vertices.Count).ToList();
            var uv = new List<Vector2>(source.uv); var uv2 = new List<Vector2>(source.uv2);
            while (uv.Count < vertices.Count) uv.Add(Vector2.zero); while (uv2.Count < vertices.Count) uv2.Add(Vector2.zero);
            var coast = new List<int>(); var crossSections = new Vector3[rim.Count, Depths.Length]; var outward = new Vector3[rim.Count];
            for (int i = 0; i < rim.Count; i++)
            {
                var p = original[rim[i]];
                var tangent = original[rim[(i + 4) % rim.Count]] - original[rim[(i - 4 + rim.Count) % rim.Count]]; tangent.y = 0;
                if (tangent.sqrMagnitude < .0001f) tangent = original[rim[(i + 1) % rim.Count]] - p;
                outward[i] = Vector3.Cross(tangent.normalized, Vector3.up).normalized;
                float macro = MacroLobe(p.z, p.x);
                for (int layer = 0; layer < Depths.Length; layer++)
                {
                    if (layer == 0) { crossSections[i, layer] = p; continue; }
                    float fraction = SectionDepth(p.z, layer);
                    float stagger = layer == Depths.Length - 1 ? 0 : .018f * Mathf.Sin(p.z * .12f + layer * 1.7f) + .014f * Mathf.Sin(p.z * .045f + p.x * .08f);
                    // Recessed bands and tilted narrow joints form actual undercuts, not a noise-displaced plane.
                    float seam = JointRecess(p.z + fraction * 4.5f, p.x);
                    float ledge = SectionValue(p.z, new[] { .12f, .8f, .25f, 1f, .1f, .55f, .05f, .9f, .15f, .6f, .2f, .7f });
                    float baseOffset = Offsets[layer];
                    if (layer == 4) baseOffset = Mathf.Lerp(2.2f, 4f, ledge);
                    if (layer == 6) baseOffset = Mathf.Lerp(4.1f, 6f, 1 - ledge);
                    float wedge = Mathf.Max(0, 1 - Mathf.Abs(p.z - 29) / 8f) * (layer < 6 ? 3.4f : .6f);
                    float chippedToe = layer >= 7 ? -2.4f * Mathf.Max(0, 1 - Mathf.Abs(p.z - 53) / 4f) - 1.9f * Mathf.Max(0, 1 - Mathf.Abs(p.z + 27) / 3f) : 0;
                    float distance = Mathf.Max(.15f, baseOffset + macro * MacroWeight[layer] + wedge + chippedToe - seam * Mathf.Sin(Mathf.PI * Mathf.Min(1, fraction)));
                    // Correction 2 is bounded to the two cliff03 foreground toes located by native camera rays.
                    // Shared section positions keep the skin closed; neither upper ground nor distant silhouette moves.
                    float toeWindow = p.x > 20 ? Mathf.Max(Mathf.Max(0, 1 - Mathf.Abs(p.z - 16f) / 6f), Mathf.Max(0, 1 - Mathf.Abs(p.z - 27f) / 3.5f)) : 0;
                    float toeDepth = Mathf.InverseLerp(.42f, 1.07f, fraction);
                    float toeOut = toeWindow * (1.7f * toeDepth - 2.1f * Mathf.Sin(Mathf.PI * toeDepth));
                    float toeShear = toeWindow * 2.4f * toeDepth;
                    crossSections[i, layer] = p + outward[i] * (distance + toeOut) + Vector3.forward * toeShear + Vector3.down * ((p.y - WaterY) * (fraction + stagger));
                }
            }
            void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                int k = vertices.Count; var normal = Vector3.Cross(b - a, c - a).normalized;
                vertices.AddRange(new[] { a, b, c }); normals.AddRange(new[] { normal, normal, normal });
                foreach (var p in new[] { a, b, c }) { uv.Add(new Vector2(p.z * .25f, p.y * .25f)); uv2.Add(new Vector2(999, -1)); }
                coast.AddRange(new[] { k, k + 1, k + 2 });
            }
            for (int i = 0; i < rim.Count; i++)
            {
                int j = (i + 1) % rim.Count;
                for (int layer = 0; layer < Depths.Length - 1; layer++)
                {
                    var a = crossSections[i, layer]; var b = crossSections[j, layer]; var c = crossSections[i, layer + 1]; var d = crossSections[j, layer + 1];
                    Face(a, c, b); Face(b, c, d);
                }
            }
            var mesh = Object.Instantiate(source); mesh.name = "Current terrain | preserved upper ground, broken coast";
            mesh.indexFormat = IndexFormat.UInt32; mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.SetUVs(1, uv2);
            mesh.subMeshCount = 2; mesh.SetTriangles(top, 0); mesh.SetTriangles(coast, 1); mesh.RecalculateBounds();
            var rockVertices = new List<Vector3>(); var rockTriangles = new List<int>(); int boulders = 0; float run = 0;
            for (int i = 0; i < rim.Count; i++)
            {
                if (i > 0) run += Vector3.Distance(original[rim[i]], original[rim[i - 1]]);
                if (run < 11 + (boulders % 3) * 2) continue; run = 0;
                var p = crossSections[i, Depths.Length - 1];
                p += outward[i] * (boulders % 4 == 0 ? 3.2f : .7f);
                p.y = WaterY - 1.4f;
                AddBoulder(rockVertices, rockTriangles, p, 1.6f + (boulders * 7 % 9) * .21f, boulders);
                boulders++;
            }
            var talus = new Mesh { name = "Disconnected faceted waterline talus" };
            var flatRocks = rockTriangles.Select(i => rockVertices[i]).ToArray();
            talus.vertices = flatRocks; talus.triangles = Enumerable.Range(0, flatRocks.Length).ToArray();
            talus.uv = flatRocks.Select(p => new Vector2(p.z * .25f, p.y * .25f)).ToArray();
            talus.RecalculateNormals(); talus.RecalculateBounds();
            var footprint = WaterlineEnvelope(vertices, coast, rockVertices, rockTriangles, WaterY);
            return new Result { Terrain = mesh, Talus = talus, FootSamples = footprint, RimVertices = rim.Count, Boulders = boulders, CoastalTriangles = coast.Count / 3 };
        }

        public static bool PreservesTop(Mesh before, Mesh after)
        {
            var a = before.vertices; var b = after.vertices;
            return b.Length >= a.Length && a.Select((p, i) => p.Equals(b[i])).All(same => same) && before.GetTriangles(0).SequenceEqual(after.GetTriangles(0));
        }

        private readonly struct Edge : IEquatable<Edge>
        {
            public readonly int A, B;
            public Edge(int a, int b) { A = Mathf.Min(a, b); B = Mathf.Max(a, b); }
            public bool Equals(Edge other) => A == other.A && B == other.B;
            public override bool Equals(object obj) => obj is Edge edge && Equals(edge);
            public override int GetHashCode() => unchecked(A * 397 ^ B);
        }
        private static List<int> OuterRim(Vector3[] vertices, int[] triangles)
        {
            var counts = new Dictionary<Edge, int>();
            for (int i = 0; i < triangles.Length; i += 3)
                for (int e = 0; e < 3; e++) { var edge = new Edge(triangles[i + e], triangles[i + (e + 1) % 3]); counts.TryGetValue(edge, out int n); counts[edge] = n + 1; }
            var adjacency = new Dictionary<int, List<int>>();
            foreach (var pair in counts.Where(p => p.Value == 1))
            {
                foreach (var p in new[] { (pair.Key.A, pair.Key.B), (pair.Key.B, pair.Key.A) })
                { if (!adjacency.TryGetValue(p.Item1, out var neighbours)) adjacency[p.Item1] = neighbours = new List<int>(); neighbours.Add(p.Item2); }
            }
            if (adjacency.Any(p => p.Value.Count != 2)) throw new InvalidOperationException("Top boundary is not a collection of closed simple loops.");
            var unused = new HashSet<int>(adjacency.Keys); List<int> best = null; float bestArea = 0;
            while (unused.Count > 0)
            {
                int start = unused.Min(), prior = -1, current = start; var loop = new List<int>();
                do { loop.Add(current); unused.Remove(current); var next = adjacency[current].First(n => n != prior); prior = current; current = next; }
                while (current != start && loop.Count <= adjacency.Count);
                if (current != start) throw new InvalidOperationException("Unclosed terrain boundary.");
                float area = 0;
                for (int i = 0; i < loop.Count; i++) { var a = vertices[loop[i]]; var b = vertices[loop[(i + 1) % loop.Count]]; area += a.x * b.z - b.x * a.z; }
                if (Mathf.Abs(area) <= bestArea) continue;
                bestArea = Mathf.Abs(area); if (area > 0) loop.Reverse(); best = loop;
            }
            return best ?? throw new InvalidOperationException("No outer terrain boundary found.");
        }

        private static float SectionValue(float z, float[] values)
        {
            if (z <= Lobes[0]) return values[0];
            for (int i = 1; i < Lobes.Length; i++)
                if (z <= Lobes[i]) return Mathf.Lerp(values[i - 1], values[i], Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Lobes[i - 1], Lobes[i], z)));
            return values[values.Length - 1];
        }
        private static float SectionDepth(float z, int layer)
        {
            float shift = SectionValue(z, new[] { -.07f, .09f, -.03f, .06f, -.09f, .025f, .09f, -.06f, .04f, -.075f, .08f, -.02f });
            if (layer == 3 || layer == 4) return Depths[layer] + shift;
            if (layer == 5 || layer == 6) return Depths[layer] - shift * .5f;
            return Depths[layer];
        }

        public static float MacroLobe(float z, float x)
        {
            float amount = 1.1f;
            float shift = x < 0 ? 8.5f : 0;
            for (int i = 0; i < Lobes.Length; i++)
            {
                float distance = Mathf.Abs(z - Lobes[i] - shift) / LobeWidths[i];
                if (distance < 1) amount += LobeSizes[i] * (1 - distance) * (1 - distance);
            }
            return amount;
        }
        private static float JointRecess(float z, float x)
        {
            float amount = 0;
            for (int i = 1; i < Lobes.Length; i++)
            {
                float seam = Lobes[i] - LobeWidths[i] * .58f + (x < 0 ? 5.3f : 0);
                amount = Mathf.Max(amount, .65f * Mathf.Max(0, 1 - Mathf.Abs(z - seam) / .8f));
            }
            return amount;
        }
        private static void AddBoulder(List<Vector3> vertices, List<int> triangles, Vector3 center, float radius, int seed)
        {
            const int sides = 6; int start = vertices.Count;
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2 / sides + seed * .83f;
                    float r = radius * (ring == 1 ? 1 : ring == 0 ? .63f : .54f) * (1 + .13f * Mathf.Sin(i * 2.7f + seed));
                    float y = ring == 0 ? -1.1f : ring == 1 ? .7f : 2.3f + .35f * Mathf.Sin(i + seed);
                    vertices.Add(center + new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r));
                }
            for (int ring = 0; ring < 2; ring++) for (int i = 0; i < sides; i++)
            { int a = start + ring * sides + i, b = start + ring * sides + (i + 1) % sides, c = a + sides, d = b + sides; triangles.AddRange(new[] { a, c, b, b, c, d }); }
            int bottom = vertices.Count; vertices.Add(center + Vector3.down * 1.1f); int top = vertices.Count; vertices.Add(center + Vector3.up * 2.5f);
            for (int i = 0; i < sides; i++) { int j = (i + 1) % sides; triangles.AddRange(new[] { start + i, start + j, bottom, start + 12 + j, start + 12 + i, top }); }
        }

        public static Vector2[] WaterlineEnvelope(IReadOnlyList<Vector3> body, IReadOnlyList<int> bodyIndices,
            IReadOnlyList<Vector3> stones, IReadOnlyList<int> stoneIndices, float waterY)
        {
            var segments = new List<(Vector3 a, Vector3 b)>();
            void Intersections(IReadOnlyList<Vector3> v, IReadOnlyList<int> t)
            {
                for (int i = 0; i < t.Count; i += 3)
                {
                    var hits = new List<Vector3>(2);
                    for (int e = 0; e < 3; e++)
                    {
                        var a = v[t[i + e]]; var b = v[t[i + (e + 1) % 3]];
                        if ((a.y < waterY) == (b.y < waterY)) continue;
                        hits.Add(Vector3.Lerp(a, b, (waterY - a.y) / (b.y - a.y)));
                    }
                    if (hits.Count == 2) segments.Add((hits[0], hits[1]));
                }
            }
            Intersections(body, bodyIndices);
            if (segments.Count == 0) throw new InvalidOperationException("Coast has no water-plane intersections.");
            float start = Mathf.Ceil(segments.Min(s => Mathf.Min(s.a.z, s.b.z))), end = Mathf.Floor(segments.Max(s => Mathf.Max(s.a.z, s.b.z)));
            Intersections(stones, stoneIndices); // Detached rocks do not extend the continuous mainland profile range.
            var result = new List<Vector2>();
            for (float z = start; z <= end; z += .5f)
            {
                float x = float.NegativeInfinity;
                foreach (var s in segments)
                {
                    if (z < Mathf.Min(s.a.z, s.b.z) || z > Mathf.Max(s.a.z, s.b.z)) continue;
                    float hitX = Mathf.Abs(s.a.z - s.b.z) < .00001f ? Mathf.Max(s.a.x, s.b.x) : Mathf.Lerp(s.a.x, s.b.x, (z - s.a.z) / (s.b.z - s.a.z));
                    x = Mathf.Max(x, hitX);
                }
                if (float.IsNegativeInfinity(x)) throw new InvalidOperationException("Waterline envelope contains a gap at z=" + z);
                result.Add(new Vector2(z, x));
            }
            return result.ToArray();
        }
    }
}
