using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds the glyph atlas the ASCII pass samples.
    /// Two design files drive this: 05 A8 (the ramp must be sorted by *measured* pixel coverage,
    /// not by taste) and 05 A14 (directional glyphs for edges found in normals/depth).
    /// Layout: <see cref="RampCount"/> ramp tiles sorted by coverage, then 4 directional tiles
    /// in the order vertical, slash, horizontal, backslash.
    /// </summary>
    public static class AsciiAtlasBuilder
    {
        public const int TileSize = 16;
        public const int RampCount = 12;
        public const int DirectionalCount = 4;
        public const int GlyphCount = RampCount + DirectionalCount;

        private const string AtlasPath = "Assets/Game/Art/ascii-atlas.png";

        [MenuItem("Dark Fantasy/Rebuild ASCII Atlas", priority = 26)]
        public static void Rebuild()
        {
            var ramp = new[]
            {
                DrawEmpty(),
                DrawDot(),
                DrawColon(),
                DrawDash(),
                DrawEquals(),
                DrawPlus(),
                DrawAsterisk(),
                DrawPercent(),
                DrawHash(),
                DrawAt(),
                DrawDenseBlock(),
                DrawFullBlock(),
            };

            // A8: sort by what the glyphs actually cover, and report duplicates instead of
            // silently keeping two steps that look identical on screen.
            var measured = ramp
                .Select(tile => new { tile, coverage = Coverage(tile) })
                .OrderBy(entry => entry.coverage)
                .ToArray();

            string report = string.Join(", ", measured.Select(entry => entry.coverage.ToString("0.000")));
            for (int i = 1; i < measured.Length; i++)
            {
                if (Mathf.Abs(measured[i].coverage - measured[i - 1].coverage) < 0.02f)
                {
                    Debug.LogWarning(
                        $"[AsciiAtlas] Ramp steps {i - 1} and {i} differ by less than 2% coverage — "
                        + "they will read as the same tone.");
                }
            }

            var directional = new[] { DrawVertical(), DrawSlash(), DrawHorizontal(), DrawBackslash() };

            var atlas = new Texture2D(TileSize * GlyphCount, TileSize, TextureFormat.RGBA32, false);
            for (int i = 0; i < GlyphCount; i++)
            {
                float[,] tile = i < RampCount ? measured[i].tile : directional[i - RampCount];
                for (int y = 0; y < TileSize; y++)
                {
                    for (int x = 0; x < TileSize; x++)
                    {
                        float value = tile[x, y];
                        atlas.SetPixel((i * TileSize) + x, y, new Color(value, value, value, value));
                    }
                }
            }

            atlas.Apply();
            Directory.CreateDirectory(Path.GetFullPath(Path.GetDirectoryName(AtlasPath)));
            File.WriteAllBytes(
                Path.Combine(Directory.GetParent(Application.dataPath).FullName, AtlasPath),
                atlas.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(atlas);

            AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(AtlasPath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();

            Debug.Log($"[AsciiAtlas] Rebuilt {GlyphCount} glyphs ({RampCount} ramp + {DirectionalCount} directional). "
                      + $"Measured coverage: {report}");
        }

        private static float Coverage(float[,] tile)
        {
            float sum = 0f;
            foreach (float value in tile)
            {
                sum += value;
            }

            return sum / (TileSize * TileSize);
        }

        private static float[,] New() => new float[TileSize, TileSize];

        private static void Disc(float[,] tile, float centerX, float centerY, float radius)
        {
            for (int y = 0; y < TileSize; y++)
            {
                for (int x = 0; x < TileSize; x++)
                {
                    float distance = Mathf.Sqrt(
                        ((x + 0.5f - centerX) * (x + 0.5f - centerX))
                        + ((y + 0.5f - centerY) * (y + 0.5f - centerY)));
                    tile[x, y] = Mathf.Max(tile[x, y], Mathf.Clamp01(radius - distance));
                }
            }
        }

        private static void Line(float[,] tile, Vector2 from, Vector2 to, float halfWidth)
        {
            Vector2 direction = to - from;
            float lengthSquared = Mathf.Max(direction.sqrMagnitude, 1e-4f);
            for (int y = 0; y < TileSize; y++)
            {
                for (int x = 0; x < TileSize; x++)
                {
                    var point = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(point - from, direction) / lengthSquared);
                    float distance = Vector2.Distance(point, from + (direction * t));
                    tile[x, y] = Mathf.Max(tile[x, y], Mathf.Clamp01(halfWidth - distance + 0.5f));
                }
            }
        }

        private static float[,] DrawEmpty() => New();

        private static float[,] DrawDot()
        {
            float[,] tile = New();
            Disc(tile, 8f, 7f, 2f);
            return tile;
        }

        private static float[,] DrawColon()
        {
            float[,] tile = New();
            Disc(tile, 8f, 5f, 2f);
            Disc(tile, 8f, 11f, 2f);
            return tile;
        }

        private static float[,] DrawDash()
        {
            float[,] tile = New();
            Line(tile, new Vector2(3f, 8f), new Vector2(13f, 8f), 1.2f);
            return tile;
        }

        private static float[,] DrawEquals()
        {
            float[,] tile = New();
            Line(tile, new Vector2(2.5f, 5f), new Vector2(13.5f, 5f), 1.25f);
            Line(tile, new Vector2(2.5f, 11f), new Vector2(13.5f, 11f), 1.25f);
            return tile;
        }

        private static float[,] DrawPlus()
        {
            float[,] tile = New();
            Line(tile, new Vector2(3f, 8f), new Vector2(13f, 8f), 1.1f);
            Line(tile, new Vector2(8f, 3f), new Vector2(8f, 13f), 1.1f);
            return tile;
        }

        private static float[,] DrawAsterisk()
        {
            float[,] tile = New();
            Line(tile, new Vector2(3f, 8f), new Vector2(13f, 8f), 1.35f);
            Line(tile, new Vector2(8f, 3f), new Vector2(8f, 13f), 1.35f);
            Line(tile, new Vector2(4f, 4f), new Vector2(12f, 12f), 1.2f);
            Line(tile, new Vector2(12f, 4f), new Vector2(4f, 12f), 1.2f);
            return tile;
        }

        private static float[,] DrawPercent()
        {
            float[,] tile = New();
            Line(tile, new Vector2(4f, 3f), new Vector2(12f, 13f), 1.35f);
            Disc(tile, 4.5f, 11.5f, 2.9f);
            Disc(tile, 11.5f, 4.5f, 2.9f);
            return tile;
        }

        private static float[,] DrawHash()
        {
            float[,] tile = New();
            Line(tile, new Vector2(2f, 5.5f), new Vector2(14f, 5.5f), 1.5f);
            Line(tile, new Vector2(2f, 10.5f), new Vector2(14f, 10.5f), 1.5f);
            Line(tile, new Vector2(5.5f, 2f), new Vector2(5.5f, 14f), 1.5f);
            Line(tile, new Vector2(10.5f, 2f), new Vector2(10.5f, 14f), 1.5f);
            return tile;
        }

        private static float[,] DrawAt()
        {
            float[,] tile = New();
            Disc(tile, 8f, 8f, 7.2f);
            for (int y = 0; y < TileSize; y++)
            {
                for (int x = 0; x < TileSize; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8f, 8f));
                    if (distance < 2.8f && distance > 1.4f)
                    {
                        tile[x, y] = 0f;
                    }
                }
            }

            return tile;
        }

        private static float[,] DrawDenseBlock()
        {
            float[,] tile = New();
            for (int y = 1; y < TileSize - 1; y++)
            {
                for (int x = 1; x < TileSize - 1; x++)
                {
                    tile[x, y] = ((x + y) % 2 == 0) ? 1f : 0.75f;
                }
            }

            return tile;
        }

        private static float[,] DrawFullBlock()
        {
            float[,] tile = New();
            for (int y = 0; y < TileSize; y++)
            {
                for (int x = 0; x < TileSize; x++)
                {
                    tile[x, y] = 1f;
                }
            }

            return tile;
        }

        private static float[,] DrawVertical()
        {
            float[,] tile = New();
            Line(tile, new Vector2(8f, 1f), new Vector2(8f, 15f), 1.2f);
            return tile;
        }

        private static float[,] DrawHorizontal()
        {
            float[,] tile = New();
            Line(tile, new Vector2(1f, 8f), new Vector2(15f, 8f), 1.2f);
            return tile;
        }

        private static float[,] DrawSlash()
        {
            float[,] tile = New();
            Line(tile, new Vector2(2f, 2f), new Vector2(14f, 14f), 1.2f);
            return tile;
        }

        private static float[,] DrawBackslash()
        {
            float[,] tile = New();
            Line(tile, new Vector2(14f, 2f), new Vector2(2f, 14f), 1.2f);
            return tile;
        }
    }
}
