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
        [SerializeField] private Graphic focusFrame;
        [Header("Shared states")]
        [SerializeField] private Color normalFill = Color.white;
        [SerializeField] private Color focusedFill = Color.white;
        [SerializeField] private Color selectedFill = Color.white;
        [SerializeField] private Color primaryInk = GameplayHudView.Bone;
        [SerializeField] private Color secondaryInk = GameplayHudView.Ash;
        [SerializeField] private Color accentInk = GameplayHudView.Bone;
        [SerializeField] private Color successInk = AshenUi.Moss;
        [SerializeField] private Color errorInk = AshenUi.Rust;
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
        public void OnSelect(BaseEventData data)
        {
            selected = true;
            Render();
            if (data is AxisEventData && control != null && control.IsInteractable()) UiAudio.Play(UiCue.Select, .18f);
        }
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
            if (focusFrame != null)
                focusFrame.color = state == UiWidgetState.Focused || state == UiWidgetState.Selected ? primaryInk : Color.clear;
            if (primary != null) primary.color = contentInk ?? ink;
            if (secondary != null) secondary.color = contentSecondary ?? secondaryInk;
        }
    }
}
