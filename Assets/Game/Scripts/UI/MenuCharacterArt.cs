using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>Shared pointer/keyboard response for the approved low-poly menu PNGs.</summary>
    public sealed class MenuCharacterArt : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField, Range(0f, 8f), Tooltip("Idle movement in canvas design pixels.")]
        private float bobPixels = 2.5f;
        [SerializeField, Range(0.2f, 1f), Tooltip("Illustration opacity before focus or hover.")]
        private float restingOpacity = 0.72f;
        [SerializeField, Range(0f, 0.08f), Tooltip("Maximum growth when this choice is focused.")]
        private float focusGrowth = 0.035f;
        RawImage art;
        RectTransform artRect;
        Vector2 home;
        Button choice;
        bool hovering, focused;
        float blend, phase;

        public void Bind(RawImage image)
        {
            art = image;
            artRect = image.rectTransform;
            home = artRect.anchoredPosition;
            choice = GetComponent<Button>();
            phase = GetComponent<RectTransform>().anchoredPosition.x * 0.004f;
            art.color = new Color(1f, 1f, 1f, restingOpacity);
        }
        public void OnPointerEnter(PointerEventData _) => hovering = true;
        public void OnPointerExit(PointerEventData _) => hovering = false;
        public void OnSelect(BaseEventData _) => focused = true;
        public void OnDeselect(BaseEventData _) => focused = false;
        void Update()
        {
            if (art == null) return;
            bool usable = choice == null || choice.IsInteractable();
            float target = usable && (hovering || focused) ? 1f : 0f;
            blend = Mathf.Lerp(blend, target, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            Draw(Time.unscaledTime, usable);
        }
        void Draw(float time, bool usable)
        {
            float wave = Mathf.Sin(time * 1.7f + phase);
            artRect.anchoredPosition = home + Vector2.up * wave * bobPixels * (1f + blend);
            artRect.localRotation = Quaternion.Euler(0f, 0f, wave * (0.3f + blend * 0.7f));
            artRect.localScale = Vector3.one * (1f + blend * focusGrowth);
            art.color = new Color(1f, 1f, 1f, usable ? Mathf.Lerp(restingOpacity, 0.95f, blend) : 0.22f);
        }
#if UNITY_EDITOR
        public void RenderReviewFrame(float time, bool active)
        {
            if (art == null) return;
            blend = active ? 1f : 0f;
            Draw(time, choice == null || choice.IsInteractable());
        }
#endif
    }
}
