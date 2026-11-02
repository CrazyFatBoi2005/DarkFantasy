using System.IO;
using System.Reflection;
using AsciiRenderer;
using DarkFantasy.Feedback;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTests
{
    public sealed class HeadImpactFeedbackTests
    {
        private static void Set(object target, string name, object value) => target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private static void RenderBoundary(AsciiRuntimeController controller, string method, Camera camera) =>
            typeof(AsciiRuntimeController).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(controller, new object[] { default(ScriptableRenderContext), camera });

        [Test]
        public void EnvelopeStartsImmediatelyFadesMonotonicallyAndReachesExactZero()
        {
            Assert.That(HeadImpactFeedback.Envelope(0f, 2f), Is.EqualTo(1f));
            float previous = 1f;
            for (int i = 1; i <= 20; i++)
            {
                float intensity = HeadImpactFeedback.Envelope(i * .1f, 2f);
                Assert.That(intensity, Is.InRange(0f, previous));
                previous = intensity;
            }
            Assert.That(previous, Is.Zero);
            Assert.That(HeadImpactFeedback.Envelope(-1f, 2f), Is.Zero);
            Assert.That(HeadImpactFeedback.Envelope(0f, 0f), Is.Zero);
        }

        [Test]
        public void NpcDisabledAndOffscreenCamerasDoNotQualifyAsLocalView()
        {
            var player = new GameObject("Feedback local view");
            RenderTexture offscreen = null;
            try
            {
                Assert.That(HeadImpactFeedback.IsLocalView(player, out _), Is.False);
                var cameraObject = new GameObject("Eye", typeof(Camera));
                cameraObject.transform.SetParent(player.transform);
                Camera camera = cameraObject.GetComponent<Camera>();
                Assert.That(HeadImpactFeedback.IsLocalView(player, out Camera selected), Is.True);
                Assert.That(selected, Is.SameAs(camera));
                camera.enabled = false;
                Assert.That(HeadImpactFeedback.IsLocalView(player, out _), Is.False);
                camera.enabled = true;
                offscreen = new RenderTexture(8, 8, 0);
                camera.targetTexture = offscreen;
                Assert.That(HeadImpactFeedback.IsLocalView(player, out _), Is.False);
                camera.targetTexture = null;
                player.SetActive(false);
                Assert.That(HeadImpactFeedback.PlayForLocalPlayer(player), Is.False);
                Assert.That(player.GetComponent<HeadImpactFeedback>(), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(player);
                if (offscreen != null) Object.DestroyImmediate(offscreen);
            }
        }

        [Test]
        public void RingingObeysListenerSettingsAndDisableClearsEffect()
        {
            var player = new GameObject("Feedback audio lifecycle");
            float previousVolume = AudioListener.volume;
            bool previousPause = AudioListener.pause;
            try
            {
                var cameraObject = new GameObject("Eye", typeof(Camera));
                cameraObject.transform.SetParent(player.transform);
                AudioListener.volume = .37f;
                AudioListener.pause = true;
                Assert.That(HeadImpactFeedback.PlayForLocalPlayer(player), Is.True);
                var effect = player.GetComponent<HeadImpactFeedback>();
                var source = player.GetComponent<AudioSource>();
                Assert.That(effect.IsPlaying, Is.True);
                Assert.That(effect.VisualIntensity, Is.EqualTo(1f));
                Assert.That(source.clip, Is.Not.Null);
                Assert.That(source.spatialBlend, Is.Zero);
                Assert.That(source.volume, Is.InRange(0f, .1f));
                Assert.That(source.ignoreListenerVolume, Is.False);
                Assert.That(source.ignoreListenerPause, Is.False);
                Assert.That(AudioListener.volume, Is.EqualTo(.37f));
                Assert.That(AudioListener.pause, Is.True);
                effect.enabled = false;
                // A non-ExecuteAlways behaviour does not receive editor-mode lifecycle events.
                // Exercise the same callback Unity invokes on disable during gameplay.
                typeof(HeadImpactFeedback).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(effect, null);
                Assert.That(effect.IsPlaying, Is.False);
                Assert.That(effect.VisualIntensity, Is.Zero);
                Assert.That(source.volume, Is.Zero);
                Assert.That(source.isPlaying, Is.False);
                Assert.That(AudioListener.volume, Is.EqualTo(.37f));
                Assert.That(AudioListener.pause, Is.True);
            }
            finally
            {
                var effect = player.GetComponent<HeadImpactFeedback>();
                if (effect != null)
                    typeof(HeadImpactFeedback).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(effect, null);
                Object.DestroyImmediate(player);
                AudioListener.volume = previousVolume;
                AudioListener.pause = previousPause;
            }
        }

        [Test]
        public void MaterialEffectIsScopedToTargetCameraAndCleanupRestoresZero()
        {
            var root = new GameObject("Feedback material scope");
            var target = new GameObject("Affected eye", typeof(Camera));
            var observer = new GameObject("Observer", typeof(Camera));
            var feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
            var template = new Material(Shader.Find("Hidden/AsciiRenderer/Glyph"));
            var atlas = new Texture2D(2, 2);
            try
            {
                var controller = root.AddComponent<AsciiRuntimeController>();
                Set(controller, "rendererFeature", feature);
                Set(controller, "materialTemplate", template);
                Set(controller, "glyphAtlas", atlas);
                Assert.That(controller.Apply(), Is.True);
                Camera eye = target.GetComponent<Camera>();
                Camera other = observer.GetComponent<Camera>();
                controller.SetHeadImpact(eye, 1f, .25f);
                RenderBoundary(controller, "BeginCameraRendering", eye);
                Assert.That(controller.Material.GetVector("_HeadImpact").x, Is.EqualTo(1f));
                RenderBoundary(controller, "BeginCameraRendering", other);
                Assert.That(controller.Material.GetVector("_HeadImpact"), Is.EqualTo(Vector4.zero));
                RenderBoundary(controller, "BeginCameraRendering", eye);
                RenderBoundary(controller, "EndCameraRendering", eye);
                Assert.That(controller.Material.GetVector("_HeadImpact"), Is.EqualTo(Vector4.zero));
                Assert.That(template.GetVector("_HeadImpact"), Is.EqualTo(Vector4.zero));
                controller.ClearHeadImpact(other);
                RenderBoundary(controller, "BeginCameraRendering", eye);
                Assert.That(controller.Material.GetVector("_HeadImpact").x, Is.EqualTo(1f));
                controller.ClearHeadImpact(eye);
                RenderBoundary(controller, "BeginCameraRendering", eye);
                Assert.That(controller.Material.GetVector("_HeadImpact"), Is.EqualTo(Vector4.zero));
                controller.enabled = false;
                controller.SetHeadImpact(eye, 1f, 0f);
                controller.enabled = true;
                RenderBoundary(controller, "BeginCameraRendering", eye);
                Assert.That(controller.Material.GetVector("_HeadImpact"), Is.EqualTo(Vector4.zero));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(observer);
                Object.DestroyImmediate(feature);
                Object.DestroyImmediate(template);
                Object.DestroyImmediate(atlas);
            }
        }

        [Test]
        public void GpuGlitchChangesImageAndRestoresExactNormalOutput()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Requires Metal GPU test run.");
            var template = AssetDatabase.LoadAssetAtPath<Material>("Assets/AsciiRenderer/Materials/AsciiB1.mat");
            Assert.That(template, Is.Not.Null);
            var material = new Material(template);
            var input = new Texture2D(640, 360, TextureFormat.RGB24, false, true);
            var readback = new Texture2D(640, 360, TextureFormat.RGB24, false, true);
            var target = new RenderTexture(640, 360, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            try
            {
                // Edges, chroma and tonal gradients reveal both horizontal tears and flicker.
                for (int y = 0; y < input.height; y++)
                    for (int x = 0; x < input.width; x++)
                    {
                        float stripe = ((x / 35 + y / 45) % 2) == 0 ? .2f : .85f;
                        input.SetPixel(x, y, new Color(stripe, x / 640f, y / 360f));
                    }
                input.Apply();
                target.Create();
                material.EnableKeyword("_SOURCE_MAIN_TEX");
                material.SetFloat("_EffectEnabled", 1f);
                string folder = "Library/HeadImpactValidation";
                Directory.CreateDirectory(folder);
                material.SetVector("_HeadImpact", Vector4.zero);
                Color32[] normal = Render(input, target, material, readback);
                File.WriteAllBytes(folder + "/normal.png", readback.EncodeToPNG());
                material.SetVector("_HeadImpact", new Vector4(1f, .2f, 0f, 0f));
                Color32[] hit = Render(input, target, material, readback);
                File.WriteAllBytes(folder + "/hit.png", readback.EncodeToPNG());
                int changed = 0;
                for (int i = 0; i < normal.Length; i++)
                    if (!normal[i].Equals(hit[i])) changed++;
                Assert.That(changed, Is.GreaterThan(normal.Length / 20));
                material.SetVector("_HeadImpact", Vector4.zero);
                Color32[] recovered = Render(input, target, material, readback);
                File.WriteAllBytes(folder + "/recovered.png", readback.EncodeToPNG());
                CollectionAssert.AreEqual(normal, recovered);
            }
            finally
            {
                RenderTexture.active = previous;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(input);
                Object.DestroyImmediate(readback);
                Object.DestroyImmediate(material);
            }
        }

        private static Color32[] Render(Texture source, RenderTexture target, Material material, Texture2D readback)
        {
            Graphics.Blit(source, target, material);
            RenderTexture.active = target;
            readback.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            readback.Apply();
            return readback.GetPixels32();
        }
    }
}
