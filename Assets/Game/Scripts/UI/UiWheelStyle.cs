using UnityEngine;

namespace DarkFantasy.UI
{
    [DisallowMultipleComponent]
    public sealed class UiWheelStyle : MonoBehaviour
    {
        [SerializeField] private Color labelColor = GameplayHudView.Bone;
        [SerializeField] private Color darkLabelColor = MenuUi.Background;
        [SerializeField] private Color winnerColor = GameplayHudView.Bone;
        public Color LabelColor => labelColor;
        public Color WinnerColor => winnerColor;
        public Color LabelColorFor(Color fill)
        {
            float light = Luminance(labelColor), dark = Luminance(darkLabelColor), background = Luminance(fill);
            float Contrast(float ink) => (Mathf.Max(ink, background) + .05f) / (Mathf.Min(ink, background) + .05f);
            return Contrast(dark) > Contrast(light) ? darkLabelColor : labelColor;
        }
        private static float Luminance(Color color)
        {
            var linear = color.linear;
            return .2126f * linear.r + .7152f * linear.g + .0722f * linear.b;
        }
        [Header("Answer colors")]
        [SerializeField] private Color[] colors =
        {
            MenuUi.Ivory, GameplayHudView.Ash, MenuUi.Muted,
            AshenUi.Rule, AshenUi.Selection, MenuUi.Background
        };
        [SerializeField, Range(.3f, .85f)] private float labelRadius = .64f;
        [SerializeField, Range(0, 1)] private float winnerLighten = .35f;
        [SerializeField, Range(0, 1)] private float loserDarken = .55f;
        [SerializeField, Range(0, 1)] private float loserLabelAlpha = .45f;
        public float LabelRadius => labelRadius;
        public float WinnerLighten => winnerLighten;
        public float LoserDarken => loserDarken;
        public float LoserLabelAlpha => loserLabelAlpha;
        public Color ColorOf(int index) => colors == null || colors.Length == 0 ? Color.white : colors[(index % colors.Length + colors.Length) % colors.Length];
    }
}
