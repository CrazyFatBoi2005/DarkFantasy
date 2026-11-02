using System;
using System.IO;
using DarkFantasy.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Captures the real uGUI hierarchy at multiple aspect ratios in an isolated preview scene.</summary>
    public static class AdaptiveMenuReview
    {
        [MenuItem("Dark Fantasy/UI/Open Menu Preview")]
        public static void OpenPreview()
        {
            PrepareFont();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            scene.name = "Adaptive Menu Preview";
            var host = new GameObject("Adaptive Menu Preview");
            SceneManager.MoveGameObjectToScene(host, scene);
            host.AddComponent<AdaptiveMainMenu>().Build(true);
            var cameraObject = new GameObject("Preview Camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            cameraObject.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
            cameraObject.GetComponent<Camera>().backgroundColor = Color.black;
            var light = new GameObject("Preview Light", typeof(Light));
            light.GetComponent<Light>().type = LightType.Directional;
            SceneManager.MoveGameObjectToScene(light, scene);
            Selection.activeGameObject = host;
        }

        [MenuItem("Dark Fantasy/UI/Capture Responsive Menu Review")]
        public static void CaptureAll()
        {
            PrepareFont();
            string output = Path.GetFullPath("output/menu-review");
            Directory.CreateDirectory(output);
            var scene = EditorSceneManager.NewPreviewScene();
            var host = new GameObject("Menu Review");
            SceneManager.MoveGameObjectToScene(host, scene);
            var events = new GameObject("Review EventSystem", typeof(EventSystem));
            SceneManager.MoveGameObjectToScene(events, scene);
            var menu = host.AddComponent<AdaptiveMainMenu>();
            menu.Build(true);
            var cameraObject = new GameObject("Review Camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.scene = scene;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            var canvas = menu.MenuCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            var sizes = new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080),
                new Vector2Int(1280, 1024), new Vector2Int(1920, 1200), new Vector2Int(2560, 1080),
                new Vector2Int(1080, 1920) };
            int captures = 0;
            try
            {
                foreach (var size in sizes)
                {
                    foreach (string language in new[] { "ru", "en" })
                    foreach (AdaptiveMainMenu.Page page in Enum.GetValues(typeof(AdaptiveMainMenu.Page)))
                    {
                        menu.SetLanguage(language, false);
                        menu.Show(page);
                        var pageRoot = canvas.transform.Find("Safe area/Design frame 1460x820/Page " + page);
                        var first = pageRoot.GetComponentInChildren<Button>();
                        if (first != null) events.GetComponent<EventSystem>().SetSelectedGameObject(first.gameObject);
                        var target = new RenderTexture(size.x, size.y, 24);
                        target.Create();
                        camera.targetTexture = target;
                        Canvas.ForceUpdateCanvases();
                        Canvas.ForceUpdateCanvases();
                        menu.Layout.Apply(new Vector2(size.x, size.y), new Rect(0, 0, size.x, size.y));
                        Canvas.ForceUpdateCanvases();
                        camera.Render();
                        ValidateBounds(canvas, camera, size);
                        ValidateText(canvas);
                        var previous = RenderTexture.active;
                        RenderTexture.active = target;
                        var image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                        image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                        image.Apply();
                        File.WriteAllBytes(Path.Combine(output, $"{page.ToString().ToLowerInvariant()}-{language}-{size.x}x{size.y}.png"), image.EncodeToPNG());
                        RenderTexture.active = previous;
                        camera.targetTexture = null;
                        target.Release();
                        Object.DestroyImmediate(image);
                        Object.DestroyImmediate(target);
                        captures++;
                    }
                }
                File.WriteAllText(Path.Combine(output, "validation.txt"),
                    $"PASS: {captures} real Unity terminal renders in RU/EN; selectable bounds, text overflow and Departure Mono glyph coverage checked.\n" +
                    "Sizes: 1280x720, 1920x1080, 1280x1024, 1920x1200, 2560x1080, 1080x1920.\n" +
                    "Static review pages are not evidence of a live multiplayer connection.\n");
                Debug.Log($"[AdaptiveMenuReview] PASS: {captures} captures in {output}");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        public static void CaptureLivePortrait(AdaptiveMainMenu menu, string filename = "live-zombie-portrait.png", int width = 1920, int height = 1080)
        {
            string output = Path.GetFullPath("output/menu-review");
            var cameraObject = new GameObject("Portrait UI capture", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            camera.transform.position = new Vector3(10000f, 10000f, 10000f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = MenuUi.Background;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 10f;
            var canvas = menu.MenuCanvas;
            var mode = canvas.renderMode;
            var previousCamera = canvas.worldCamera;
            var previousDistance = canvas.planeDistance;
            var previousTarget = RenderTexture.active;
            // The live menu is an overlay after post-processing. This temporary camera must bypass
            // world renderer features to capture the same clean UI, and restore them immediately.
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/SourceFiles/Settings/PC_Renderer.asset");
            var features = renderer != null ? renderer.rendererFeatures : null;
            var featureStates = new bool[features != null ? features.Count : 0];
            for (int i = 0; i < featureStates.Length; i++)
            {
                featureStates[i] = features[i] != null && features[i].isActive;
                if (features[i] != null) features[i].SetActive(false);
            }
            var target = new RenderTexture(width, height, 24);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                target.Create();
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();
                menu.Layout.Apply(new Vector2(width, height), new Rect(0, 0, width, height));
                Canvas.ForceUpdateCanvases();
                // Rendering can grow the dynamic font atlas for the small ASCII text.
                // Rebuild every UI mesh against the final atlas before the recorded frame.
                camera.Render();
                foreach (var graphic in canvas.GetComponentsInChildren<Graphic>()) graphic.SetAllDirty();
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(output, filename), pixels.EncodeToPNG());
            }
            finally
            {
                for (int i = 0; i < featureStates.Length; i++)
                    if (features[i] != null) features[i].SetActive(featureStates[i]);
                canvas.renderMode = mode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousDistance;
                camera.targetTexture = null;
                RenderTexture.active = previousTarget;
                target.Release();
                Object.Destroy(pixels); Object.Destroy(target); Object.Destroy(cameraObject);
            }
        }

        [MenuItem("Dark Fantasy/UI/Capture Terminal Reveal")]
        public static void CaptureReveal()
        {
            PrepareFont();
            string output = Path.GetFullPath("output/menu-review/parallel-reveal-frames");
            Directory.CreateDirectory(output);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var host = new GameObject("Reveal Review");
                SceneManager.MoveGameObjectToScene(host, scene);
                var menu = host.AddComponent<AdaptiveMainMenu>();
                menu.Build(true);
                menu.SetLanguage("ru", false);
                var events = new GameObject("Reveal EventSystem", typeof(EventSystem));
                SceneManager.MoveGameObjectToScene(events, scene);
                events.GetComponent<EventSystem>().SetSelectedGameObject(menu.MenuCanvas.transform.Find("Safe area/Design frame 1460x820/Page Main/Play").gameObject);
                var cameraObject = new GameObject("Reveal Camera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                var camera = cameraObject.GetComponent<Camera>();
                camera.scene = scene;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = MenuUi.Background;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 100f;
                var target = new RenderTexture(1280, 720, 24);
                target.Create();
                camera.targetTexture = target;
                var canvas = menu.MenuCanvas;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();
                menu.Layout.Apply(new Vector2(1280, 720), new Rect(0, 0, 1280, 720));
                var labels = canvas.GetComponentsInChildren<TerminalText>();
                const int frames = 180;
                int longest = 0;
                foreach (var label in labels) longest = Mathf.Max(longest, TerminalText.VisibleGlyphCount(label.text));
                var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                var previous = RenderTexture.active;
                try
                {
                    for (int step = 0; step < frames; step++)
                    {
                        foreach (var label in labels) { label.ReviewStep = TerminalText.StepAtTime(step / 60f, 2.5f, longest); label.SetVerticesDirty(); }
                        Canvas.ForceUpdateCanvases();
                        camera.Render();
                        RenderTexture.active = target;
                        pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                        pixels.Apply();
                        File.WriteAllBytes(Path.Combine(output, $"frame-{step:D4}.png"), pixels.EncodeToPNG());
                    }
                }
                finally
                {
                    RenderTexture.active = previous;
                    camera.targetTexture = null;
                    Object.DestroyImmediate(pixels);
                    target.Release();
                    Object.DestroyImmediate(target);
                }
                Debug.Log($"[TerminalReveal] {frames} frames captured: parallel reveal completes at 2.5 seconds, 60fps.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static void PrepareMenuArt()
        {
            foreach (string name in new[] { "Host", "Join" })
            {
                var importer = AssetImporter.GetAtPath("Assets/Game/Art/UI/Resources/MenuArt/" + name + ".png") as TextureImporter;
                if (importer == null) continue;
                if (importer.npotScale == TextureImporterNPOTScale.None && importer.alphaIsTransparency &&
                    !importer.mipmapEnabled && importer.textureCompression == TextureImporterCompression.Uncompressed) continue;
                // UI art must retain the supplied PNG proportions and clean transparent edges.
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }
        }

        static void PrepareFont()
        {
            PrepareMenuArt();
            const string path = "Assets/Game/Art/Fonts/Resources/Fonts/DepartureMono-Regular.otf";
            var importer = AssetImporter.GetAtPath(path) as TrueTypeFontImporter;
            if (importer == null) throw new InvalidOperationException("Departure Mono importer missing.");
            if (importer.fontRenderingMode == FontRenderingMode.HintedRaster && importer.fontSize == 22) return;
            importer.fontRenderingMode = FontRenderingMode.HintedRaster;
            importer.fontSize = 22;
            importer.SaveAndReimport();
        }

        static void ValidateText(Canvas canvas)
        {
            const string alphabet = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюяABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
            foreach (char letter in alphabet)
                if (!MenuUi.Font.HasCharacter(letter)) throw new InvalidOperationException("Missing font glyph: " + letter);
            foreach (var label in canvas.GetComponentsInChildren<Text>())
            {
                if (label.name == "ASCII body" && string.IsNullOrEmpty(label.text)) continue;
                if (label.font != MenuUi.Font) throw new InvalidOperationException("Wrong font: " + label.name);
                if (label.preferredHeight > label.rectTransform.rect.height + 1f)
                    throw new InvalidOperationException($"Text clips vertically: {label.name}: {label.preferredHeight} > {label.rectTransform.rect.height}");
                if (label.preferredWidth > label.rectTransform.rect.width + 1f && label.name != "Party members")
                    throw new InvalidOperationException($"Text clips horizontally: {label.name}: {label.preferredWidth} > {label.rectTransform.rect.width}");
            }
        }

        static void ValidateBounds(Canvas canvas, Camera camera, Vector2Int size)
        {
            foreach (var selectable in canvas.GetComponentsInChildren<Selectable>())
            {
                var corners = new Vector3[4];
                selectable.GetComponent<RectTransform>().GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var point = camera.WorldToScreenPoint(corner);
                    if (point.x < -1f || point.y < -1f || point.x > size.x + 1f || point.y > size.y + 1f)
                        throw new InvalidOperationException($"{selectable.name} clips at {size}: {point}");
                }
            }
        }
    }
}
