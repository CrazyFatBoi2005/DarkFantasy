using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Bakes the '?' checkerboard into a tiling texture.
    /// An analytic lattice has to pick a cell size, and any discrete choice pops when the camera
    /// moves across a step. A tiling texture hands that job to mipmaps, which blend continuously,
    /// so the marks stay glued to the surface without re-tiling in front of the player.
    /// </summary>
    public static class UnknownPatternBuilder
    {
        public const string PatternPath = "Assets/Game/Art/unknown-pattern.png";

        private const int CellSize = 64;
        private const int PatternSize = CellSize * 2;
        private const string FontAssetPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        [MenuItem("Dark Fantasy/Rebuild Unknown Pattern", priority = 43)]
        public static void Rebuild()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (font == null || font.atlasTexture == null)
            {
                Debug.LogError($"[UnknownPattern] Font asset not found at {FontAssetPath}");
                return;
            }

            font.ReadFontAssetDefinition();
            TMP_Character question = null;
            foreach (TMP_Character character in font.characterTable)
            {
                if (character.unicode == '?')
                {
                    question = character;
                }
            }

            if (question?.glyph == null || question.glyph.glyphRect.width <= 0)
            {
                Debug.LogError("[UnknownPattern] The font has no usable '?' glyph.");
                return;
            }

            Texture2D atlas = ReadableCopy(font.atlasTexture);
            float[,] glyph = RasteriseQuestion(atlas, question, font.atlasPadding);
            Object.DestroyImmediate(atlas);

            var pattern = new Texture2D(PatternSize, PatternSize, TextureFormat.RGBA32, true);
            for (int y = 0; y < PatternSize; y++)
            {
                for (int x = 0; x < PatternSize; x++)
                {
                    pattern.SetPixel(x, y, Color.clear);
                }
            }

            // Two marks on the diagonal make the tile itself a checkerboard, so repeating it keeps
            //   ? ? ?
            //    ? ?
            //   ? ? ?
            // across the whole surface with no seam.
            Stamp(pattern, glyph, 0, 0);
            Stamp(pattern, glyph, CellSize, CellSize);

            pattern.Apply(true);
            Directory.CreateDirectory(Path.GetFullPath(Path.GetDirectoryName(PatternPath)));
            File.WriteAllBytes(
                Path.Combine(Directory.GetParent(Application.dataPath).FullName, PatternPath),
                pattern.EncodeToPNG());
            Object.DestroyImmediate(pattern);

            AssetDatabase.ImportAsset(PatternPath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(PatternPath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            // Mipmaps are the whole point: they are what removes the popping.
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.BoxFilter;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();

            Debug.Log($"[UnknownPattern] Rebuilt {PatternSize}x{PatternSize} tiling '?' checkerboard.");
        }

        private static void Stamp(Texture2D target, float[,] glyph, int originX, int originY)
        {
            for (int y = 0; y < CellSize; y++)
            {
                for (int x = 0; x < CellSize; x++)
                {
                    float value = glyph[x, y];
                    if (value <= 0f)
                    {
                        continue;
                    }

                    target.SetPixel(originX + x, originY + y, new Color(value, value, value, value));
                }
            }
        }

        private static float[,] RasteriseQuestion(Texture2D atlas, TMP_Character character, int padding)
        {
            var rect = character.glyph.glyphRect;
            float width = rect.width + (padding * 2f);
            float height = rect.height + (padding * 2f);
            // Keep the glyph's proportions and leave a margin, otherwise neighbouring marks touch.
            float span = Mathf.Max(width, height) / 0.8f;
            float originX = rect.x - padding - ((span - width) * 0.5f);
            float originY = rect.y - padding - ((span - height) * 0.5f);

            float[,] tile = new float[CellSize, CellSize];
            for (int y = 0; y < CellSize; y++)
            {
                for (int x = 0; x < CellSize; x++)
                {
                    float sampleX = originX + ((x + 0.5f) / CellSize * span);
                    float sampleY = originY + ((y + 0.5f) / CellSize * span);

                    // The margin pushes the sample outside the glyph's own rect, where the atlas
                    // holds the neighbouring characters. Reading those put stray strokes next to
                    // every '?', so anything beyond this glyph's box is empty by definition.
                    bool insideGlyph =
                        sampleX >= rect.x - padding && sampleX <= rect.x + rect.width + padding &&
                        sampleY >= rect.y - padding && sampleY <= rect.y + rect.height + padding;
                    if (!insideGlyph)
                    {
                        continue;
                    }

                    float distance = atlas.GetPixelBilinear(sampleX / atlas.width, sampleY / atlas.height).a;
                    tile[x, y] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.49f, 0.53f, distance));
                }
            }

            return tile;
        }

        private static Texture2D ReadableCopy(Texture source)
        {
            RenderTexture temporary = RenderTexture.GetTemporary(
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
    }
}
