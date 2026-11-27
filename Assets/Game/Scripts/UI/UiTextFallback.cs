using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>Keeps the authored typeface; missing glyphs use the font importer's bundled references.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Text))]
    public sealed class UiTextFallback : MonoBehaviour
    {
        [Header("Bundled fonts")]
        [SerializeField] private Font preferred;
        [SerializeField] private Font fallback;
        private Text label;
        private string lastText;
        public void UsePreferred(Font source)
        {
            preferred = source; lastText = null; Refresh();
        }

        private void Awake() => label = GetComponent<Text>();
        private void OnEnable() { Font.textureRebuilt += FontRebuilt; lastText = null; Refresh(); }
        private void OnDisable() => Font.textureRebuilt -= FontRebuilt;
        private void FontRebuilt(Font font) { if(label != null && label.font == font) KeepPointFilter(font); }
        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            if (label == null) label = GetComponent<Text>();
            if (label.text == lastText) return;
            lastText = label.text;
            // A missing symbol must not turn the rest of a pixel label into a smooth typeface.
            label.font = preferred != null ? preferred : fallback;
            KeepPointFilter(label.font);
        }

        public static bool Covers(Font font, string text)
        {
            if (font == null) return false;
            foreach (char character in text ?? string.Empty)
                if (!char.IsWhiteSpace(character) && !font.HasCharacter(character)) return false;
            return true;
        }

        private static void KeepPointFilter(Font font)
        {
            if(font != null && font.material != null && font.material.mainTexture != null)
                font.material.mainTexture.filterMode = FilterMode.Point;
        }
    }
}
