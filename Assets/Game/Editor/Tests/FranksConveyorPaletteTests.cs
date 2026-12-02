using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.EditorTests
{
    public sealed class FranksConveyorPaletteTests
    {
        private const int Stripe = 16;
        private static readonly int Mode = Shader.PropertyToID("_DFConveyorPaletteMode");

        [Test]
        public void ReadableTone_ConveyorModesKeepTheirDistinctInkAndReplaceWhiteLight()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null ||
                !SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat))
                Assert.Ignore("The palette shader needs a graphics device with floating-point readback.");

            var shader = Shader.Find("Hidden/DarkFantasy/ReadableTone");
            Assert.That(shader, Is.Not.Null);
            Assert.That(shader.isSupported, Is.True);
            var material = new Material(shader);
            var input = new Texture2D(Stripe * 4, Stripe, TextureFormat.RGBA32, false);
            var output = new Texture2D(input.width, input.height, TextureFormat.RGBAFloat, false, true);
            var target = RenderTexture.GetTemporary(input.width, input.height, 0,
                RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var previousTarget = RenderTexture.active;
            float previousMode = Shader.GetGlobalFloat(Mode);

            try
            {
                Color32[] swatches = { new Color32(10, 10, 10, 255), new Color32(63, 63, 63, 255),
                    new Color32(115, 78, 56, 255), new Color32(255, 255, 255, 255) };
                input.SetPixels32(Enumerable.Range(0, input.width * input.height)
                    .Select(i => swatches[i % input.width / Stripe]).ToArray());
                input.Apply();
                var baseline = Render(0);
                var olive = Render(1);
                var shadows = Render(2);
                var red = Render(3);
                var grain = Render(4);

                foreach (var look in new[] { olive, shadows, red, grain })
                {
                    Assert.That(look[0].r, Is.EqualTo(17 / 255f).Within(.008f));
                    Color light = look[Stripe * 3];
                    Assert.That(light.r, Is.EqualTo(1).Within(.008f));
                    Assert.That(light.g, Is.EqualTo(224 / 255f).Within(.008f));
                    Assert.That(light.b, Is.EqualTo(47 / 255f).Within(.008f));
                }
                Assert.That(Midtone(shadows).Average(c => c.g), Is.LessThan(Midtone(olive).Average(c => c.g) - .035f));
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
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(output);
                Object.DestroyImmediate(input);
                Object.DestroyImmediate(material);
            }

            Color[] Render(float mode)
            {
                using var commands = new CommandBuffer();
                commands.SetRenderTarget(target);
                commands.SetViewport(new Rect(0, 0, target.width, target.height));
                commands.SetGlobalFloat(Mode, mode);
                var properties = new MaterialPropertyBlock();
                properties.SetTexture("_BlitTexture", input);
                properties.SetVector("_BlitScaleBias", new Vector4(1, 1, 0, 0));
                commands.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1, properties);
                Graphics.ExecuteCommandBuffer(commands);
                RenderTexture.active = target;
                output.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                return output.GetPixels().Select(color => color.gamma).ToArray();
            }
        }

        private static Color[] Midtone(Color[] pixels) => ReadStripe(pixels, 1);
        private static Color[] WarmStripe(Color[] pixels) => ReadStripe(pixels, 2);

        private static Color[] ReadStripe(Color[] pixels, int stripe)
            => pixels.Where((_, index) => index % (Stripe * 4) / Stripe == stripe).ToArray();

        private static float Spread(Color[] pixels)
            => pixels.Max(c => c.g) - pixels.Min(c => c.g);
    }
}
