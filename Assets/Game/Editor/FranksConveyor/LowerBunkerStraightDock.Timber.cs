using System;
using System.Collections.Generic;
using System.Linq;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        private const string TimberArt = PrefabFolder + "/Mine timber/";
        private const string TimberMeshes = TimberArt + "Metric timber surfaces.asset";

        public static void InstallMineTimber(Scene scene)
        {
            var roots = scene.GetRootGameObjects().Where(go => go.name == LowerBunkerPass.RootName ||
                go.name == RailsRoot || go.name == "07 | Rune freight room").ToArray();
            var boards = TimberMaterial("Sawn mine boards");
            var beams = TimberMaterial("Hewn mine beams");
            var grips = TimberMaterial("Polished mine grips");
            var desk = TimberMaterial("Intake desk atlas");
            var furniture = TimberMaterial("Carved bunk furniture atlas");
            var mapped = new Dictionary<string, Mesh>();
            if (AssetDatabase.LoadAssetAtPath<Mesh>(TimberMeshes))
                foreach (var item in AssetDatabase.LoadAllAssetsAtPath(TimberMeshes).OfType<Mesh>())
                    mapped[item.name] = item;

            int updated = 0;
            // Include nested prefab renderers, preserving their source assets and non-wood material slots.
            foreach (var renderer in roots.SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true)))
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                var filter = renderer.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh) continue;
                var slots = renderer.sharedMaterials;
                var repeats = new float[filter.sharedMesh.subMeshCount];
                bool changed = false;
                for (int slot = 0; slot < slots.Length; slot++)
                {
                    var source = slots[slot];
                    if (!source) continue;
                    string path = AssetDatabase.GetAssetPath(source);
                    if (path.StartsWith(TimberArt, StringComparison.Ordinal)) continue;
                    if (source.name == "MI_Trim_Furniture" || source.name == "Prop_MI_Trim_Furniture")
                    {
                        slots[slot] = furniture;
                        changed = true;
                        continue;
                    }
                    // This single UV atlas contains rivets and tools as well as timber.
                    if (path == "Assets/Game/Art/LowerBunkerAccents/Generated/Desk.mat")
                    {
                        slots[slot] = desk;
                        changed = true;
                        continue;
                    }
                    if (slot >= repeats.Length || !IsMineTimber(source)) continue;
                    string part = renderer.name.ToLowerInvariant();
                    bool grip = part.Contains("handle") || part.Contains("knob") || part.Contains("grip") ||
                                part.Contains("pin") || part.Contains("spindle");
                    bool board = part.Contains("board") || part.Contains("deck") || part.Contains("floor") ||
                                 part.Contains("shelf") || part.Contains("shelves") || part.Contains("bed") ||
                                 part.Contains("desk") || part.Contains("table") || part.Contains("plank") ||
                                 part.Contains("panel") || part.Contains("screen") || part.Contains("counter") ||
                                 part.Contains("sill") || part.Contains("cover") || part.Contains("lagging");
                    slots[slot] = grip ? grips : board ? boards : beams;
                    repeats[slot] = grip ? .43f : board ? 1.55f : .87f;
                    changed = true;
                }
                if (!changed) continue;
                if (repeats.Any(tile => tile > 0))
                {
                    var source = filter.sharedMesh;
                    var scale = renderer.transform.lossyScale;
                    scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long localId);
                    string signature = guid + ":" + localId + ":" + source.name + ":" + scale.ToString("F4") +
                                       ":" + string.Join(",", repeats.Select(r => Mathf.RoundToInt(r * 100)));
                    string key = "Metric timber " + Hash128.Compute(signature);
                    if (!mapped.TryGetValue(key, out var mesh))
                    {
                        mesh = ProjectTimberFaces(source, scale, repeats);
                        mesh.name = key;
                        if (!AssetDatabase.LoadAssetAtPath<Mesh>(TimberMeshes))
                            AssetDatabase.CreateAsset(new Mesh { name = "Metric timber surfaces" }, TimberMeshes);
                        AssetDatabase.AddObjectToAsset(mesh, TimberMeshes);
                        mapped.Add(key, mesh);
                    }
                    Undo.RecordObject(filter, UndoName);
                    filter.sharedMesh = mesh;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                    EditorUtility.SetDirty(filter);
                }
                Undo.RecordObject(renderer, UndoName);
                renderer.sharedMaterials = slots;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                EditorUtility.SetDirty(renderer);
                updated++;
            }
            if (updated > 0) AssetDatabase.SaveAssets();
            Debug.Log($"[Straight Dock] Applied lower mine timber to {updated} renderers.");
        }

        private static Material TimberMaterial(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(TimberArt + name + ".mat");
            if (!material) throw new InvalidOperationException("Missing mine timber material " + name);
            return material;
        }

        private static bool IsMineTimber(Material source)
        {
            string name = source.name.ToLowerInvariant().Replace('_', ' ');
            return name.Contains(" oak") || name.StartsWith("oak") || name.StartsWith("floor oak") ||
                   name == "timber" || name == "pine" || name == "floorpine" || name == "flooroak" ||
                   name == "wood" || name == "dk wood dark" || name == "ashwood" || name.StartsWith("soot-dark mine");
        }

        // A mine-frame mesh can contain dozens of differently oriented beams. Fit the
        // grain per quad in object-local metres so moving decks keep their mapping.
        private static Mesh ProjectTimberFaces(Mesh source, Vector3 scale, float[] repeat)
        {
            var vertices = source.vertices;
            var normals = source.normals;
            var colours = source.colors32;
            var uv = source.uv;
            var lightmap = source.uv2;
            var tangents = source.tangents;
            var points = new List<Vector3>();
            var shades = new List<Vector3>();
            var tints = new List<Color32>();
            var mapped = new List<Vector2>();
            var baked = new List<Vector2>();
            var directions = new List<Vector4>();
            var indices = new List<int>[source.subMeshCount];
            for (int slot = 0; slot < indices.Length; slot++)
            {
                var input = source.GetTriangles(slot);
                var output = indices[slot] = new List<int>(input.Length);
                for (int i = 0; i < input.Length;)
                {
                    int length = 3;
                    Vector3 P(int k) => Vector3.Scale(vertices[input[i + k]], scale);
                    var a = P(0);
                    var b = P(1);
                    var c = P(2);
                    var along = (b - a).normalized;
                    var normal = Vector3.Cross(b - a, c - a).normalized;
                    if (repeat[slot] > 0 && i + 5 < input.Length)
                    {
                        var d = P(3);
                        var e = P(4);
                        var f = P(5);
                        var secondNormal = Vector3.Cross(e - d, f - d).normalized;
                        int matches = 0;
                        foreach (var p in new[] { d, e, f })
                            if (p == a || p == b || p == c) matches++;
                        if (matches == 2 && Vector3.Dot(normal, secondNormal) > .92f)
                        {
                            length = 6;
                            var ring = new[] { a, b, c, d, e, f };
                            float longest = 0;
                            for (int edge = 0; edge < 6; edge++)
                            {
                                var left = ring[edge];
                                var right = ring[edge / 3 * 3 + (edge + 1) % 3];
                                bool sharedLeft = edge < 3 ? left == d || left == e || left == f : left == a || left == b || left == c;
                                bool sharedRight = edge < 3 ? right == d || right == e || right == f : right == a || right == b || right == c;
                                if (sharedLeft && sharedRight) continue;
                                var side = right - left;
                                if (side.sqrMagnitude <= longest) continue;
                                longest = side.sqrMagnitude;
                                along = side.normalized;
                            }
                        }
                    }
                    var across = Vector3.Cross(normal, along).normalized;
                    for (int corner = 0; corner < length; corner++)
                    {
                        int j = input[i + corner];
                        var p = P(corner);
                        output.Add(points.Count);
                        points.Add(vertices[j]);
                        if (normals.Length != 0) shades.Add(normals[j]);
                        if (colours.Length != 0) tints.Add(colours[j]);
                        if (tangents.Length != 0) directions.Add(tangents[j]);
                        if (lightmap.Length != 0) baked.Add(lightmap[j]);
                        mapped.Add(repeat[slot] > 0
                            ? new Vector2(Vector3.Dot(p, along), Vector3.Dot(p, across)) / repeat[slot]
                            : uv.Length != 0 ? uv[j] : Vector2.zero);
                    }
                    i += length;
                }
            }
            var result = new Mesh { indexFormat = points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            result.SetVertices(points);
            result.SetUVs(0, mapped);
            if (baked.Count > 0) result.SetUVs(1, baked);
            if (shades.Count > 0) result.SetNormals(shades);
            if (tints.Count > 0) result.SetColors(tints);
            if (directions.Count > 0) result.SetTangents(directions);
            result.subMeshCount = indices.Length;
            for (int i = 0; i < indices.Length; i++) result.SetTriangles(indices[i], i);
            if (shades.Count == 0) result.RecalculateNormals();
            result.bounds = source.bounds;
            return result;
        }
    }
}
