using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

[assembly: InternalsVisibleTo("AsciiRenderer.Tests")]

namespace AsciiRenderer.Editor
{
    public static class AsciiImageProcessor
    {
        internal enum RenderTargetFormatMode
        {
            Automatic,
            ForceSrgb,
            ForceUnorm
        }

        private const string MaterialPath = "Assets/AsciiRenderer/Materials/AsciiB1.mat";
        private const string MainTextureKeyword = "_SOURCE_MAIN_TEX";

        public static void ValidatePaths(string inputPath, string outputPath)
        {
            var input = GetFullPath(inputPath, nameof(inputPath));
            var output = GetFullPath(outputPath, nameof(outputPath));
            if (!File.Exists(input))
                throw new FileNotFoundException("ASCII input image was not found.", input);
            if (string.Equals(input, output, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Output must not overwrite the input image.");

            var extension = Path.GetExtension(input);
            if (!extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
                && !extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                && !extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Input must be PNG, JPG, or JPEG.");

            if (!Path.GetExtension(output).Equals(".png", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Output must be PNG.");

            var outputDirectory = Path.GetDirectoryName(output);
            if (string.IsNullOrEmpty(outputDirectory))
                throw new InvalidOperationException("Could not resolve the ASCII output directory.");
            Directory.CreateDirectory(outputDirectory);
        }

        public static void Process(string inputPath, string outputPath, Material materialTemplate)
        {
            Process(inputPath, outputPath, materialTemplate, RenderTargetFormatMode.Automatic);
        }

        internal static void Process(
            string inputPath,
            string outputPath,
            Material materialTemplate,
            RenderTargetFormatMode formatMode)
        {
            ValidatePaths(inputPath, outputPath);
            if (materialTemplate == null
                || materialTemplate.shader == null
                || !materialTemplate.shader.isSupported)
                throw new InvalidOperationException(
                    "ASCII material is missing or unsupported by this graphics API.");

            var input = GetFullPath(inputPath, nameof(inputPath));
            var output = GetFullPath(outputPath, nameof(outputPath));
            Texture2D source = null;
            Texture2D readback = null;
            RenderTexture target = null;
            Material workingMaterial = null;
            var previousActive = RenderTexture.active;
            var previousSrgbWrite = GL.sRGBWrite;

            try
            {
                source = new Texture2D(2, 2, TextureFormat.RGBA32, false, false)
                {
                    name = "ASCII processor source",
                    hideFlags = HideFlags.HideAndDontSave
                };
                if (!ImageConversion.LoadImage(source, File.ReadAllBytes(input), false))
                    throw new InvalidDataException($"Could not decode image: {input}");

                workingMaterial = new Material(materialTemplate)
                {
                    name = materialTemplate.name + " (ASCII processor temporary)",
                    hideFlags = HideFlags.HideAndDontSave
                };
                workingMaterial.EnableKeyword(MainTextureKeyword);
                workingMaterial.SetFloat("_EffectEnabled", 1f);

                var isLinearColorSpace = QualitySettings.activeColorSpace == ColorSpace.Linear;
                var useSrgbTarget = SelectSrgbTarget(formatMode, isLinearColorSpace);
                var targetFormat = useSrgbTarget
                    ? GraphicsFormat.R8G8B8A8_SRGB
                    : GraphicsFormat.R8G8B8A8_UNorm;
                var descriptor = new RenderTextureDescriptor(source.width, source.height)
                {
                    graphicsFormat = targetFormat,
                    depthBufferBits = 0,
                    msaaSamples = 1,
                    useMipMap = false,
                    autoGenerateMips = false
                };

                target = RenderTexture.GetTemporary(descriptor);
                target.name = "ASCII processor target";
                GL.sRGBWrite = isLinearColorSpace && useSrgbTarget;
                Graphics.Blit(source, target, workingMaterial);

                RenderTexture.active = target;
                readback = new Texture2D(
                    source.width,
                    source.height,
                    TextureFormat.RGBA32,
                    false,
                    !useSrgbTarget)
                {
                    name = "ASCII processor readback",
                    hideFlags = HideFlags.HideAndDontSave
                };
                readback.ReadPixels(new Rect(0f, 0f, source.width, source.height), 0, 0, false);
                readback.Apply(false, false);

                if (isLinearColorSpace && !useSrgbTarget)
                    ConvertLinearPixelsToGamma(readback);

                File.WriteAllBytes(output, readback.EncodeToPNG());
            }
            finally
            {
                GL.sRGBWrite = previousSrgbWrite;
                RenderTexture.active = previousActive;
                if (target != null) RenderTexture.ReleaseTemporary(target);
                if (workingMaterial != null) UnityEngine.Object.DestroyImmediate(workingMaterial);
                if (readback != null) UnityEngine.Object.DestroyImmediate(readback);
                if (source != null) UnityEngine.Object.DestroyImmediate(source);
            }
        }

        [MenuItem("Tools/ASCII Renderer/Process Image with B1")]
        public static void ProcessFromDialog()
        {
            var input = EditorUtility.OpenFilePanel("ASCII input", "", "png,jpg,jpeg");
            if (string.IsNullOrWhiteSpace(input)) return;

            var output = EditorUtility.SaveFilePanel(
                "ASCII output",
                Path.GetDirectoryName(input),
                Path.GetFileNameWithoutExtension(input) + "-ascii",
                "png");
            if (string.IsNullOrWhiteSpace(output)) return;

            Process(input, output, AssetDatabase.LoadAssetAtPath<Material>(MaterialPath));
            Debug.Log($"ASCII image written to: {output}");
        }

        public static void ProcessFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            var input = GetRequiredArgument(args, "-asciiInput");
            var output = GetRequiredArgument(args, "-asciiOutput");
            Process(input, output, AssetDatabase.LoadAssetAtPath<Material>(MaterialPath));
            Debug.Log($"ASCII image written to: {Path.GetFullPath(output)}");
        }

        public static string GetRequiredArgument(string[] args, string name)
        {
            if (args == null) throw new ArgumentNullException(nameof(args));
            if (string.IsNullOrWhiteSpace(name) || !name.StartsWith("-", StringComparison.Ordinal))
                throw new ArgumentException("Command-line argument name must start with '-'.", nameof(name));

            var matches = new List<int>();
            for (var index = 0; index < args.Length; index++)
                if (string.Equals(args[index], name, StringComparison.Ordinal))
                    matches.Add(index);

            if (matches.Count == 0)
                throw new ArgumentException($"Missing command-line argument {name}.", nameof(args));
            if (matches.Count > 1)
                throw new ArgumentException($"Command-line argument {name} was specified more than once.", nameof(args));

            var valueIndex = matches[0] + 1;
            if (valueIndex >= args.Length
                || string.IsNullOrWhiteSpace(args[valueIndex])
                || args[valueIndex].StartsWith("-", StringComparison.Ordinal))
                throw new ArgumentException($"Command-line argument {name} requires a value.", nameof(args));
            return args[valueIndex];
        }

        private static string GetFullPath(string path, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Image path must not be empty.", parameterName);
            return Path.GetFullPath(path);
        }

        private static void ConvertLinearPixelsToGamma(Texture2D texture)
        {
            var pixels = texture.GetPixels();
            for (var index = 0; index < pixels.Length; index++)
            {
                pixels[index].r = Mathf.LinearToGammaSpace(pixels[index].r);
                pixels[index].g = Mathf.LinearToGammaSpace(pixels[index].g);
                pixels[index].b = Mathf.LinearToGammaSpace(pixels[index].b);
            }

            texture.SetPixels(pixels);
            texture.Apply(false, false);
        }

        private static bool SelectSrgbTarget(
            RenderTargetFormatMode formatMode,
            bool isLinearColorSpace)
        {
            var srgbSupported = SystemInfo.IsFormatSupported(
                GraphicsFormat.R8G8B8A8_SRGB,
                GraphicsFormatUsage.Render);
            switch (formatMode)
            {
                case RenderTargetFormatMode.Automatic:
                    return isLinearColorSpace && srgbSupported;
                case RenderTargetFormatMode.ForceSrgb:
                    if (!isLinearColorSpace)
                        throw new InvalidOperationException(
                            "The forced sRGB target branch requires Linear color space.");
                    if (!srgbSupported)
                        throw new NotSupportedException(
                            "This graphics API cannot render to R8G8B8A8_SRGB.");
                    return true;
                case RenderTargetFormatMode.ForceUnorm:
                    return false;
                default:
                    throw new ArgumentOutOfRangeException(nameof(formatMode), formatMode, null);
            }
        }
    }
}
