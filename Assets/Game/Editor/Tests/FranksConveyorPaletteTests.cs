using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.EditorTests
{
    public sealed class FranksConveyorPaletteTests
    {
        private const int Stripe = 16;
        private const int Stripes = 6;
        private static readonly int Mode = Shader.PropertyToID("_DFConveyorPaletteMode");

        [Test]
        public void ReadableTone_ConceptPaletteKeepsLightsDistinctAndSoftensTheDistantSkyTransition()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null ||
                !SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat))
                Assert.Ignore("The palette shader needs a graphics device with floating-point readback.");

            var shader = Shader.Find("Hidden/DarkFantasy/ReadableTone");
            Assert.That(shader, Is.Not.Null);
            Assert.That(shader.isSupported, Is.True);
            var material = new Material(shader);
            var input = new Texture2D(Stripe * Stripes, Stripe, TextureFormat.RGBA32, false);
            var output = new Texture2D(input.width, input.height, TextureFormat.RGBAFloat, false, true);
            var target = RenderTexture.GetTemporary(input.width, input.height, 0,
                RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var depth = RenderTexture.GetTemporary(input.width, input.height, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var previousTarget = RenderTexture.active;
            float previousMode = Shader.GetGlobalFloat(Mode);
            Vector4 previousTime = Shader.GetGlobalVector("_Time");
            Texture previousDepth = Shader.GetGlobalTexture("_CameraDepthTexture");
            Vector4 previousScreenSize = Shader.GetGlobalVector("_ScreenSize");
            Matrix4x4 previousInverseViewProjection = Shader.GetGlobalMatrix("unity_MatrixInvVP");
            Vector4 previousCamera = Shader.GetGlobalVector("_WorldSpaceCameraPos");
            Vector4 previousFog = Shader.GetGlobalVector("_DFWorldFogParams");
            float previousExterior = Shader.GetGlobalFloat("_DFWorldFogExterior");

            try
            {
                Color32[] swatches = { new Color32(10, 10, 10, 255), new Color32(63, 63, 63, 255),
                    new Color32(115, 78, 56, 255), new Color32(232, 185, 37, 255), new Color32(255, 255, 255, 255) };
                var oliveStart = new Color32(73, 73, 52, 255);
                var redEnd = new Color32(150, 53, 38, 255);
                input.SetPixels32(Enumerable.Range(0, input.width * input.height).Select(i =>
                {
                    int column = i % input.width;
                    int stripe = column / Stripe;
                    return stripe < swatches.Length
                        ? swatches[stripe]
                        : (Color32)Color.Lerp(oliveStart, redEnd, (column % Stripe) / (Stripe - 1f));
                }).ToArray());
                input.Apply();
                var baseline = Render(0);
                var olive = Render(1);
                var concept = Render(2);
                var red = Render(3);
                var grain = Render(4);

                foreach (var look in new[] { olive, red, grain })
                {
                    Assert.That(look[0].r, Is.EqualTo(17 / 255f).Within(.008f));
                    Color light = look[Stripe * 4 + 2];
                    Assert.That(light.r, Is.EqualTo(1).Within(.008f));
                    Assert.That(light.g, Is.EqualTo(224 / 255f).Within(.008f));
                    Assert.That(light.b, Is.EqualTo(47 / 255f).Within(.008f));
                }
                Color shadow = concept[2];
                Assert.That(shadow.r, Is.EqualTo(11 / 255f).Within(.008f));
                Color lamplight = concept[Stripe * 3 + 2];
                Assert.That(lamplight.r, Is.GreaterThan(.74f));
                Assert.That(lamplight.g, Is.GreaterThan(.63f));
                Assert.That(lamplight.b, Is.GreaterThan(.51f));
                Assert.That(lamplight.r - lamplight.b, Is.InRange(.12f, .31f));
                Color chalk = concept[Stripe * 4 + 2];
                Assert.That(chalk.b, Is.GreaterThan(.73f));
                Assert.That(chalk.r, Is.GreaterThan(chalk.b));
                Assert.That(chalk.b - lamplight.b, Is.GreaterThan(.10f));
                Color sky = Render(2, sky: true)[Stripe * 4 + 2];
                Assert.That(sky.b - sky.r, Is.GreaterThan(.036f));
                Assert.That(sky.g, Is.InRange(.21f, .28f));
                Assert.That(Midtone(concept).Average(c => c.g), Is.InRange(.17f, .29f));
                Assert.That(WarmStripe(concept).Average(c => c.r - c.g), Is.GreaterThan(.025f));
                var transition = ReadStripe(concept, 5).Select((color, index) => (color, column: index % Stripe))
                    .GroupBy(sample => sample.column).Select(column => column.Average(sample => sample.color.r - sample.color.g))
                    .ToArray();
                Assert.That(transition[^1] - transition[0], Is.GreaterThan(.11f));
                Assert.That(transition.Zip(transition.Skip(1), (a, b) => Mathf.Abs(a - b)).Max(), Is.LessThan(.044f));

                CollectionAssert.AreEqual(concept, Render(2, time: .17f), "The world pass should be free of temporal grain.");
                CollectionAssert.AreEqual(concept, Render(2, exterior: true), "Nearby exterior geometry keeps its grade.");
                var distant = Render(2, exterior: true, depthOffset: 150);
                var indoor = Render(2, depthOffset: 150);
                CollectionAssert.AreEqual(indoor, Render(2, depthOffset: 150, time: .17f));
                Assert.That(Midtone(distant).Average(c => Mathf.Abs(c.g - c.b)),
                    Is.LessThan(Midtone(indoor).Average(c => Mathf.Abs(c.g - c.b)) * .7f));
                Assert.That(distant[Stripe * 3 + 2].r, Is.EqualTo(indoor[Stripe * 3 + 2].r).Within(.015f));
                Assert.That(WarmStripe(red).Count(c => c.r > c.g + .04f),
                    Is.GreaterThan(WarmStripe(olive).Count(c => c.r > c.g + .04f) + 24));
                Assert.That(Spread(Midtone(grain)), Is.GreaterThan(Spread(Midtone(olive)) * 1.8f));
                CollectionAssert.AreEqual(grain, Render(4), "Grain should stay fixed across frames.");
                CollectionAssert.AreEqual(baseline, Render(0), "Turning the experiment off restores the fallback pass.");
            }
            finally
            {
                RenderTexture.active = previousTarget;
                Shader.SetGlobalFloat(Mode, previousMode);
                Shader.SetGlobalVector("_Time", previousTime);
                Shader.SetGlobalTexture("_CameraDepthTexture", previousDepth);
                Shader.SetGlobalVector("_ScreenSize", previousScreenSize);
                Shader.SetGlobalMatrix("unity_MatrixInvVP", previousInverseViewProjection);
                Shader.SetGlobalVector("_WorldSpaceCameraPos", previousCamera);
                Shader.SetGlobalVector("_DFWorldFogParams", previousFog);
                Shader.SetGlobalFloat("_DFWorldFogExterior", previousExterior);
                RenderTexture.ReleaseTemporary(depth);
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(output);
                Object.DestroyImmediate(input);
                Object.DestroyImmediate(material);
            }

            Color[] Render(float mode, float time = 0, bool sky = false, bool exterior = false, float depthOffset = 0)
            {
                // URP loads depth by pixel coordinates, so fill the full-size attachment.
                Texture2D depthValue = sky
                    ? (SystemInfo.usesReversedZBuffer ? Texture2D.blackTexture : Texture2D.whiteTexture)
                    : Texture2D.grayTexture;
                Graphics.Blit(depthValue, depth);
                using var commands = new CommandBuffer();
                commands.SetRenderTarget(target);
                commands.SetViewport(new Rect(0, 0, target.width, target.height));
                commands.SetGlobalFloat(Mode, mode);
                commands.SetGlobalVector("_Time", new Vector4(time / 20, time, time * 2, time * 3));
                var properties = new MaterialPropertyBlock();
                properties.SetTexture("_BlitTexture", input);
                commands.SetGlobalTexture("_CameraDepthTexture", depth);
                commands.SetGlobalVector("_ScreenSize", new Vector4(depth.width, depth.height, 1f / depth.width, 1f / depth.height));
                commands.SetGlobalVector("_WorldSpaceCameraPos", Vector4.zero);
                commands.SetGlobalVector("_DFWorldFogParams", new Vector4(.68f, 18, 125, .6f));
                commands.SetGlobalFloat("_DFWorldFogExterior", exterior ? 1 : 0);
                commands.SetGlobalMatrix("unity_MatrixInvVP",
                    Matrix4x4.TRS(new Vector3(0, 0, depthOffset), Quaternion.identity, Vector3.one * 8f));
                properties.SetVector("_BlitScaleBias", new Vector4(1, 1, 0, 0));
                commands.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1, properties);
                Graphics.ExecuteCommandBuffer(commands);
                RenderTexture.active = target;
                output.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                return output.GetPixels().Select(color => color.gamma).ToArray();
            }
        }

        [Test]
        public void PixelPresent_ConceptGrainAnimatesAtDisplayResolution()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null ||
                !SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat))
                Assert.Ignore("The presentation shader needs a graphics device with floating-point readback.");

            const int sourceSize = 4;
            const int outputSize = 32;
            var shader = Shader.Find("Hidden/DarkFantasy/PixelPresent");
            Assert.That(shader, Is.Not.Null);
            Assert.That(shader.isSupported, Is.True);
            var material = new Material(shader);
            var input = new Texture2D(sourceSize, sourceSize, TextureFormat.RGBA32, false, true);
            var output = new Texture2D(outputSize, outputSize, TextureFormat.RGBAFloat, false, true);
            var target = RenderTexture.GetTemporary(outputSize, outputSize, 0,
                RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var previousTarget = RenderTexture.active;
            Vector4 previousTime = Shader.GetGlobalVector("_Time");

            try
            {
                input.SetPixels(Enumerable.Repeat(new Color(.045f, .048f, .039f), sourceSize * sourceSize).ToArray());
                input.Apply();
                var clean = Render(0, 0);
                var grain = Render(.028f, 0);
                var later = Render(.028f, .17f);
                int blockStart = 9 * outputSize + 9;
                var displayRowWithinOneWorldPixel = grain.Skip(blockStart).Take(6).ToArray();
                Assert.That(clean.Skip(blockStart).Take(6).Distinct().Count(), Is.EqualTo(1));
                Assert.That(Spread(displayRowWithinOneWorldPixel), Is.InRange(.006f, .031f));
                Assert.That(grain.Zip(later, (a, b) => Mathf.Abs(a.g - b.g)).Average(), Is.InRange(.004f, .022f));
                CollectionAssert.AreEqual(clean, Render(0, .17f));
            }
            finally
            {
                RenderTexture.active = previousTarget;
                Shader.SetGlobalVector("_Time", previousTime);
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(output);
                Object.DestroyImmediate(input);
                Object.DestroyImmediate(material);
            }

            Color[] Render(float amount, float time)
            {
                material.SetFloat("_ConveyorScreenGrain", amount);
                using var commands = new CommandBuffer();
                commands.SetGlobalVector("_Time", new Vector4(time / 20, time, time * 2, time * 3));
                commands.Blit(input, target, material);
                Graphics.ExecuteCommandBuffer(commands);
                RenderTexture.active = target;
                output.ReadPixels(new Rect(0, 0, outputSize, outputSize), 0, 0);
                return output.GetPixels().Select(color => color.gamma).ToArray();
            }
        }

        private static Color[] Midtone(Color[] pixels) => ReadStripe(pixels, 1);
        private static Color[] WarmStripe(Color[] pixels) => ReadStripe(pixels, 2);

        private static Color[] ReadStripe(Color[] pixels, int stripe)
            => pixels.Where((_, index) => index % (Stripe * Stripes) / Stripe == stripe).ToArray();

        private static float Spread(Color[] pixels)
            => pixels.Max(c => c.g) - pixels.Min(c => c.g);
    }
}
