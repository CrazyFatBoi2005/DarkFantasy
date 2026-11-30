using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    /// <summary>Layout adapters for shared authored UI prefabs.</summary>
    internal static class DialogueUi
    {
        public static Font Font => DialogueSpeech.Font;

        public static Canvas MakeCanvas(Transform parent, string name, int order)
        {
            DarkFantasy.UI.MenuUi.EnsureEventSystem();
            var canvas = DarkFantasy.UI.UiPrefabLibrary.Instantiate("Canvas", parent).GetComponent<Canvas>();
            canvas.name = name; canvas.sortingOrder = order;

            return canvas;
        }

        public static RectTransform InlineCaption(Transform parent)
        {
            var caption = UiPrefabLibrary.Instantiate("Dialogue/Caption", parent);
            caption.Find("Frame").gameObject.SetActive(false);
            var layout = UiPrefabLibrary.Require<VerticalLayoutGroup>(caption, "Content");
            layout.padding = new RectOffset(0, 0, 0, 4);
            layout.spacing = 2;
            return caption;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            return DarkFantasy.UI.UiLayout.At("Container", parent, name, Vector2.zero, Vector2.zero);
        }


        /// <summary>Top-left anchored rectangle in panel pixels (y grows downward).</summary>
        public static RectTransform At(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = Rect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        /// <summary>Text with the shared font. Rich text is off on purpose: names come from players and must never be markup.</summary>
        public static Text Label(RectTransform rect, int size, Color color, TextAnchor anchor = TextAnchor.UpperLeft, bool wrap = true)
        {
            var text = DarkFantasy.UI.UiPrefabLibrary.Instantiate("Text/Body" + size, rect).GetComponent<Text>();
            DarkFantasy.UI.UiLayout.Stretch(text.rectTransform);
            text.color = color; text.alignment = anchor;
            text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;

            rect.gameObject.AddComponent<DarkFantasy.UI.UiPreferredTextLayout>();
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

    }
}
