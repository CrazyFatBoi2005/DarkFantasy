using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    public static class MenuUi
    {
        public static readonly Color Ivory = new Color(0.89f, 0.86f, 0.76f);
        public static readonly Color Muted = new Color(0.56f, 0.56f, 0.51f);
        public static readonly Color Gold = new Color(0.72f, 0.53f, 0.29f);
        public static Font Font => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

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
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.gameObject.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            new GameObject("Menu EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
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
            var text = Rect(name, parent, size, position).gameObject.AddComponent<Text>();
            text.font = Font;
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
            var image = Panel(parent, name, new Vector2(460f, 58f), new Vector2(0f, y),
                new Color(0.055f, 0.055f, 0.055f, 0.94f));
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.7f, 1.5f, 1.15f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.6f, 0.55f, 0.45f);
            colors.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.7f);
            button.colors = colors;
            button.onClick.AddListener(action);
            Panel(image.transform, "Accent", new Vector2(2f, 58f), Vector2.zero, Gold);
            var label = Label(image.transform, "Label", value, 23, new Vector2(420f, 58f), new Vector2(24f, 0f));
            label.alignment = TextAnchor.MiddleLeft;
            return button;
        }

        public static InputField Input(Transform parent, string name, string initial, float y, UnityAction<string> changed)
        {
            Label(parent, name + " label", name.ToUpperInvariant(), 14, new Vector2(460f, 22f),
                new Vector2(0f, y), Muted);
            var image = Panel(parent, name, new Vector2(460f, 48f), new Vector2(0f, y - 25f),
                new Color(0.045f, 0.045f, 0.045f, 0.97f));
            image.raycastTarget = true;
            var input = image.gameObject.AddComponent<InputField>();
            input.targetGraphic = image;
            var text = Label(image.transform, "Value", "", 22, new Vector2(428f, 48f), new Vector2(16f, 0f));
            text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = false;
            input.textComponent = text;
            input.characterLimit = 64;
            input.text = initial;
            input.onValueChanged.AddListener(changed);
            return input;
        }
    }
}
