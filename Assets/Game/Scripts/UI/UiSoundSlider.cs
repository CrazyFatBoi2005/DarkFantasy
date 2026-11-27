using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>Plays one cue when a player commits a new slider value.</summary>
    public sealed class UiSoundSlider : Slider
    {
        private int? activePointer;
        private float startValue;

        public override void OnPointerDown(PointerEventData eventData)
        {
            // Slider changes its value during pointer-down when the player clicks the track.
            if (!activePointer.HasValue && eventData.button == PointerEventData.InputButton.Left
                && IsActive() && IsInteractable())
            {
                activePointer = eventData.pointerId;
                startValue = value;
            }
            base.OnPointerDown(eventData);
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);
            if (activePointer != eventData.pointerId || eventData.button != PointerEventData.InputButton.Left) return;
            activePointer = null;
            if (IsActive() && IsInteractable()) PlayChange(startValue);
        }

        public override void OnMove(AxisEventData eventData)
        {
            float previous = value;
            var selected = eventData.selectedObject;
            base.OnMove(eventData);
            if (selected != eventData.selectedObject) UiAudio.Play(UiCue.Select, .18f);
            if (!activePointer.HasValue) PlayChange(previous);
        }

        protected override void OnDisable()
        {
            activePointer = null;
            base.OnDisable();
        }

        private void PlayChange(float previous)
        {
            if (!Mathf.Approximately(value, previous)) UiAudio.Play(UiCue.Adjust, .18f);
        }
    }
}
