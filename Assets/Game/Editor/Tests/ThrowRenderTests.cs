using System.IO;
using System.Reflection;
using AsciiRenderer;
using DarkFantasy.EditorTools;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTests
{
    public class ThrowRenderTests
    {
        [Test]
        public void PreviewUsesCommonAsciiRendererAndRespectsSceneDepth()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("This test needs a graphics device; run Unity without -nographics.");
            var root = new GameObject("Throw render validation");
            GameObject ascii = null;
            Material surface = null;
            ThrowPreview preview = null;
            RenderTexture target = null;
            Texture2D readback = null;
            RenderTexture previous = RenderTexture.active;
            FullScreenPassRendererFeature asciiFeature = null;
            try
            {
                Vector3 origin = new Vector3(7000f, 7000f, 7000f);
                var cameraObject = new GameObject("Camera", typeof(Camera));
                cameraObject.transform.SetParent(root.transform);
                Camera camera = cameraObject.GetComponent<Camera>();
                camera.transform.position = origin + new Vector3(6f, 4f, -5f);
                camera.transform.LookAt(origin + new Vector3(0f, 1f, 2.5f));
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.01f, .01f, .01f);
                camera.enabled = false;
                camera.nearClipPlane = .05f;
                camera.farClipPlane = 50f;
                var additional = camera.GetUniversalAdditionalCameraData();
                additional.renderPostProcessing = true;
                additional.requiresDepthTexture = true;
                var lightObject = new GameObject("Light", typeof(Light));
                lightObject.transform.SetParent(root.transform);
                lightObject.GetComponent<Light>().type = LightType.Directional;
                Shader unlit = AssetDatabase.LoadAssetAtPath<Shader>(
                    "Packages/com.unity.render-pipelines.universal/Shaders/Unlit.shader");
                Assert.That(unlit, Is.Not.Null);
                surface = new Material(unlit);
                surface.SetColor("_BaseColor", new Color(.055f, .055f, .055f));
                MakeCube(root.transform, origin + new Vector3(0f, -.1f, 4f), new Vector3(12f, .2f, 14f), surface);
                MakeCube(root.transform, origin + new Vector3(0f, 1.5f, 5f), new Vector3(4f, 3f, .2f), surface);
                Physics.SyncTransforms();
                // Keep the held item deliberately behind the view. Only the approved camera
                // origin should be visible, and the actual release must match that origin.
                var player = new GameObject("Camera throw player");
                player.transform.SetParent(root.transform);
                camera.transform.SetParent(player.transform, true);
                var socket = new GameObject("Offscreen hand");
                socket.transform.SetParent(player.transform);
                socket.transform.position = camera.transform.position - camera.transform.forward * 3f;
                var prop = new GameObject("Held prop", typeof(BoxCollider), typeof(Rigidbody), typeof(HeldItem));
                prop.transform.SetParent(root.transform);
                prop.GetComponent<BoxCollider>().size = Vector3.one * .2f;
                var item = prop.GetComponent<HeldItem>();
                var hands = player.AddComponent<ItemHands>();
                typeof(ItemHands).GetField("lens", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hands, camera);
                typeof(ItemHands).GetField("rightSocket", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hands, socket.transform);
                item.AttachTo(socket.transform);
                typeof(ItemHands).GetField("held", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hands, item);
                Assert.That(hands.TryGetThrowLaunch(1f, out ThrowLaunch launch), Is.True);
                preview = new ThrowPreview(player.transform, 0);
                ThrowImpact hit = preview.Trajectory.Trace(launch, player.transform, item.transform, .02f, 3f);
                Assert.That(hit.HasHit, Is.True);
                preview.Show(hit);
                target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
                target.Create();
                readback = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                camera.targetTexture = target;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AsciiRendererPrefab.PrefabPath);
                ascii = Object.Instantiate(prefab);
                var controller = ascii.GetComponent<AsciiRuntimeController>();
                // Isolate common ASCII/depth testing from separately validated distance fog.
                controller.Settings.coldFogStrength = 0f;
                ascii.GetComponent<DarkFantasy.Rendering.FogController>().enabled = false;
                controller.enabled = false;
                asciiFeature = (FullScreenPassRendererFeature)new SerializedObject(controller).FindProperty("rendererFeature").objectReferenceValue;
                asciiFeature.SetActive(false);
                Color32[] raw = Capture(camera, target, readback, "Library/ThrowValidation/throw-preview-raw.png");
                Assert.That(CountColour(raw, true), Is.GreaterThan(50), "Trajectory must be visibly green.");
                // The compact marker intentionally covers fewer pixels than the original debug ring.
                Assert.That(CountColour(raw, false), Is.GreaterThan(20), "Compact contact marker must remain visibly orange.");
                controller.enabled = true;
                asciiFeature.SetActive(true);
                Assert.That(controller.Apply(), Is.True);
                Color32[] filtered = Capture(camera, target, readback, "Library/ThrowValidation/throw-preview-ascii.png");
                int changed = 0;
                for (int i = 0; i < raw.Length; i++) if (!raw[i].Equals(filtered[i])) changed++;
                Assert.That(changed, Is.GreaterThan(1000), "Common ASCII pass must process the scene.");
                Assert.That(CountColour(filtered, true), Is.GreaterThan(10));
                Assert.That(CountColour(filtered, false), Is.GreaterThan(10));

                // Rendering can update projection state. Release revalidates against the
                // current camera rather than retaining a pre-render snapshot.
                Assert.That(hands.TryGetThrowLaunch(1f, out ThrowLaunch releaseState), Is.True);
                Assert.That(hands.Throw(), Is.True);
                Rigidbody releasedBody = prop.GetComponent<Rigidbody>();
                Assert.That(Vector3.Distance(releasedBody.transform.TransformPoint(releasedBody.centerOfMass),
                    releaseState.Origin), Is.LessThan(.002f));
                controller.enabled = false;
                asciiFeature.SetActive(false);
                // The new line starts 0.45 m from the eye; the occluder must be closer.
                GameObject blocker = MakeCube(root.transform, camera.transform.position + camera.transform.forward * .15f,
                    new Vector3(20f, 20f, .1f), surface);
                blocker.transform.rotation = camera.transform.rotation;
                Color32[] blocked = Capture(camera, target, readback, "Library/ThrowValidation/throw-preview-occluded.png");
                Assert.That(CountColour(blocked, true), Is.EqualTo(0));
                Assert.That(CountColour(blocked, false), Is.EqualTo(0));
                Assert.That(ShaderUtil.ShaderHasError(Resources.Load<Material>("ThrowPreview").shader), Is.False);
            }
            finally
            {
                RenderTexture.active = previous;
                if(asciiFeature != null) asciiFeature.SetActive(true);
                preview?.Dispose();
                if (ascii != null) Object.DestroyImmediate(ascii);
                Object.DestroyImmediate(root);
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (readback != null) Object.DestroyImmediate(readback);
                if (surface != null) Object.DestroyImmediate(surface);
            }
        }

        private static GameObject MakeCube(Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(parent);
            cube.transform.position = position;
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().sharedMaterial = material;
            return cube;
        }

        private static Color32[] Capture(Camera camera, RenderTexture target, Texture2D readback, string path)
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Assert.That(UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(camera, request), Is.True);
            UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target;
            readback.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            readback.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, readback.EncodeToPNG());
            return readback.GetPixels32();
        }

        private static int CountColour(Color32[] pixels, bool green)
        {
            int count = 0;
            foreach (Color32 c in pixels)
            {
                if (green ? c.g > c.r * 1.05f && c.g > c.b * 1.1f && c.g > 60
                    : c.r > c.g * 1.5f && c.r > c.b * 2f && c.r > 60) count++;
            }
            return count;
        }
    }
}
