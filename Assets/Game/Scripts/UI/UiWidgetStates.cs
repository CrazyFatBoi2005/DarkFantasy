using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace DarkFantasy.UI
{
    public enum UiWidgetState { Normal, Focused, Selected, Disabled, Success, Error }

    [DisallowMultipleComponent]
    public sealed class UiWidgetStates : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [Header("Targets")]
        [SerializeField] private Image backing;
        [SerializeField] private Text primary;
        [SerializeField] private Text secondary;
        [Header("Shared states")]
        [SerializeField] private Color normalFill = new Color(.035f, .032f, .030f, .94f);
        [SerializeField] private Color focusedFill = new Color(.11f, .095f, .075f, .96f);
        [SerializeField] private Color selectedFill = new Color(.17f, .125f, .065f, .98f);
        [SerializeField] private Color primaryInk = new Color32(241, 230, 204, 255);
        [SerializeField] private Color secondaryInk = new Color32(189, 186, 169, 255);
        [SerializeField] private Color accentInk = new Color32(219, 168, 97, 255);
        [SerializeField] private Color successInk = new Color(.62f, .72f, .48f);
        [SerializeField] private Color errorInk = new Color(.80f, .45f, .36f);
        private UiWidgetState requested;
        private bool hovered, selected;
        private Selectable control;
        private Color? contentInk, contentSecondary;
        public void SetContentTints(Color primaryColor, Color secondaryColor)
        {
            contentInk = primaryColor; contentSecondary = secondaryColor; Render();
        }
        private void Awake() => control = GetComponent<Selectable>();
        private void LateUpdate() => Render();
        public void OnPointerEnter(PointerEventData data) { hovered = true; Render(); }
        public void OnPointerExit(PointerEventData data) { hovered = false; Render(); }
        public void OnSelect(BaseEventData data) { selected = true; Render(); }
        public void OnDeselect(BaseEventData data) { selected = false; Render(); }
        private void OnDisable() { hovered = selected = false; }

        public void Apply(UiWidgetState state)
        {
            requested = state; Render();
        }

        private void Render()
        {
            var state = control != null && !control.interactable ? UiWidgetState.Disabled
                : requested == UiWidgetState.Normal && (hovered || selected) ? UiWidgetState.Focused : requested;
            Color fill = state == UiWidgetState.Selected ? selectedFill : state == UiWidgetState.Focused ? focusedFill : normalFill;
            Color ink = state == UiWidgetState.Success ? successInk : state == UiWidgetState.Error ? errorInk
                : state == UiWidgetState.Selected ? accentInk : state == UiWidgetState.Disabled ? secondaryInk : primaryInk;
            if (state == UiWidgetState.Disabled) fill.a *= .6f;
            if (backing != null) backing.color = fill;
            if (primary != null) primary.color = contentInk ?? ink;
            if (secondary != null) secondary.color = contentSecondary ?? secondaryInk;
        }
    }
}
