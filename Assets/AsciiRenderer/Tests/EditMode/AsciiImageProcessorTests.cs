using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AsciiRenderer.Tests
{
    public sealed class AsciiImageProcessorTests
    {
        private const string MaterialPath = "Assets/AsciiRenderer/Materials/AsciiB1.mat";
        private string testDirectory;

        [SetUp]
        public void SetUp()
        {
            testDirectory = Path.Combine(
                Path.GetTempPath(),
                "AsciiImageProcessorTests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(testDirectory))
                Directory.Delete(testDirectory, true);
        }

        [Test]
        public void ValidatePaths_RejectsMissingInput()
        {
            Assert.Throws<FileNotFoundException>(() =>
                Editor.AsciiImageProcessor.ValidatePaths(
                    Path.Combine(testDirectory, "not-present.png"),
                    Path.Combine(testDirectory, "output.png")));
        }

        [Test]
        public void ValidatePaths_RejectsOverwriteCaseInsensitively()
        {
            var input = WriteImage("Source.png", 4, 4);
            var differentlyCasedPath = input.ToUpperInvariant();

            Assert.Throws<InvalidOperationException>(() =>
                Editor.AsciiImageProcessor.ValidatePaths(input, differentlyCasedPath));
        }

        [TestCase("source.gif")]
        [TestCase("source.webp")]
        [TestCase("source")]
        public void ValidatePaths_RejectsUnsupportedInputExtension(string fileName)
        {
            var input = Path.Combine(testDirectory, fileName);
            File.WriteAllBytes(input, new byte[] { 1, 2, 3 });

            Assert.Throws<InvalidDataException>(() =>
                Editor.AsciiImageProcessor.ValidatePaths(
                    input,
                    Path.Combine(testDirectory, "output.png")));
        }

        [Test]
        public void ValidatePaths_CreatesOutputDirectory()
        {
            var input = WriteImage("source.png", 4, 4);
            var outputDirectory = Path.Combine(testDirectory, "nested", "output");

            Editor.AsciiImageProcessor.ValidatePaths(
                input,
                Path.Combine(outputDirectory, "result.png"));

            Assert.That(Directory.Exists(outputDirectory), Is.True);
        }

        [TestCase("output.jpg")]
        [TestCase("output.jpeg")]
        [TestCase("output")]
        public void ValidatePaths_RejectsNonPngOutput(string outputFileName)
        {
            var input = WriteImage("source.png", 4, 4);

            Assert.Throws<InvalidDataException>(() =>
                Editor.AsciiImageProcessor.ValidatePaths(
                    input,
                    Path.Combine(testDirectory, outputFileName)));
        }

        [Test]
        public void Process_WritesSameSizeNonuniformPng_WithoutMutatingTemplateOrActiveTarget()
        {
            var input = WriteImage("source.png", 16, 16);
            var output = Path.Combine(testDirectory, "created", "result.png");
            var template = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.That(template, Is.Not.Null);
            var serializedBefore = EditorJsonUtility.ToJson(template);
            var keywordsBefore = template.shaderKeywords.OrderBy(value => value).ToArray();
            var sentinel = new RenderTexture(4, 4, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Texture2D decoded = null;

            try
            {
                Assert.That(sentinel.Create(), Is.True);
                RenderTexture.active = sentinel;

                Editor.AsciiImageProcessor.Process(input, output, template);

                Assert.That(RenderTexture.active, Is.SameAs(sentinel));
                Assert.That(File.Exists(output), Is.True);
                decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                Assert.That(ImageConversion.LoadImage(decoded, File.ReadAllBytes(output)), Is.True);
                Assert.That((decoded.width, decoded.height), Is.EqualTo((16, 16)));

                var distinct = decoded.GetPixels32()
                    .Select(pixel => (pixel.r, pixel.g, pixel.b, pixel.a))
                    .Distinct()
                    .Count();
                Assert.That(distinct, Is.GreaterThan(1),
                    "The rendered PNG must bind and respond to the nonuniform source.");
                Assert.That(EditorJsonUtility.ToJson(template), Is.EqualTo(serializedBefore));
                Assert.That(template.shaderKeywords.OrderBy(value => value), Is.EqualTo(keywordsBefore));
                Assert.That(template.IsKeywordEnabled("_SOURCE_MAIN_TEX"), Is.False);
            }
            finally
            {
                RenderTexture.active = previous;
                if (decoded != null) UnityEngine.Object.DestroyImmediate(decoded);
                sentinel.Release();
                UnityEngine.Object.DestroyImmediate(sentinel);
            }
        }

        [Test]
        public void Process_MalformedImageRestoresActiveTargetAndWritesNothing()
        {
            var input = Path.Combine(testDirectory, "malformed.png");
            var output = Path.Combine(testDirectory, "output.png");
            File.WriteAllBytes(input, new byte[] { 0x89, 0x50, 0x4e, 0x47 });
            var template = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            var sentinel = new RenderTexture(4, 4, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            var previousSrgbWrite = GL.sRGBWrite;
            var expectedSrgbWrite = !previousSrgbWrite;

            try
            {
                Assert.That(sentinel.Create(), Is.True);
                RenderTexture.active = sentinel;
                GL.sRGBWrite = expectedSrgbWrite;

                Assert.Throws<InvalidDataException>(() =>
                    Editor.AsciiImageProcessor.Process(input, output, template));

                Assert.That(RenderTexture.active, Is.SameAs(sentinel));
                Assert.That(GL.sRGBWrite, Is.EqualTo(expectedSrgbWrite));
                Assert.That(File.Exists(output), Is.False);
            }
            finally
            {
                GL.sRGBWrite = previousSrgbWrite;
                RenderTexture.active = previous;
                sentinel.Release();
                UnityEngine.Object.DestroyImmediate(sentinel);
            }
        }

        [Test]
        public void Process_DifferentSameSizeSourcesProduceDifferentPixelBuffers()
        {
            var firstInput = WriteSolidImage("first.png", 16, 16, new Color(0.02f, 0.05f, 0.1f, 1f));
            var secondInput = WriteSolidImage("second.png", 16, 16, new Color(1f, 0.85f, 0.2f, 1f));
            var firstOutput = Path.Combine(testDirectory, "first-output.png");
            var secondOutput = Path.Combine(testDirectory, "second-output.png");
            var sharedTemplate = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            var template = CreateSourceSensitiveTemplate(sharedTemplate);

            try
            {
                Editor.AsciiImageProcessor.Process(firstInput, firstOutput, template);
                Editor.AsciiImageProcessor.Process(secondInput, secondOutput, template);

                Assert.That(ReadPixels(firstOutput), Is.Not.EqualTo(ReadPixels(secondOutput)));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(template);
            }
        }

        [Test]
        public void Process_ForcedLinearBranches_EncodeMatchingExpectedSrgbBytesAndRestoreState()
        {
            var originalColorSpace = PlayerSettings.colorSpace;
            var originalSrgbWrite = GL.sRGBWrite;
            var sharedTemplate = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.That(sharedTemplate, Is.Not.Null);
            var serializedBefore = EditorJsonUtility.ToJson(sharedTemplate);
            var keywordsBefore = sharedTemplate.shaderKeywords.OrderBy(value => value).ToArray();
            var whiteAtlas = CreateWhiteGlyphAtlas();
            var template = CreateSourceSensitiveTemplate(sharedTemplate);
            template.SetTexture("_GlyphAtlas", whiteAtlas);
            var expected = new Color32(64, 128, 191, 255);
            var input = WriteSolidImage("forced-color.png", 16, 16, expected);
            var srgbOutput = Path.Combine(testDirectory, "forced-srgb-output.png");
            var unormOutput = Path.Combine(testDirectory, "forced-unorm-output.png");

            try
            {
                PlayerSettings.colorSpace = ColorSpace.Linear;
                Assert.That(QualitySettings.activeColorSpace, Is.EqualTo(ColorSpace.Linear));

                GL.sRGBWrite = false;
                Editor.AsciiImageProcessor.Process(
                    input,
                    srgbOutput,
                    template,
                    Editor.AsciiImageProcessor.RenderTargetFormatMode.ForceSrgb);
                Assert.That(GL.sRGBWrite, Is.False, "Forced sRGB processing must restore GL.sRGBWrite.");

                GL.sRGBWrite = true;
                Editor.AsciiImageProcessor.Process(
                    input,
                    unormOutput,
                    template,
                    Editor.AsciiImageProcessor.RenderTargetFormatMode.ForceUnorm);
                Assert.That(GL.sRGBWrite, Is.True, "Forced UNorm processing must restore GL.sRGBWrite.");

                var srgbPixels = ReadPixels(srgbOutput);
                var unormPixels = ReadPixels(unormOutput);
                Assert.That(srgbPixels.Length, Is.EqualTo(16 * 16));
                Assert.That(unormPixels.Length, Is.EqualTo(srgbPixels.Length));
                for (var index = 0; index < srgbPixels.Length; index++)
                {
                    AssertRgbWithinOne(srgbPixels[index], expected, $"sRGB output pixel {index}");
                    AssertRgbWithinOne(unormPixels[index], expected, $"UNorm output pixel {index}");
                    AssertRgbWithinOne(unormPixels[index], srgbPixels[index], $"branch match pixel {index}");
                }

                Assert.That(EditorJsonUtility.ToJson(sharedTemplate), Is.EqualTo(serializedBefore));
                Assert.That(sharedTemplate.shaderKeywords.OrderBy(value => value), Is.EqualTo(keywordsBefore));
                Assert.That(sharedTemplate.IsKeywordEnabled("_SOURCE_MAIN_TEX"), Is.False);
            }
            finally
            {
                GL.sRGBWrite = originalSrgbWrite;
                PlayerSettings.colorSpace = originalColorSpace;
                UnityEngine.Object.DestroyImmediate(template);
                UnityEngine.Object.DestroyImmediate(whiteAtlas);
            }

            Assert.That(PlayerSettings.colorSpace, Is.EqualTo(originalColorSpace));
            Assert.That(QualitySettings.activeColorSpace, Is.EqualTo(originalColorSpace));
        }

        [Test]
        public void GetRequiredArgument_ReturnsValue()
        {
            var args = new[] { "Unity.exe", "-asciiInput", "source.jpg", "-asciiOutput", "result.png" };

            Assert.That(
                Editor.AsciiImageProcessor.GetRequiredArgument(args, "-asciiOutput"),
                Is.EqualTo("result.png"));
        }

        [TestCaseSource(nameof(InvalidArgumentCases))]
        public void GetRequiredArgument_RejectsMalformedArguments(string[] args, string name)
        {
            Assert.Throws<ArgumentException>(() =>
                Editor.AsciiImageProcessor.GetRequiredArgument(args, name));
        }

        private static object[] InvalidArgumentCases => new object[]
        {
            new object[] { Array.Empty<string>(), "-asciiInput" },
            new object[] { new[] { "-asciiInput" }, "-asciiInput" },
            new object[] { new[] { "-asciiInput", "   " }, "-asciiInput" },
            new object[] { new[] { "-asciiInput", "-asciiOutput", "result.png" }, "-asciiInput" },
            new object[] { new[] { "-asciiInput", "one.png", "-asciiInput", "two.png" }, "-asciiInput" }
        };

        private string WriteImage(string fileName, int width, int height)
        {
            var path = Path.Combine(testDirectory, fileName);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            try
            {
                var pixels = new Color[width * height];
                for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    pixels[y * width + x] = x < width / 2
                        ? new Color(0.05f, 0.2f + y / (float)height * 0.4f, 0.9f, 1f)
                        : new Color(0.95f, 0.15f, y / (float)height * 0.5f, 1f);
                }

                texture.SetPixels(pixels);
                texture.Apply(false, false);
                File.WriteAllBytes(path, texture.EncodeToPNG());
                return path;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private string WriteSolidImage(string fileName, int width, int height, Color color)
        {
            var path = Path.Combine(testDirectory, fileName);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            try
            {
                var pixels = Enumerable.Repeat(color, width * height).ToArray();
                texture.SetPixels(pixels);
                texture.Apply(false, false);
                File.WriteAllBytes(path, texture.EncodeToPNG());
                return path;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private string WriteSolidImage(string fileName, int width, int height, Color32 color)
        {
            var path = Path.Combine(testDirectory, fileName);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            try
            {
                var pixels = Enumerable.Repeat(color, width * height).ToArray();
                texture.SetPixels32(pixels);
                texture.Apply(false, false);
                File.WriteAllBytes(path, texture.EncodeToPNG());
                return path;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static Color32[] ReadPixels(string path)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            try
            {
                Assert.That(ImageConversion.LoadImage(texture, File.ReadAllBytes(path)), Is.True);
                return texture.GetPixels32();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static Texture2D CreateWhiteGlyphAtlas()
        {
            var atlas = new Texture2D(10, 1, TextureFormat.RGBA32, false, true)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            atlas.SetPixels32(Enumerable.Repeat(new Color32(255, 255, 255, 255), 10).ToArray());
            atlas.Apply(false, false);
            return atlas;
        }

        private static void AssertRgbWithinOne(Color32 actual, Color32 expected, string message)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(1), message + " red");
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(1), message + " green");
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(1), message + " blue");
            Assert.That(actual.a, Is.EqualTo(255), message + " alpha");
        }

        private static Material CreateSourceSensitiveTemplate(Material source)
        {
            Assert.That(source, Is.Not.Null);
            var template = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
            template.SetFloat("_Columns", 1f);
            template.SetFloat("_GlyphAspectRatio", 1f);
            template.SetFloat("_Gamma", 1f);
            template.SetFloat("_CharacterOffset", 9f);
            template.SetFloat("_ColorGain", 1f);
            template.SetFloat("_ColorLift", 0f);
            template.SetFloat("_PreserveSourceColor", 1f);
            return template;
        }
    }
}
