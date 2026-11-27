using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    [DisallowMultipleComponent]
    public sealed class UiKeycap : MonoBehaviour
    {
        [Header("Binding")]
        [SerializeField] private ControlBindings.Action action = ControlBindings.Action.MenuConfirm;
        [SerializeField] private Key fallback = Key.Enter;
        [SerializeField] private bool mouseBinding;
        [SerializeField, Range(0, 2)] private int mouseFallback;
        [SerializeField] private Text label;
        private int shownControl = -1;
        private bool resolvedLabel;

        // HUD models already resolve an action through ControlBindings (including context-dependent actions).
        public void SetResolvedLabel(string value)
        {
            resolvedLabel = true;
            if (label != null) label.text = value ?? string.Empty;
        }

        public void Bind(ControlBindings.Action value, Key defaultKey)
        {
            resolvedLabel = false; action = value; fallback = defaultKey; mouseBinding = false; shownControl = -1; Refresh();
        }

        public void BindMouse(ControlBindings.Action value, int defaultButton)
        {
            resolvedLabel = false; action = value; mouseBinding = true; mouseFallback = Mathf.Clamp(defaultButton, 0, 2);
            shownControl = -1; Refresh();
        }

        private void OnEnable() { shownControl = -1; Refresh(); }
        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            if (label == null || resolvedLabel) return;
            int control = mouseBinding ? ControlBindings.MouseFor(action, mouseFallback) : (int)ControlBindings.KeyFor(action, fallback);
            if (control == shownControl) return;
            shownControl = control;
            label.text = mouseBinding ? ControlBindings.MouseName(control) : ControlBindings.Name((Key)control);
        }
    }
}
