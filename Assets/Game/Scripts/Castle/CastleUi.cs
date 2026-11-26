using System;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Plain uGUI building blocks of the castle UI (same canvas helper and font as the project's menus). It deliberately does not use
    /// <c>TerminalText</c>: that component plays the menus' "typing" reveal with random glyphs for several seconds whenever it is enabled,
    /// which reads as garbled text in a HUD line, a toast or a shop list. Fonts are prewarmed so the dynamic atlas does not rebuild mid-session.
    /// </summary>
    public static class CastleUi
    {
        public static readonly Color Backing = new Color(.02f, .018f, .025f, .94f);
        public static readonly Color Selected = new Color(.2f, .14f, .07f, 1f);

        public static Canvas Canvas(string name, Transform parent, int order) => MenuUi.Canvas(name, parent, order);

        public static Text Label(Transform parent, string name, string value, int fontSize, Vector2 size, Vector2 position, Color? color = null, TextAnchor align = TextAnchor.UpperLeft)
        {
            CastleUiFont.Prewarm(CastleUiFont.CurrentCanvasScale());
            var text = MenuUi.Rect(name, parent, size, position).gameObject.AddComponent<Text>();
            text.font = CastleUiFont.Resolve();
            text.supportRichText = false;
            text.text = value;
            text.fontSize = fontSize;
            text.color = color ?? MenuUi.Ivory;
            text.alignment = align;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        public static Image Panel(Transform parent, string name, Vector2 size, Vector2 position, Color color) => MenuUi.Panel(parent, name, size, position, color);

        /// <summary>A button whose look is entirely ours: all states share one colour, so a single highlight (the keyboard selection) is the only one.</summary>
        public static Button Button(Transform parent, string name, Vector2 size, Vector2 position, UnityEngine.Events.UnityAction action, out Text label)
        {
            var image = MenuUi.Panel(parent, name, size, position, Color.white);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(action);
            label = Label(image.transform, "Label", string.Empty, 20, new Vector2(size.x - 24f, size.y), new Vector2(12f, 0f), null, TextAnchor.MiddleLeft);
            image.color = new Color(0f, 0f, 0f, 0f);
            return button;
        }

        public static void SetButtonColor(Button button, Color color) { if (button != null && button.targetGraphic != null && button.targetGraphic.color != color) button.targetGraphic.color = color; }

        /// <summary>Shortens text with an ellipsis so it fits a given number of characters.</summary>
        public static string Ellipsize(string text, int maxChars) =>
            string.IsNullOrEmpty(text) || text.Length <= maxChars ? text : text.Substring(0, Math.Max(1, maxChars - 1)).TrimEnd() + "…";
    }
}
