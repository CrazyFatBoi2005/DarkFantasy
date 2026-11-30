using System;
using System.IO;
using DarkFantasy.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DarkFantasy.EditorTools
{
    public static class GameAudioValidation
    {
        public static void PrepareAndCapture()
        {
            GameAudioSetup.Setup();
            var before = File.ReadAllBytes(GameAudioSetup.MixerPath);
            GameAudioSetup.Setup();
            if (!System.Linq.Enumerable.SequenceEqual(before, File.ReadAllBytes(GameAudioSetup.MixerPath)))
                throw new InvalidOperationException("Repeated audio setup changed the mixer asset.");
            CaptureSettings();
        }

        [MenuItem("Dark Fantasy/Audio/Capture Settings Review")]
        public static void CaptureSettings()
        {
            const string output = "output/audio-settings";
            Directory.CreateDirectory(output);
            var scene = EditorSceneManager.NewPreviewScene();
            var host = new GameObject("Audio settings review");
            SceneManager.MoveGameObjectToScene(host, scene);
            var cameraObject = new GameObject("Audio settings camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.scene = scene;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = MenuUi.Background;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 100f;
            var menu = host.AddComponent<AdaptiveMainMenu>();
            menu.Build(true);
            var canvas = menu.MenuCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            try
            {
                foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(1280, 720), new Vector2Int(1080, 1920) })
                foreach (string language in new[] { "ru", "en" })
                {
                    menu.SetLanguage(language, false);
                    menu.Show(AdaptiveMainMenu.Page.Settings);
                    var target = new RenderTexture(size.x, size.y, 24);
                    var pixels = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                    var previous = RenderTexture.active;
                    try
                    {
                        target.Create();
                        camera.targetTexture = target;
                        Canvas.ForceUpdateCanvases();
                        menu.Layout.Apply(new Vector2(size.x, size.y), new Rect(0, 0, size.x, size.y));
                        Canvas.ForceUpdateCanvases();
                        camera.Render();
                        foreach (var graphic in canvas.GetComponentsInChildren<Graphic>()) graphic.SetAllDirty();
                        Canvas.ForceUpdateCanvases();
                        camera.Render();
                        foreach (var label in canvas.GetComponentsInChildren<Text>())
                        {
                            if (label.preferredHeight > label.rectTransform.rect.height + 1f)
                                throw new InvalidOperationException("Text clips: " + label.name);
                        }
                        RenderTexture.active = target;
                        pixels.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                        pixels.Apply();
                        File.WriteAllBytes($"{output}/settings-{language}-{size.x}x{size.y}.png", pixels.EncodeToPNG());
                    }
                    finally
                    {
                        camera.targetTexture = null;
                        RenderTexture.active = previous;
                        target.Release();
                        UnityEngine.Object.DestroyImmediate(target);
                        UnityEngine.Object.DestroyImmediate(pixels);
                    }
                }
                File.WriteAllText(output + "/layout-validation.txt", "PASS: six real Unity Settings renders, RU/EN, 1920x1080, 1280x720, 1080x1920; text height checked.\n");
                Debug.Log("[DarkFantasy] Audio settings: captured 6 renders; text height checks passed.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
