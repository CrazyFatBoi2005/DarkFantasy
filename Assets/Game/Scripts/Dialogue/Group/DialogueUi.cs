using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    /// <summary>
    /// The shared look of every dialogue view: the torn-parchment caption with dark ink and the dark answer strips of
    /// the local worker dialogue (WorkerDialogueView), in the same font (<see cref="DialogueSpeech.Font"/>).
    /// </summary>
    internal static class DialogueLook
    {
        public static readonly Color Paper = new Color32(218, 208, 182, 255);
        public static readonly Color Ink = new Color32(29, 26, 24, 255);
        public static readonly Color SpeakerInk = new Color32(83, 70, 59, 255);
        public static readonly Color Strip = new Color(.055f, .065f, .08f, .95f);
        public static readonly Color StripText = new Color(.78f, .76f, .69f);
        public static readonly Color StripDim = new Color(.58f, .57f, .53f);
        public static readonly Color StripSelected = new Color(.77f, .74f, .65f, .98f);
        public static readonly Color StripSelectedText = new Color(.10f, .105f, .115f);
        public static readonly Color Controls = new Color32(25, 24, 27, 246);
        public static readonly Color ControlsText = new Color32(235, 228, 208, 255);
        public static readonly Color Accent = new Color(.93f, .72f, .38f);
        public static readonly Color Warning = new Color(.93f, .55f, .42f);

        private static Texture2D paperTexture;
        private static Sprite paperSprite;

        /// <summary>
        /// Same torn-parchment texture generator as the worker dialogue caption, but with a nine-slice border so a
        /// caption can grow with its text without stretching the torn edge.
        /// </summary>
        public static Sprite PaperSprite
        {
            get
            {
                if (paperSprite != null) return paperSprite;
                const int w = 256, h = 32;
                paperTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
                { name = "Dialogue parchment", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                var colors = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        uint noise = unchecked((uint)(x * 73856093 ^ y * 19349663));
                        int endInset = (int)((noise >> 5) % 3), topInset = (x / 9 * 7) % 3, bottomInset = (x / 7 * 11) % 3;
                        int rim = Mathf.Min(Mathf.Min(x - 2 - endInset, w - 3 - endInset - x), Mathf.Min(y - 1 - bottomInset, h - 2 - topInset - y));
                        int crease = Mathf.Max(0, 2 - Mathf.Abs(x - (158 + y / 9)));
                        int fleck = noise % 19 == 0 ? 19 : noise % 7 == 0 ? 8 : 0;
                        byte shade = (byte)(246 - fleck - crease * 6 - (rim == 0 ? 42 : rim == 1 ? 12 : 0));
                        colors[y * w + x] = new Color32(shade, shade, shade, (byte)(rim < 0 ? 0 : 255));
                    }
                paperTexture.SetPixels32(colors); paperTexture.Apply(false, true);
                paperSprite = Sprite.Create(paperTexture, new Rect(0, 0, w, h), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(10, 8, 10, 8));
                paperSprite.hideFlags = HideFlags.HideAndDontSave;
                return paperSprite;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { paperTexture = null; paperSprite = null; }
    }

    /// <summary>Small code-only uGUI helpers. No prefabs: every dialogue view is built at runtime.</summary>
    internal static class DialogueUi
    {
        private static Sprite circle;

        public static Font Font => DialogueSpeech.Font;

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

        /// <summary>Torn-parchment background tinted with <paramref name="color"/>; scales without distorting the edge.</summary>
        public static Image Paper(RectTransform rect, Color color)
        {
            var image = Box(rect, color, DialogueLook.PaperSprite);
            image.type = Image.Type.Sliced;
            return image;
        }

        /// <summary>Text with the shared font. Rich text is off on purpose: names come from players and must never be markup.</summary>
        public static Text Label(RectTransform rect, int size, Color color, TextAnchor anchor = TextAnchor.UpperLeft, bool wrap = true)
        {
            var text = rect.gameObject.AddComponent<Text>();
            text.font = Font; text.fontSize = size; text.color = color; text.alignment = anchor; text.raycastTarget = false;
            text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate; text.supportRichText = false;
            return text;
        }

        public static VerticalLayoutGroup VerticalLayout(RectTransform rect, RectOffset padding, float spacing, bool fit)
        {
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = padding; layout.spacing = spacing;
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            if (fit) rect.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return layout;
        }

        public static HorizontalLayoutGroup HorizontalLayout(RectTransform rect, RectOffset padding, float spacing)
        {
            var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = padding; layout.spacing = spacing;
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = false; layout.childForceExpandHeight = true;
            layout.childAlignment = TextAnchor.MiddleLeft;
            return layout;
        }

        public static LayoutElement Element(RectTransform rect, float minHeight = -1f, float preferredWidth = -1f, float flexibleWidth = -1f)
        {
            var element = rect.gameObject.GetComponent<LayoutElement>();
            if (element == null) element = rect.gameObject.AddComponent<LayoutElement>();
            element.minHeight = minHeight; element.preferredWidth = preferredWidth; element.flexibleWidth = flexibleWidth;
            return element;
        }

        /// <summary>True when a screen point (pixels) is inside a rectangle of an overlay canvas.</summary>
        public static bool Hit(RectTransform rect, Vector2 screenPoint)
            => rect != null && rect.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rect, screenPoint, null);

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
        private static void ResetStatics() { circle = null; }
    }
}
