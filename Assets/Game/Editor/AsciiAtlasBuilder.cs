using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds the glyph atlas from real font glyphs, per design/05 A8: rasterise the font, measure
    /// each glyph's actual pixel coverage, sort by it and drop duplicates instead of trusting a
    /// ramp copied off the internet. Four directional strokes are appended for A14 edge glyphs.
    /// Source is the TextMesh Pro SDF atlas that ships with the project, thresholded back to
    /// coverage.
    /// </summary>
    public static class AsciiAtlasBuilder
    {
        public enum CharacterSet
        {
            /// <summary>Punctuation only — cleanest silhouette at small cell sizes.</summary>
            Punctuation,

            /// <summary>Punctuation plus digits and capitals — denser mid tones.</summary>
            Alphanumeric,

            /// <summary>Every printable ASCII character, lowercase included.</summary>
            FullAscii,
        }

        public const int TileSize = 16;

        /// <summary>
        /// Empty pixels around every tile. Without them bilinear sampling at a cell edge blends in
        /// the neighbouring glyph, which shows up as a bright frame around each cell.
        /// </summary>
        public const int Gutter = 2;

        public const int SlotSize = TileSize + (Gutter * 2);

        /// <summary>Share of a slot taken by one gutter — the shader insets by this.</summary>
        public const float GutterFraction = Gutter / (float)SlotSize;
        public const int RampCount = 12;
        public const int DirectionalCount = 4;

        /// <summary>Three weights of '?' so an unknown object keeps volume instead of going flat.</summary>
        public const int QuestionCount = 3;

        public const int QuestionBase = RampCount + DirectionalCount;
        public const int GlyphCount = QuestionBase + QuestionCount;

        public const string AtlasPath = "Assets/Game/Art/ascii-atlas.png";

        private const string FontAssetPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string DirectionalCharacters = "|/_\\";

        [MenuItem("Dark Fantasy/Atlas: Punctuation", priority = 40)]
        public static void RebuildPunctuation() => Rebuild(CharacterSet.Punctuation);

        [MenuItem("Dark Fantasy/Atlas: Alphanumeric", priority = 41)]
        public static void RebuildAlphanumeric() => Rebuild(CharacterSet.Alphanumeric);

        [MenuItem("Dark Fantasy/Atlas: Full ASCII", priority = 42)]
        public static void RebuildFullAscii() => Rebuild(CharacterSet.FullAscii);

        public static bool Rebuild(CharacterSet characterSet)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (font == null || font.atlasTexture == null)
            {
                Debug.LogError($"[AsciiAtlas] Font asset not found at {FontAssetPath}");
                return false;
            }

            // After a domain reload the character->glyph links are unresolved and every glyphRect
            // reads as 0x0; this rebuilds them.
            font.ReadFontAssetDefinition();

            Texture2D atlasSource = ReadableCopy(font.atlasTexture);
            var lookup = font.characterTable.ToDictionary(character => (int)character.unicode, character => character);

            var measured = new List<(char character, float coverage, float[,] tile)>
            {
                // Space carries no glyph in the atlas; it is the empty end of the ramp.
                (' ', 0f, new float[TileSize, TileSize]),
            };

            foreach (char candidate in Candidates(characterSet))
            {
                if (candidate == ' '
                    || !lookup.TryGetValue(candidate, out TMP_Character tmpCharacter)
                    || tmpCharacter.glyph == null
                    || tmpCharacter.glyph.glyphRect.width <= 0
                    || tmpCharacter.glyph.glyphRect.height <= 0)
                {
                    continue;
                }

                float[,] tile = Rasterise(atlasSource, tmpCharacter, font.atlasPadding);
                measured.Add((candidate, Coverage(tile), tile));
            }

            Object.DestroyImmediate(atlasSource);

            // Sort by measured coverage and keep only steps that actually differ on screen.
            var ramp = new List<(char character, float coverage, float[,] tile)>();
            foreach (var entry in measured.OrderBy(entry => entry.coverage))
            {
                if (ramp.Count == 0 || entry.coverage - ramp[ramp.Count - 1].coverage >= 0.012f)
                {
                    ramp.Add(entry);
                }
            }

            if (ramp.Count < RampCount)
            {
                Debug.LogWarning($"[AsciiAtlas] Only {ramp.Count} distinct steps in {characterSet}; "
                                 + "the ramp will repeat tones.");
            }

            // Spread the ramp across the whole tonal range instead of taking the darkest twelve.
            var selected = new List<(char character, float coverage, float[,] tile)>();
            for (int i = 0; i < RampCount; i++)
            {
                int index = ramp.Count <= 1
                    ? 0
                    : Mathf.RoundToInt(i * (ramp.Count - 1) / (float)(RampCount - 1));
                selected.Add(ramp[Mathf.Clamp(index, 0, ramp.Count - 1)]);
            }

            var directional = new List<float[,]>();
            foreach (char stroke in DirectionalCharacters)
            {
                bool usable = lookup.TryGetValue(stroke, out TMP_Character character)
                    && character.glyph != null
                    && character.glyph.glyphRect.width > 0;
                directional.Add(usable
                    ? RasteriseStretched(font, character)
                    : new float[TileSize, TileSize]);
            }

            var question = new List<float[,]>();
            if (lookup.TryGetValue('?', out TMP_Character questionCharacter)
                && questionCharacter.glyph != null
                && questionCharacter.glyph.glyphRect.width > 0)
            {
                foreach (float scale in new[] { 0.62f, 0.78f, 0.94f })
                {
                    question.Add(RasteriseQuestion(font, questionCharacter, scale));
                }
            }
            else
            {
                for (int i = 0; i < QuestionCount; i++)
                {
                    question.Add(new float[TileSize, TileSize]);
                }
            }

            WriteAtlas(selected.Select(entry => entry.tile).Concat(directional).Concat(question).ToList());

            string ladder = string.Join(", ",
                selected.Select(entry => $"'{entry.character}' {entry.coverage:0.000}"));
            Debug.Log($"[AsciiAtlas] {characterSet}: {measured.Count} glyphs measured, "
                      + $"{ramp.Count} distinct, ramp = {ladder}");
            return true;
        }

        private static IEnumerable<char> Candidates(CharacterSet characterSet)
        {
            yield return ' ';
            const string punctuation = ".,:;'`\"^~-_=+*!?/\\|()[]{}<>#%&$@";
            foreach (char c in punctuation)
            {
                yield return c;
            }

            if (characterSet == CharacterSet.Punctuation)
            {
                yield break;
            }

            for (char c = '0'; c <= '9'; c++)
            {
                yield return c;
            }

            for (char c = 'A'; c <= 'Z'; c++)
            {
                yield return c;
            }

            if (characterSet != CharacterSet.FullAscii)
            {
                yield break;
            }

            for (char c = 'a'; c <= 'z'; c++)
            {
                yield return c;
            }
        }

        private static Texture2D ReadableCopy(Texture source)
        {
            var temporary = RenderTexture.GetTemporary(
                source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(source, temporary);

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = temporary;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, true);
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(temporary);
            return copy;
        }

        /// <summary>
        /// Samples one SDF glyph into a tile. The glyph box is stretched to the cell rather than
        /// letterboxed: at 2 px cells the proportions of a letter are invisible anyway, while the
        /// ink it puts down is the whole point — letterboxing capped the ramp at 27% coverage.
        /// </summary>
        private static float[,] Rasterise(Texture2D atlas, TMP_Character character, int padding)
        {
            var rect = character.glyph.glyphRect;
            float width = rect.width + (padding * 2f);
            float height = rect.height + (padding * 2f);

            float[,] tile = new float[TileSize, TileSize];
            for (int y = 0; y < TileSize; y++)
            {
                for (int x = 0; x < TileSize; x++)
                {
                    float u = (rect.x - padding + ((x + 0.5f) / TileSize * width)) / atlas.width;
                    float v = (rect.y - padding + ((y + 0.5f) / TileSize * height)) / atlas.height;
                    // SDF: 0.5 is the glyph outline, so threshold back into coverage.
                    float distance = atlas.GetPixelBilinear(u, v).a;
                    tile[x, y] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.46f, 0.54f, distance));
                }
            }

            return tile;
        }

        /// <summary>
        /// Edge strokes must span the cell, so they are stretched instead of letterboxed.
        /// <paramref name="scale"/> below 1 shrinks the glyph inside the tile, which is how the
        /// three '?' weights are produced.
        /// </summary>
        private static float[,] RasteriseStretched(TMP_FontAsset font, TMP_Character character, float scale = 1f)
        {
            Texture2D atlas = ReadableCopy(font.atlasTexture);
            var rect = character.glyph.glyphRect;
            int padding = font.atlasPadding;
            float margin = (1f - Mathf.Clamp(scale, 0.1f, 1f)) * 0.5f;

            float[,] tile = new float[TileSize, TileSize];
            for (int y = 0; y < TileSize; y++)
            {
                for (int x = 0; x < TileSize; x++)
                {
                    float tx = Mathf.InverseLerp(margin, 1f - margin, (x + 0.5f) / TileSize);
                    float ty = Mathf.InverseLerp(margin, 1f - margin, (y + 0.5f) / TileSize);
                    float u = (rect.x - padding + (tx * (rect.width + (padding * 2f)))) / atlas.width;
                    float v = (rect.y - padding + (ty * (rect.height + (padding * 2f)))) / atlas.height;
                    float distance = atlas.GetPixelBilinear(u, v).a;
                    tile[x, y] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.46f, 0.54f, distance));
                }
            }

            Object.DestroyImmediate(atlas);
            return tile;
        }

        /// <summary>
        /// '?' is read as a symbol, not as a tone, so it keeps its proportions (stretching turns it
        /// into a blob) and uses a hard threshold instead of the soft ramp edge.
        /// </summary>
        private static float[,] RasteriseQuestion(TMP_FontAsset font, TMP_Character character, float scale)
        {
            Texture2D atlas = ReadableCopy(font.atlasTexture);
            var rect = character.glyph.glyphRect;
            int padding = font.atlasPadding;

            float width = rect.width + (padding * 2f);
            float height = rect.height + (padding * 2f);
            float span = Mathf.Max(width, height) / Mathf.Clamp(scale, 0.1f, 1f);
            float originX = rect.x - padding - ((span - width) * 0.5f);
            float originY = rect.y - padding - ((span - height) * 0.5f);

            float[,] tile = new float[TileSize, TileSize];
            for (int y = 0; y < TileSize; y++)
            {
                for (int x = 0; x < TileSize; x++)
                {
                    float u = (originX + ((x + 0.5f) / TileSize * span)) / atlas.width;
                    float v = (originY + ((y + 0.5f) / TileSize * span)) / atlas.height;
                    float distance = atlas.GetPixelBilinear(u, v).a;
                    tile[x, y] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.49f, 0.53f, distance));
                }
            }

            Object.DestroyImmediate(atlas);
            return tile;
        }

        private static void WriteAtlas(List<float[,]> tiles)
        {
            var atlas = new Texture2D(SlotSize * tiles.Count, SlotSize, TextureFormat.RGBA32, false);
            for (int x = 0; x < atlas.width; x++)
            {
                for (int y = 0; y < atlas.height; y++)
                {
                    atlas.SetPixel(x, y, Color.clear);
                }
            }

            for (int i = 0; i < tiles.Count; i++)
            {
                for (int y = 0; y < TileSize; y++)
                {
                    for (int x = 0; x < TileSize; x++)
                    {
                        float value = tiles[i][x, y];
                        atlas.SetPixel(
                            (i * SlotSize) + Gutter + x,
                            Gutter + y,
                            new Color(value, value, value, value));
                    }
                }
            }

            atlas.Apply();
            Directory.CreateDirectory(Path.GetFullPath(Path.GetDirectoryName(AtlasPath)));
            File.WriteAllBytes(
                Path.Combine(Directory.GetParent(Application.dataPath).FullName, AtlasPath),
                atlas.EncodeToPNG());
            Object.DestroyImmediate(atlas);

            AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(AtlasPath);
            importer.textureType = TextureImporterType.Default;
            // Without this Unity rescales the atlas to the nearest power of two (380x20 -> 256x16)
            // and every glyph arrives resampled and smeared.
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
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
    }
}
