using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    [DefaultExecutionOrder(450), DisallowMultipleComponent, RequireComponent(typeof(Text))]
    public sealed class UiWorldHeading : MonoBehaviour
    {
        [SerializeField, Tooltip("Source face used by the approved English world hints.")]
        private Font latin;
        [SerializeField, Tooltip("Source face used by the approved Cyrillic world hints.")]
        private Font cyrillic;
        private Text label;
        private void OnEnable() => Refresh();
        private void LateUpdate() => Refresh();
        private void Refresh()
        {
            if(label == null) label = GetComponent<Text>();
            bool russian = false;
            foreach(char character in label.text ?? string.Empty)
                if(character >= '\u0400' && character <= '\u052f') { russian = true; break; }
            var font = russian ? cyrillic : latin;
            if(font == null || label.font == font) return;
            var fallback = GetComponent<UiTextFallback>();
            if(fallback != null) fallback.UsePreferred(font); else label.font = font;
        }
    }
}
