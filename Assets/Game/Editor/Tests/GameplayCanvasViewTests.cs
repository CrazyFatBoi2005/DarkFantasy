using System.Collections.Generic;
using DarkFantasy.Rendering;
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
        public void PresentedWorldRemainsLocalGameplayViewButPortraitDoesNot()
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
            var canvas = cameraObject.AddComponent<ReadablePixelCanvas>();
            RenderTexture world = null;
            RenderTexture portrait = null;
            try
            {
                world = new RenderTexture(32, 32, 0);
                typeof(ReadablePixelCanvas).GetField("target",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(canvas,world);
                camera.targetTexture = world;
                Assert.That(GameplayView.IsGameplayView(camera), Is.True);
                Assert.That(HeadImpactFeedback.IsLocalView(owner, out var accepted), Is.True);
                Assert.That(accepted, Is.SameAs(camera));
                camera.targetTexture = null;
                Assert.That(GameplayView.IsGameplayView(camera), Is.True);
                portrait = new RenderTexture(32, 32, 0);
                camera.targetTexture = portrait;
                Assert.That(GameplayView.IsGameplayView(camera), Is.False);
                Assert.That(HeadImpactFeedback.IsLocalView(owner, out _), Is.False);
                camera.targetTexture = null;
            }
            finally
            {
                typeof(ReadablePixelCanvas).GetField("target",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(canvas,null);
                if (world) Object.DestroyImmediate(world);
                Object.DestroyImmediate(owner);
                if (portrait != null) Object.DestroyImmediate(portrait);
                foreach (var existing in previousMains) if (existing != null) existing.tag = "MainCamera";
            }
        }
    }
}
