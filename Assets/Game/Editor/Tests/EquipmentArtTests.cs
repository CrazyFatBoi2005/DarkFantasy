using System.Collections;
using System.IO;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DarkFantasy.EditorTests
{
    public class EquipmentArtTests
    {
        [Test]
        public void MotionSettlesExactlyAndKeepsPositiveFrameDimensions()
        {
            Assert.That(PixelPanelReveal.Evaluate(1), Is.EqualTo(new Vector4(1,1,0,1)));
            Assert.That(PixelPanelReveal.Evaluate(2), Is.EqualTo(PixelPanelReveal.Evaluate(1)));
            for (int i=0;i<=100;i++)
            {
                var p = PixelPanelReveal.Evaluate(i/100f);
                Assert.That(p.x, Is.GreaterThan(0));
                Assert.That(p.y, Is.GreaterThan(0));
                Assert.That(p.w, Is.InRange(0,1));
            }
        }
        [UnityTest]
        public IEnumerator PreviewIsTransparentNonInteractiveAndDoesNotDuplicateOnReenable()
        {
            yield return new EnterPlayMode();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/UI/AshenEquipment/EquipmentArtPreview.prefab");
            Assert.That(prefab, Is.Not.Null, "Run EquipmentArtBuilder.Build first.");
            var go = Object.Instantiate(prefab);
            try
            {
                yield return null;
                var view = go.GetComponent<EquipmentArtView>();
                Assert.That(go.GetComponentsInChildren<Camera>(true), Is.Empty, "Art must not replace the hub camera.");
                Assert.That(go.GetComponentsInChildren<GraphicRaycaster>(true), Is.Empty, "Preview must not capture gameplay input.");
                Assert.That(go.GetComponentsInChildren<Canvas>(true).Length, Is.EqualTo(1));
                int slots = 0;
                foreach (var graphic in go.GetComponentsInChildren<Graphic>(true))
                {
                    Assert.That(graphic.raycastTarget, Is.False);
                    if (graphic.name.StartsWith("Slot ")) slots++;
                }
                Assert.That(slots, Is.EqualTo(11));
                view.enabled = false;
                Assert.That(go.GetComponentInChildren<Canvas>(true).gameObject.activeSelf, Is.False);
                view.enabled = true;
                yield return null;
                Assert.That(go.GetComponentsInChildren<Canvas>(true).Length, Is.EqualTo(1));
                Assert.That(go.GetComponentInChildren<Canvas>().pixelPerfect, Is.True);
                var motions = go.GetComponentsInChildren<PixelPanelReveal>();
                Assert.That(motions.Length, Is.EqualTo(2));
                float oldTimeScale = Time.timeScale;
                try
                {
                    Time.timeScale = 0;
                    yield return new WaitForSecondsRealtime(.5f);
                    foreach (var motion in motions) Assert.That(motion.IsPlaying, Is.False, "UI must finish when gameplay is paused.");
                    foreach (var group in go.GetComponentsInChildren<CanvasGroup>()) Assert.That(group.alpha, Is.EqualTo(1));
                }
                finally { Time.timeScale = oldTimeScale; }
                Directory.CreateDirectory("output/equipment-art");
                var captureCamera = new GameObject("Artwork capture camera").AddComponent<Camera>();
                var target = new RenderTexture(1600, 896, 24);
                var pixels = new Texture2D(1600, 896, TextureFormat.RGB24, false);
                var previous = RenderTexture.active;
                try
                {
                    captureCamera.clearFlags = CameraClearFlags.SolidColor;
                    captureCamera.backgroundColor = new Color32(5, 6, 9, 255);
                    captureCamera.targetTexture = target;
                    captureCamera.allowHDR = false;
                    captureCamera.allowMSAA = false;
                    var c = go.GetComponentInChildren<Canvas>();
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = captureCamera;
                    c.planeDistance = 1;
                    var grid = c.transform.GetChild(0) as RectTransform;
                    grid.anchorMin = grid.anchorMax = new Vector2(.5f, .5f);
                    grid.anchoredPosition = Vector2.zero;
                    grid.localScale = Vector3.one * 2;
                    Canvas.ForceUpdateCanvases();
                    Directory.CreateDirectory("output/equipment-art/motion");
                    for (int f = 0; f < 24; f++)
                    {
                        foreach (var motion in motions) motion.PreviewAt(Mathf.Clamp01(f / 11.4f));
                        Canvas.ForceUpdateCanvases();
                        captureCamera.Render();
                        RenderTexture.active = target;
                        pixels.ReadPixels(new Rect(0,0,1600,896),0,0);
                        pixels.Apply();
                        File.WriteAllBytes("output/equipment-art/motion/frame-" + f.ToString("D3") + ".png",pixels.EncodeToPNG());
                    }
                    captureCamera.Render();
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, 1600, 896), 0, 0);
                    pixels.Apply();
                    File.WriteAllBytes("output/equipment-art/unity-preview.png", pixels.EncodeToPNG());
                }
                finally
                {
                    RenderTexture.active = previous;
                    captureCamera.targetTexture = null;
                    Object.DestroyImmediate(captureCamera.gameObject);
                    Object.DestroyImmediate(pixels);
                    target.Release();
                    Object.DestroyImmediate(target);
                }
                Object.DestroyImmediate(view);
                yield return null;
                Assert.That(go.GetComponentsInChildren<Canvas>(true), Is.Empty, "Removing the view must release its generated UI.");
            }
            finally { Object.DestroyImmediate(go); }
            yield return null;
            yield return new ExitPlayMode();
        }
    }
}
