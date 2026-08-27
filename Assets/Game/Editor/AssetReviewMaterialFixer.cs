using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// The Quaternius MegaKits ship Unreal-style material instances (MI_Trim_Metal…) that
    /// carry no texture reference, so Unity imports them white. This rebuilds a URP material
    /// per trim sheet and remaps every FBX onto it. Idempotent — re-running only refreshes.
    /// </summary>
    public static class AssetReviewMaterialFixer
    {
        private const string Root = "Assets/AssetReview";

        private static readonly string[] Packs =
        {
            "q_fantasy-props-megakit",
            "q_medieval-village-megakit",
            "q_stylized-nature-megakit"
        };

        // Leaf and cloth planes are alpha-cut; without this they render as solid quads.
        private static readonly string[] CutoutHints =
        {
            "leaf", "leaves", "flower", "grass", "clover", "vine", "banner", "cobweb", "fern", "bush"
        };

        [MenuItem("Dark Fantasy/Asset Review/Fix Quaternius Materials")]
        public static void Fix()
        {
            var fixedCount = 0;
            var missed = new List<string>();

            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (var pack in Packs)
                {
                    var packRoot = $"{Root}/{pack}";
                    if (!AssetDatabase.IsValidFolder(packRoot)) continue;

                    var textures = AssetDatabase
                        .FindAssets("t:Texture2D", new[] { packRoot })
                        .Select(AssetDatabase.GUIDToAssetPath)
                        .GroupBy(Path.GetFileNameWithoutExtension)
                        .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

                    var materialFolder = $"{packRoot}/_Materials";
                    if (!AssetDatabase.IsValidFolder(materialFolder))
                        AssetDatabase.CreateFolder(packRoot, "_Materials");

                    var cache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

                    foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { packRoot }))
                    {
                        var path = AssetDatabase.GUIDToAssetPath(guid);
                        if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                        if (AssetImporter.GetAtPath(path) is not ModelImporter importer) continue;

                        var changed = false;
                        foreach (var material in AssetDatabase.LoadAllAssetsAtPath(path)
                                     .OfType<Material>())
                        {
                            var sourceName = material.name;
                            var built = GetOrBuild(sourceName, textures, cache, materialFolder);
                            if (built == null) { missed.Add($"{pack}/{sourceName}"); continue; }

                            importer.AddRemap(
                                new AssetImporter.SourceAssetIdentifier(typeof(Material), sourceName),
                                built);
                            changed = true;
                        }

                        if (!changed) continue;
                        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                        importer.SaveAndReimport();
                        fixedCount++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh();
            }

            Debug.Log($"Asset review: remapped {fixedCount} models. " +
                      $"Unmatched materials: {(missed.Count == 0 ? "none" : string.Join(", ", missed.Distinct()))}");
        }

        private static Material GetOrBuild(
            string sourceName,
            IReadOnlyDictionary<string, string> textures,
            IDictionary<string, Material> cache,
            string materialFolder)
        {
            if (cache.TryGetValue(sourceName, out var cached)) return cached;

            var baseTexturePath = ResolveTexture(sourceName, textures, "BaseColor");
            if (baseTexturePath == null) return null;

            var assetPath = $"{materialFolder}/{Sanitize(sourceName)}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            var created = material == null;
            if (created)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = new Material(shader) { name = sourceName };
            }

            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(baseTexturePath));
            material.SetFloat("_Smoothness", 0.08f);

            var normalPath = ResolveTexture(sourceName, textures, "Normal");
            if (normalPath != null)
            {
                MarkAsNormalMap(normalPath);
                material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
                material.EnableKeyword("_NORMALMAP");
            }

            if (CutoutHints.Any(hint => sourceName.ToLowerInvariant().Contains(hint)))
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", 0.5f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = 2450;
            }

            if (created) AssetDatabase.CreateAsset(material, assetPath);
            else EditorUtility.SetDirty(material);

            cache[sourceName] = material;
            return material;
        }

        /// <summary>
        /// MI_Trim_Props_Vertex → T_Trim_Props_BaseColor; Bark_DeadTree → Bark_DeadTree.
        /// Suffixes that only mark a variant are peeled off one at a time.
        /// </summary>
        private static string ResolveTexture(
            string sourceName,
            IReadOnlyDictionary<string, string> textures,
            string channel)
        {
            if (channel == "BaseColor"
                && Aliases.TryGetValue(sourceName, out var alias)
                && textures.TryGetValue(alias, out var aliased))
                return aliased;

            var core = sourceName;
            if (core.StartsWith("MI_", StringComparison.OrdinalIgnoreCase)) core = core.Substring(3);
            core = core.Split('.')[0];

            while (!string.IsNullOrEmpty(core))
            {
                foreach (var candidate in Candidates(core, channel))
                    if (textures.TryGetValue(candidate, out var path))
                        return path;

                var cut = core.LastIndexOf('_');
                if (cut <= 0) break;
                core = core.Substring(0, cut);
            }

            return null;
        }

        // Trim sheets these materials borrow from, where the name gives nothing away.
        private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
        {
            ["MI_Banner"] = "T_Trim_Cloth_BaseColor",
            ["MI_Page_Empty"] = "T_Page_Noise",
            ["MI_WindowGlass"] = "T_WindowGradient",
            ["MI_MetalOrnaments"] = "T_WoodTrim_BaseColor",
            ["MI_Vine"] = "T_VineLeaf"
        };

        private static IEnumerable<string> Candidates(string core, string channel)
        {
            yield return $"T_{core}_{channel}";
            yield return $"{core}_{channel}";
            if (channel != "BaseColor") yield break;
            yield return $"{core}_Diffuse";
            yield return $"T_{core}_Diffuse";
            yield return core;
            yield return $"T_{core}";
        }

        private static void MarkAsNormalMap(string path)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) return;
            if (importer.textureType == TextureImporterType.NormalMap) return;
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }

        private static string Sanitize(string value)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
            return value;
        }
    }
}
