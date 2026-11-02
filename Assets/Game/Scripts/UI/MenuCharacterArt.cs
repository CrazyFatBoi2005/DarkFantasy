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
        private float restingOpacity = 0.62f;
        [SerializeField, Range(0f, 0.08f), Tooltip("Maximum growth when this choice is focused.")]
        private float focusGrowth = 0.035f;
        [SerializeField, Range(0.3f, 0.85f), Tooltip("Unselected choice size relative to its selected illustration.")]
        private float restingScale = 0.55f;
        RawImage art;
        Material focusMaterial;
        Text choiceLabel;
        RectTransform artRect;
        Vector2 home;
        Button choice;
        bool focused;
        float blend, phase;

        public void Bind(RawImage image)
        {
            art = image;
            artRect = image.rectTransform;
            home = artRect.anchoredPosition;
            choice = GetComponent<Button>();
            phase = GetComponent<RectTransform>().anchoredPosition.x * 0.004f;
            choiceLabel = choice != null ? choice.GetComponentInChildren<Text>() : null;
            var shader = Resources.Load<Shader>("MenuArtFocus");
            if (shader != null)
            {
                focusMaterial = new Material(shader) { name = "Menu character focus", hideFlags = HideFlags.HideAndDontSave };
                art.material = focusMaterial;
            }
            blend = choice == null ? 1f : 0f;
            Draw(0f, choice == null || choice.IsInteractable());
        }
        public void OnPointerEnter(PointerEventData _)
        {
            if (choice == null || !choice.IsInteractable()) return;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
            else Activate();
        }
        public void OnPointerExit(PointerEventData _) { }
        public void OnSelect(BaseEventData _) => Activate();
        // Keep the last card emphasized while its name/code field is being edited.
        public void OnDeselect(BaseEventData _) { }
        void Activate()
        {
            if (choice == null || !choice.IsInteractable()) return;
            foreach (var sibling in transform.parent.GetComponentsInChildren<MenuCharacterArt>())
            {
                if (sibling.choice == null) continue;
                sibling.focused = sibling == this;
                if (!Application.isPlaying)
                {
                    sibling.blend = sibling.focused ? 1f : 0f;
                    sibling.Draw(0f, sibling.choice.IsInteractable());
                }
            }
        }
        void Update()
        {
            if (art == null) return;
            bool usable = choice == null || choice.IsInteractable();
            float target = usable && (choice == null || focused) ? 1f : 0f;
            blend = Mathf.Lerp(blend, target, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            Draw(Time.unscaledTime, usable);
        }
        void Draw(float time, bool usable)
        {
            float wave = Mathf.Sin(time * 1.7f + phase);
            artRect.anchoredPosition = home + Vector2.up * wave * bobPixels * (1f + blend);
            artRect.localRotation = Quaternion.Euler(0f, 0f, wave * (0.3f + blend * 0.7f));
            float scale = choice == null ? 1f : Mathf.Lerp(restingScale, 1f + focusGrowth, blend);
            artRect.localScale = Vector3.one * scale;
            float alpha = choice == null ? 0.72f : usable ? Mathf.Lerp(restingOpacity, 0.95f, blend) : 0.22f;
            art.color = new Color(1f, 1f, 1f, alpha);
            if (focusMaterial != null) focusMaterial.SetFloat("_Saturation", choice == null ? 1f : blend);
            if (choiceLabel != null) choiceLabel.color = Color.Lerp(new Color(0.48f, 0.48f, 0.48f), MenuUi.Gold, blend);
        }
        void OnDestroy()
        {
            if (focusMaterial == null) return;
            if (Application.isPlaying) Destroy(focusMaterial);
            else DestroyImmediate(focusMaterial);
        }
#if UNITY_EDITOR
        public void RenderReviewFrame(float time, bool active, bool instant = false)
        {
            if (art == null) return;
            float target = active ? 1f : 0f;
            blend = instant ? target : Mathf.Lerp(blend, target, 1f - Mathf.Exp(-12f / 12f));
            Draw(time, choice == null || choice.IsInteractable());
        }
#endif
    }
}
