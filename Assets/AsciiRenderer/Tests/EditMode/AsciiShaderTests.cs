using NUnit.Framework;
using UnityEngine;

namespace AsciiRenderer.Tests
{
    public sealed class AsciiShaderTests
    {
        [Test]
        public void Shader_ExposesRequiredProperties()
        {
            var shader = Shader.Find("Hidden/AsciiRenderer/Glyph");
            Assert.That(shader, Is.Not.Null);
            Assert.That(shader.isSupported, Is.True);

            var material = new Material(shader);
            try
            {
                foreach (var property in new[]
                {
                    "_MainTex", "_GlyphAtlas", "_EffectEnabled", "_Columns", "_GlyphAspectRatio", "_Gamma",
                    "_LumaExposure", "_CharacterOffset", "_MinimumGlyphIndex", "_LocalContrastStrength",
                    "_ColorGain", "_ColorLift", "_BackgroundColor",
                    "_PreserveSourceColor", "_GlyphColor"
                })
                {
                    Assert.That(material.HasProperty(property), Is.True, property);
                }

                Assert.That(
                    material.shader.keywordSpace.FindKeyword("_ASCII_LOCAL_CONTRAST").isValid,
                    Is.True,
                    "_ASCII_LOCAL_CONTRAST");
            }
            finally
            {
                Object.DestroyImmediate(material);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GraphicsBlit_MainTexBypass_PreservesBindingAndOrientation(bool zeroStyleStrength)
        {
            var shader = Shader.Find("Hidden/AsciiRenderer/Glyph");
            Assert.That(shader, Is.Not.Null);
            Assert.That(shader.isSupported, Is.True);

            var expected = new[]
            {
                new Color(1f, 0f, 0f, 1f),
                new Color(0f, 1f, 0f, 1f),
                new Color(0f, 0f, 1f, 1f),
                new Color(1f, 1f, 0f, 1f),
                new Color(1f, 0f, 1f, 1f),
                new Color(0f, 1f, 1f, 1f)
            };

            var source = new Texture2D(3, 2, TextureFormat.RGBA32, false, true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var target = new RenderTexture(3, 2, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var readback = new Texture2D(3, 2, TextureFormat.RGBA32, false, true);
            var material = new Material(shader);
            var previous = RenderTexture.active;

            try
            {
                source.SetPixels(expected);
                source.Apply(false, false);
                Assert.That(target.Create(), Is.True);

                material.EnableKeyword("_SOURCE_MAIN_TEX");
                material.SetFloat("_EffectEnabled", zeroStyleStrength ? 1f : 0f);
                material.SetFloat("_StyleStrength", zeroStyleStrength ? 0f : 1f);
                Graphics.Blit(source, target, material);

                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0f, 0f, 3f, 2f), 0, 0, false);
                readback.Apply(false, false);

                for (var index = 0; index < expected.Length; index++)
                {
                    var actual = readback.GetPixel(index % 3, index / 3);
                    Assert.That(actual.r, Is.EqualTo(expected[index].r).Within(0.02f), $"red at pixel {index}");
                    Assert.That(actual.g, Is.EqualTo(expected[index].g).Within(0.02f), $"green at pixel {index}");
                    Assert.That(actual.b, Is.EqualTo(expected[index].b).Within(0.02f), $"blue at pixel {index}");
                    Assert.That(actual.a, Is.EqualTo(1f).Within(0.02f), $"alpha at pixel {index}");
                }
            }
            finally
            {
                RenderTexture.active = previous;
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(readback);
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(source);
            }
        }

        [Test]
        public void GraphicsBlit_EnabledPath_UsesImageDimensionsForExactColumnGrid()
        {
            const int size = 128;
            var shader = Shader.Find("Hidden/AsciiRenderer/Glyph");
            Assert.That(shader, Is.Not.Null);

            var source = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var atlas = new Texture2D(40, 2, TextureFormat.RGBA32, false, true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var target = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);
            var readback = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            var material = new Material(shader);
            var previous = RenderTexture.active;

            try
            {
                var sourcePixels = new Color32[size * size];
                for (var index = 0; index < sourcePixels.Length; index++)
                    sourcePixels[index] = new Color32(255, 255, 255, 255);
                source.SetPixels32(sourcePixels);
                source.Apply(false, false);

                var atlasPixels = new Color32[80];
                for (var y = 0; y < 2; y++)
                for (var tile = 0; tile < 10; tile++)
                for (var x = 0; x < 4; x++)
                    atlasPixels[y * 40 + tile * 4 + x] = x < 2
                        ? new Color32(255, 255, 255, 255)
                        : new Color32(0, 0, 0, 0);
                atlas.SetPixels32(atlasPixels);
                atlas.Apply(false, false);

                Assert.That(target.Create(), Is.True);
                material.EnableKeyword("_SOURCE_MAIN_TEX");
                material.DisableKeyword("_ASCII_LOCAL_CONTRAST");
                material.SetTexture("_GlyphAtlas", atlas);
                material.SetFloat("_EffectEnabled", 1f);
                material.SetFloat("_Columns", 4f);
                material.SetFloat("_GlyphAspectRatio", 1f);
                material.SetFloat("_Gamma", 1f);
                material.SetFloat("_LumaExposure", 1f);
                material.SetFloat("_CharacterOffset", 0f);
                material.SetFloat("_MinimumGlyphIndex", 0f);
                material.SetFloat("_LocalContrastStrength", 0f);
                material.SetFloat("_PreserveSourceColor", 0f);
                material.SetColor("_GlyphColor", Color.white);
                material.SetColor("_BackgroundColor", Color.black);

                Graphics.Blit(source, target, material);
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0f, 0f, size, size), 0, 0, false);
                readback.Apply(false, false);

                for (var cell = 0; cell < 4; cell++)
                {
                    var left = readback.GetPixel(cell * 32 + 8, 64).r;
                    var right = readback.GetPixel(cell * 32 + 24, 64).r;
                    Assert.That(left, Is.GreaterThan(0.9f), $"cell {cell} left half");
                    Assert.That(right, Is.LessThan(0.1f), $"cell {cell} right half");
                }
            }
            finally
            {
                RenderTexture.active = previous;
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(readback);
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(source);
            }
        }
    }
}
