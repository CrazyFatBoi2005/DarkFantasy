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
            var text = UiLayout.Text((fontSize>=22?"Hud":"Body") + fontSize, parent, name, value, size, position);
            text.alignment = align;
            if (color.HasValue) text.color = color.Value;
            return text;
        }

        public static Image Panel(Transform parent, string name, Vector2 size, Vector2 position, Color color) => MenuUi.Panel(parent, name, size, position, color);

        /// <summary>A button whose look is entirely ours: all states share one colour, so a single highlight (the keyboard selection) is the only one.</summary>
        public static Button Button(Transform parent, string name, Vector2 size, Vector2 position, UnityEngine.Events.UnityAction action, out Text label)
        {
            var button = UiLayout.At<Button>("Button", parent, name, size, position);
            button.onClick.AddListener(action);
            label = UiPrefabLibrary.Require<Text>(button.transform, "Label");
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(12, 0); label.rectTransform.offsetMax = new Vector2(-12, 0);
            return button;
        }

        public static void SetButtonColor(Button button, Color color) { if(button==null)return;var states=button.GetComponent<UiWidgetStates>();if(states!=null)states.Apply(color.a<=0?UiWidgetState.Normal:UiWidgetState.Selected);else if(button.targetGraphic!=null)button.targetGraphic.color=color; }

        /// <summary>Shortens text with an ellipsis so it fits a given number of characters.</summary>
        public static string Ellipsize(string text, int maxChars) =>
            string.IsNullOrEmpty(text) || text.Length <= maxChars ? text : text.Substring(0, Math.Max(1, maxChars - 1)).TrimEnd() + "…";
    }
}
