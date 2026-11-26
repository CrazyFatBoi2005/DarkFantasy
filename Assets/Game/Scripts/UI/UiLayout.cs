using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>Geometry and data binding only. Every visible element comes from the shared library.</summary>
    public static class UiLayout
    {
        public static RectTransform At(string element, Transform parent, string name, Vector2 size, Vector2 position)
        {
            var rect = UiPrefabLibrary.Instantiate(element, parent);
            rect.name = name;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = size; rect.anchoredPosition = position;
            return rect;
        }

        public static T At<T>(string element, Transform parent, string name, Vector2 size, Vector2 position) where T : Component
            => At(element, parent, name, size, position).GetComponent<T>();

        public static Text Text(string role, Transform parent, string name, string value, Vector2 size, Vector2 position)
        {
            var text = At<Text>("Text/" + role, parent, name, size, position);
            text.text = value ?? string.Empty;
            return text;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
