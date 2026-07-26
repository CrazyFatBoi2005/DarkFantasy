using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AsciiRenderer.Editor
{
    public static class AsciiGlyphAtlasGenerator
    {
        private const string AtlasPath = "Assets/AsciiRenderer/Textures/ascii-glyph-atlas.png";
        private const string MaterialPath = "Assets/AsciiRenderer/Materials/AsciiB1.mat";
        private const string ShaderName = "Hidden/AsciiRenderer/Glyph";
        private const string MainTextureKeyword = "_SOURCE_MAIN_TEX";
        private const string LocalContrastKeyword = "_ASCII_LOCAL_CONTRAST";
        private const int TileSize = 20;
        private const int Padding = 2;
        private const int LogicalSize = 8;
        private const int PixelScale = 2;

        private static readonly byte[][] GlyphRows =
        {
            new byte[] { 0, 0, 0, 0, 0, 0, 0, 0 },
            new byte[] { 0, 0, 0, 0, 0, 0, 0b00011000, 0b00011000 },
            new byte[] { 0, 0b00011000, 0b00011000, 0, 0, 0b00011000, 0b00011000, 0 },
            new byte[] { 0, 0, 0, 0b00111100, 0b00111100, 0, 0, 0 },
            new byte[] { 0, 0b00111100, 0b00111100, 0, 0b00111100, 0b00111100, 0, 0 },
            new byte[] { 0, 0b00011000, 0b00011000, 0b01111110, 0b01111110, 0b00011000, 0b00011000, 0 },
            new byte[] { 0, 0b01100110, 0b00111100, 0b11111111, 0b11111111, 0b00111100, 0b01100110, 0 },
            new byte[] { 0b00100100, 0b01111110, 0b11111111, 0b00100100, 0b00100100, 0b11111111, 0b01111110, 0b00100100 },
            new byte[] { 0b11000011, 0b11000110, 0b00001100, 0b00011000, 0b00110000, 0b01100011, 0b11000011, 0 },
            new byte[] { 0b00111100, 0b01100110, 0b11011110, 0b11011110, 0b11011100, 0b11000000, 0b01111100, 0 }
        };

        [MenuItem("Tools/ASCII Renderer/Generate Atlas and B1 Material")]
        public static void Generate()
        {
            var projectRoot = Directory.GetParent(Application.dataPath)?.FullName
                ?? throw new InvalidOperationException("Could not resolve the Unity project root.");
            var atlasFilePath = Path.Combine(projectRoot, AtlasPath);
            var materialFilePath = Path.Combine(projectRoot, MaterialPath);
            Directory.CreateDirectory(Path.GetDirectoryName(atlasFilePath)
                ?? throw new InvalidOperationException("Could not resolve the atlas directory."));
            Directory.CreateDirectory(Path.GetDirectoryName(materialFilePath)
                ?? throw new InvalidOperationException("Could not resolve the material directory."));

            var texture = new Texture2D(
                TileSize * GlyphRows.Length,
                TileSize,
                TextureFormat.RGBA32,
                false,
                true);
            try
            {
                texture.name = "ascii-glyph-atlas";
                texture.SetPixels32(BuildPixels());
                texture.Apply(false, false);
                File.WriteAllBytes(atlasFilePath, texture.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }

            AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(AtlasPath) as TextureImporter
                ?? throw new InvalidDataException("ASCII glyph atlas texture importer was not found.");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            var shader = Shader.Find(ShaderName)
                ?? throw new InvalidDataException("ASCII glyph shader was not found.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "AsciiB1" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            material.shader = shader;
            material.DisableKeyword(MainTextureKeyword);
            material.EnableKeyword(LocalContrastKeyword);
            material.SetTexture("_GlyphAtlas", AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath));
            material.SetFloat("_EffectEnabled", 1f);
            material.SetFloat("_Columns", 64f);
            material.SetFloat("_GlyphAspectRatio", 0.58f);
            material.SetFloat("_Gamma", 0.65f);
            material.SetFloat("_LumaExposure", 1.2f);
            material.SetFloat("_CharacterOffset", 0f);
            material.SetFloat("_MinimumGlyphIndex", 1f);
            material.SetFloat("_LocalContrastStrength", 0.2f);
            material.SetFloat("_ColorGain", 2f);
            material.SetFloat("_ColorLift", 0.12f);
            material.SetColor("_BackgroundColor", new Color(0.0235f, 0.0627f, 0.0941f, 1f));
            material.SetFloat("_PreserveSourceColor", 1f);
            material.SetColor("_GlyphColor", new Color(0.88f, 0.95f, 0.90f, 1f));
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();

            VerifyGeneratedAssets();
        }

        public static void VerifyGeneratedAssets()
        {
            var importer = AssetImporter.GetAtPath(AtlasPath) as TextureImporter
                ?? throw new InvalidDataException("ASCII glyph atlas texture importer was not found.");
            Require(!importer.sRGBTexture, "atlas must be imported as linear");
            Require(!importer.mipmapEnabled, "atlas must not use mipmaps");
            Require(importer.filterMode == FilterMode.Bilinear, "atlas must use bilinear filtering");
            Require(importer.wrapMode == TextureWrapMode.Clamp, "atlas must use clamp wrapping");
            Require(importer.textureCompression == TextureImporterCompression.Uncompressed,
                "atlas must be uncompressed");

            var projectRoot = Directory.GetParent(Application.dataPath)?.FullName
                ?? throw new InvalidOperationException("Could not resolve the Unity project root.");
            var atlasBytes = File.ReadAllBytes(Path.Combine(projectRoot, AtlasPath));
            var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                Require(ImageConversion.LoadImage(decoded, atlasBytes, false), "atlas PNG must decode");
                Require(decoded.width == TileSize * GlyphRows.Length && decoded.height == TileSize,
                    $"atlas dimensions must be {TileSize * GlyphRows.Length}x{TileSize}");

                var actual = decoded.GetPixels32();
                var expected = BuildPixels();
                var inkCounts = new int[GlyphRows.Length];
                for (var i = 0; i < actual.Length; i++)
                {
                    Require(actual[i].Equals(expected[i]), $"atlas pixel mismatch at index {i}");
                    if (actual[i].r == 255)
                    {
                        Require(actual[i].g == 255 && actual[i].b == 255 && actual[i].a == 255,
                            $"atlas ink must be opaque white at index {i}");
                        inkCounts[(i % decoded.width) / TileSize]++;
                    }
                }

                for (var glyph = 0; glyph < GlyphRows.Length; glyph++)
                {
                    var expectedInk = CountInk(GlyphRows[glyph]);
                    Require(inkCounts[glyph] == expectedInk,
                        $"tile {glyph} ink count must be {expectedInk}, got {inkCounts[glyph]}");
                    VerifyPadding(actual, decoded.width, glyph);
                }

                Debug.Log($"ASCII atlas verified: {decoded.width}x{decoded.height}; tile ink counts "
                    + string.Join(",", inkCounts)
                    + "; all clear/padding pixels transparent black; all ink pixels opaque white.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(decoded);
            }

            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath)
                ?? throw new InvalidDataException("Imported ASCII glyph atlas was not found.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath)
                ?? throw new InvalidDataException("ASCII B1 material was not found.");
            Require(material.shader != null && material.shader.name == ShaderName,
                $"material shader must be {ShaderName}");
            Require(material.GetTexture("_GlyphAtlas") == atlas, "material atlas reference must match");
            Require(!material.IsKeywordEnabled(MainTextureKeyword),
                $"material keyword {MainTextureKeyword} must be disabled");
            Require(material.IsKeywordEnabled(LocalContrastKeyword),
                $"material keyword {LocalContrastKeyword} must be enabled");
            RequireApproximately(material.GetFloat("_EffectEnabled"), 1f, "_EffectEnabled");
            RequireApproximately(material.GetFloat("_Columns"), 64f, "_Columns");
            RequireApproximately(material.GetFloat("_GlyphAspectRatio"), 0.58f, "_GlyphAspectRatio");
            RequireApproximately(material.GetFloat("_Gamma"), 0.65f, "_Gamma");
            RequireApproximately(material.GetFloat("_LumaExposure"), 1.2f, "_LumaExposure");
            RequireApproximately(material.GetFloat("_CharacterOffset"), 0f, "_CharacterOffset");
            RequireApproximately(material.GetFloat("_MinimumGlyphIndex"), 1f, "_MinimumGlyphIndex");
            RequireApproximately(material.GetFloat("_LocalContrastStrength"), 0.2f,
                "_LocalContrastStrength");
            RequireApproximately(material.GetFloat("_ColorGain"), 2f, "_ColorGain");
            RequireApproximately(material.GetFloat("_ColorLift"), 0.12f, "_ColorLift");
            RequireApproximately(material.GetFloat("_PreserveSourceColor"), 1f, "_PreserveSourceColor");
            RequireColor(material.GetColor("_BackgroundColor"),
                new Color(0.0235f, 0.0627f, 0.0941f, 1f), "_BackgroundColor");
            RequireColor(material.GetColor("_GlyphColor"),
                new Color(0.88f, 0.95f, 0.90f, 1f), "_GlyphColor");
            Debug.Log("ASCII B1 material verified: shader, atlas, keyword, enabled state, and B1 defaults.");
        }

        private static Color32[] BuildPixels()
        {
            var width = TileSize * GlyphRows.Length;
            var pixels = new Color32[width * TileSize];
            var clear = new Color32(0, 0, 0, 0);
            var ink = new Color32(255, 255, 255, 255);
            for (var i = 0; i < pixels.Length; i++) pixels[i] = clear;

            for (var glyph = 0; glyph < GlyphRows.Length; glyph++)
            for (var row = 0; row < LogicalSize; row++)
            for (var column = 0; column < LogicalSize; column++)
            {
                if ((GlyphRows[glyph][row] & (1 << (LogicalSize - 1 - column))) == 0) continue;
                for (var scaleY = 0; scaleY < PixelScale; scaleY++)
                for (var scaleX = 0; scaleX < PixelScale; scaleX++)
                {
                    var x = glyph * TileSize + Padding + column * PixelScale + scaleX;
                    var y = TileSize - 1 - Padding - row * PixelScale - scaleY;
                    pixels[y * width + x] = ink;
                }
            }

            return pixels;
        }

        private static int CountInk(byte[] rows)
        {
            var count = 0;
            foreach (var row in rows)
            for (var bit = 0; bit < 8; bit++)
                if ((row & (1 << bit)) != 0) count++;
            return count * PixelScale * PixelScale;
        }

        private static void VerifyPadding(Color32[] pixels, int width, int glyph)
        {
            var tileStart = glyph * TileSize;
            for (var localY = 0; localY < TileSize; localY++)
            for (var localX = 0; localX < TileSize; localX++)
            {
                if (localX >= Padding && localX < TileSize - Padding
                    && localY >= Padding && localY < TileSize - Padding)
                    continue;
                var pixel = pixels[localY * width + tileStart + localX];
                Require(pixel.r == 0 && pixel.g == 0 && pixel.b == 0 && pixel.a == 0,
                    $"tile {glyph} padding must be transparent black at ({localX},{localY})");
            }
        }

        private static void RequireApproximately(float actual, float expected, string property)
        {
            Require(Mathf.Abs(actual - expected) <= 0.0001f,
                $"{property} must be {expected}, got {actual}");
        }

        private static void RequireColor(Color actual, Color expected, string property)
        {
            RequireApproximately(actual.r, expected.r, property + ".r");
            RequireApproximately(actual.g, expected.g, property + ".g");
            RequireApproximately(actual.b, expected.b, property + ".b");
            RequireApproximately(actual.a, expected.a, property + ".a");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException("ASCII asset validation failed: " + message);
        }
    }
}
