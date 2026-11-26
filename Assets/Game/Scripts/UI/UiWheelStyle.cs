using UnityEngine;

namespace DarkFantasy.UI
{
    [DisallowMultipleComponent]
    public sealed class UiWheelStyle : MonoBehaviour
    {
        [Header("Answer colors")]
        [SerializeField] private Color[] colors =
        {
            new Color(.55f, .30f, .27f), new Color(.30f, .43f, .55f), new Color(.40f, .52f, .31f),
            new Color(.58f, .47f, .25f), new Color(.46f, .33f, .54f), new Color(.31f, .50f, .50f)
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
