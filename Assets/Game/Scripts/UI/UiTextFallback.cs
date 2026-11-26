using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>Uses the bundled Cyrillic face when the preferred face cannot draw the complete label.</summary>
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
        private void OnEnable() { lastText = null; Refresh(); }
        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            if (label == null) label = GetComponent<Text>();
            if (label.text == lastText) return;
            lastText = label.text;
            bool covered = Covers(preferred, lastText);
            if (covered || fallback != null) label.font = covered ? preferred : fallback;
        }

        public static bool Covers(Font font, string text)
        {
            if (font == null) return false;
            foreach (char character in text ?? string.Empty)
                if (!char.IsWhiteSpace(character) && !font.HasCharacter(character)) return false;
            return true;
        }
    }
}
