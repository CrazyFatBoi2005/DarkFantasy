using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    /// <summary>Small code-only uGUI helpers. No prefabs: every dialogue view is built at runtime.</summary>
    internal static class DialogueUi
    {
        public static readonly Color Backdrop = new Color(.06f, .06f, .07f, .9f);
        public static readonly Color Ink = new Color(.84f, .82f, .75f, 1f);
        public static readonly Color Dim = new Color(.58f, .57f, .53f, 1f);
        public static readonly Color Accent = new Color(.93f, .72f, .38f, 1f);
        private static Font font;
        private static Sprite circle;

        public static Font Font => font != null ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static Canvas MakeCanvas(Transform parent, string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            return canvas;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Top-left anchored rectangle in panel pixels (y grows downward).</summary>
        public static RectTransform At(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = Rect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static Image Box(RectTransform rect, Color color, Sprite sprite = null)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color; image.raycastTarget = false;
            if (sprite != null) image.sprite = sprite;
            return image;
        }

        public static Text Label(RectTransform rect, int size, Color color, TextAnchor anchor = TextAnchor.UpperLeft, bool wrap = true)
        {
            var text = rect.gameObject.AddComponent<Text>();
            text.font = Font; text.fontSize = size; text.color = color; text.alignment = anchor; text.raycastTarget = false;
            text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate; text.supportRichText = true;
            return text;
        }

        /// <summary>White anti-aliased disc, used with radial-filled images to draw wheel sectors.</summary>
        public static Sprite Circle
        {
            get
            {
                if (circle != null) return circle;
                const int size = 256; var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size]; float r = size * .5f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float d = Mathf.Sqrt((x + .5f - r) * (x + .5f - r) + (y + .5f - r) * (y + .5f - r));
                        byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(r - d) * 255f);
                        pixels[y * size + x] = new Color32(255, 255, 255, a);
                    }
                texture.SetPixels32(pixels); texture.Apply(false, true);
                circle = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f);
                circle.hideFlags = HideFlags.HideAndDontSave;
                return circle;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { font = null; circle = null; }
    }
}
