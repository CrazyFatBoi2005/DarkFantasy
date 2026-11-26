using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    public static class MenuUi
    {
        public static readonly Color Ivory = new Color(0.788f, 0.749f, 0.639f);
        public static readonly Color Muted = new Color(0.48f, 0.45f, 0.37f);
        public static readonly Color Gold = new Color(0.87f, 0.65f, 0.31f);
        public static readonly Color Background = new Color(0.0392f, 0.0314f, 0.0275f);
        public static readonly Color Green = new Color(0.62f, 0.82f, 0.36f);
        static Font font;
        public static Font Font
        {
            get
            {
                if (font == null)
                {
                    font = Resources.Load<Font>("Fonts/DepartureMono-Regular");
                    UnityEngine.Font.textureRebuilt -= PixelFontTexture;
                    UnityEngine.Font.textureRebuilt += PixelFontTexture;
                }
                if (font == null) throw new System.InvalidOperationException("Departure Mono font asset is missing.");
                PixelFontTexture(font);
                return font;
            }
        }

        static void PixelFontTexture(Font rebuilt)
        {
            if (rebuilt == font && rebuilt != null && rebuilt.material != null && rebuilt.material.mainTexture != null)
                rebuilt.material.mainTexture.filterMode = FilterMode.Point;
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 position)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static Canvas Canvas(string name, Transform parent, int order)
        {
            var root = Rect(name, parent, Vector2.zero, Vector2.zero);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            canvas.pixelPerfect = true;
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.gameObject.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            var events = EventSystem.current;
            var module = events != null
                ? events.GetComponent<InputSystemUIInputModule>()
                : new GameObject("Menu EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)).GetComponent<InputSystemUIInputModule>();
            if (module == null) return;
            var move = module.move?.action;
            if (move != null && (ControlBindings.MenuPrevious != Key.UpArrow || ControlBindings.MenuNext != Key.DownArrow))
            {
                const string name = "Configured menu navigation";
                bool installed = false;
                foreach (var binding in move.bindings) installed |= binding.isComposite && binding.name == name;
                if (!installed)
                {
                    bool moveWasEnabled = move.enabled;
                    if (moveWasEnabled) move.Disable();
                    int index = move.bindings.Count;
                    move.AddCompositeBinding("2DVector")
                        .With("Up", "<Keyboard>/" + ControlBindings.MenuPrevious)
                        .With("Down", "<Keyboard>/" + ControlBindings.MenuNext);
                    move.ChangeBinding(index).WithName(name);
                    if (moveWasEnabled) move.Enable();
                }
            }
            var submit = module.submit?.action;
            if (submit == null || ControlBindings.MenuConfirm == Key.Enter) return;
            string path = "<Keyboard>/" + ControlBindings.MenuConfirm;
            foreach (var binding in submit.bindings)
                if (string.Equals(binding.effectivePath, path, System.StringComparison.OrdinalIgnoreCase)) return;
            bool enabled = submit.enabled;
            if (enabled) submit.Disable();
            submit.AddBinding(path);
            if (enabled) submit.Enable();
        }

        public static Image Panel(Transform parent, string name, Vector2 size, Vector2 position, Color color)
        {
            var image = Rect(name, parent, size, position).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Text Label(Transform parent, string name, string value, int fontSize,
            Vector2 size, Vector2 position, Color? color = null)
        {
            var text = Rect(name, parent, size, position).gameObject.AddComponent<TerminalText>();
            text.font = Font;
            text.supportRichText = false;
            text.text = value;
            text.fontSize = fontSize;
            text.color = color ?? Ivory;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        public static Button Button(Transform parent, string name, string value, float y, UnityAction action)
        {
            var image = Panel(parent, name, new Vector2(1320f, 44f), new Vector2(0f, y), Color.white);
            image.raycastTarget = true;
            var label = Label(image.transform, "Label", value, 22, new Vector2(1288f, 44f), new Vector2(16f, 0f));
            label.alignment = TextAnchor.MiddleLeft;
            var button = image.gameObject.AddComponent<TerminalMenuButton>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = new Color(0f, 0f, 0f, 0f);
            colors.highlightedColor = new Color(0.17f, 0.125f, 0.065f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.25f, 0.18f, 0.08f);
            colors.disabledColor = new Color(0f, 0f, 0f, 0f);
            colors.fadeDuration = 0f;
            button.colors = colors;
            button.onClick.AddListener(action);
            return button;
        }

        public static InputField Input(Transform parent, string name, string initial, float y, UnityAction<string> changed, string caption = null)
        {
            Label(parent, name + " label", (caption ?? name).ToUpperInvariant(), 22, new Vector2(900f, 28f),
                new Vector2(0f, y), Muted);
            var image = Panel(parent, name, new Vector2(900f, 36f), new Vector2(0f, y - 30f),
                new Color(0.08f, 0.065f, 0.045f));
            image.raycastTarget = true;
            var input = image.gameObject.AddComponent<InputField>();
            input.targetGraphic = image;
            var text = Label(image.transform, "Value", "", 22, new Vector2(868f, 36f), new Vector2(16f, 0f));
            text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = false;
            ((TerminalText)text).EditableValue = true;
            input.textComponent = text;
            input.characterLimit = 64;
            input.text = initial;
            input.onValueChanged.AddListener(changed);
            return input;
        }
    }
}
