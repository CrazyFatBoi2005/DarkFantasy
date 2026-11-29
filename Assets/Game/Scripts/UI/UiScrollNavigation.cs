using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    [DisallowMultipleComponent, RequireComponent(typeof(ScrollRect))]
    public sealed class UiScrollNavigation : MonoBehaviour
    {
        [SerializeField] private bool useMenuNavigation;
        [SerializeField, Min(16f)] private float stepPixels = 70;
        private ScrollRect scroll;
        private void Awake() => scroll = GetComponent<ScrollRect>();

        private void Update()
        {
            if (!useMenuNavigation || AdaptiveMainMenu.IsOpen || scroll == null || scroll.content == null) return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            float overflow = scroll.content.rect.height - scroll.viewport.rect.height;
            if (overflow <= 0) return;
            float direction = keyboard[ControlBindings.MenuNext].wasPressedThisFrame ? -1
                : keyboard[ControlBindings.MenuPrevious].wasPressedThisFrame ? 1 : 0;
            if (direction != 0) scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + direction * stepPixels / overflow);
        }
    }
}
