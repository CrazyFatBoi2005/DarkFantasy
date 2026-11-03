using System.Collections.Generic;
using AsciiRenderer;
using DarkFantasy.Feedback;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class GameplayCanvasViewTests
    {
        [Test]
        public void FixedCanvasWorldRemainsLocalGameplayViewButPortraitDoesNot()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Fixed canvas ownership requires a graphics device.");
            var previousMains = new List<GameObject>();
            foreach (var existing in Camera.allCameras)
                if (existing.CompareTag("MainCamera"))
                {
                    previousMains.Add(existing.gameObject);
                    existing.gameObject.tag = "Untagged";
                }
            var owner = new GameObject("Canvas gameplay camera regression");
            var cameraObject = new GameObject("World camera");
            cameraObject.transform.SetParent(owner.transform);
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            var rendererObject = new GameObject("Canvas owner");
            RenderTexture portrait = null;
            try
            {
                var controller = rendererObject.AddComponent<AsciiRuntimeController>();
                controller.Settings.fixedCanvas = true;
                var canvas = rendererObject.GetComponent<AsciiFixedCanvas>();
                if (canvas == null) canvas = rendererObject.AddComponent<AsciiFixedCanvas>();
                canvas.Configure(controller);
                canvas.Tick();
                Assert.That(canvas.WorldCamera, Is.SameAs(camera));
                Assert.That(camera.targetTexture, Is.Not.Null);
                Assert.That(AsciiFixedCanvas.IsGameplayView(camera), Is.True);
                Assert.That(HeadImpactFeedback.IsLocalView(owner, out var accepted), Is.True);
                Assert.That(accepted, Is.SameAs(camera));
                canvas.Release();
                Assert.That(AsciiFixedCanvas.IsGameplayView(camera), Is.True);
                portrait = new RenderTexture(32, 32, 0);
                camera.targetTexture = portrait;
                Assert.That(AsciiFixedCanvas.IsGameplayView(camera), Is.False);
                Assert.That(HeadImpactFeedback.IsLocalView(owner, out _), Is.False);
                camera.targetTexture = null;
            }
            finally
            {
                Object.DestroyImmediate(rendererObject);
                Object.DestroyImmediate(owner);
                if (portrait != null) Object.DestroyImmediate(portrait);
                foreach (var existing in previousMains) if (existing != null) existing.tag = "MainCamera";
            }
        }
    }
}
