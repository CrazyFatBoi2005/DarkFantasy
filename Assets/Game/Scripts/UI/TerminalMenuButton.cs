using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>Selection and hover use the same terminal highlight for keyboard and pointer users.</summary>
    public sealed class TerminalMenuButton : Button
    {
        public override void OnMove(AxisEventData eventData)
        {
            var selected = eventData.selectedObject;
            base.OnMove(eventData);
            if (selected != eventData.selectedObject) UiAudio.Play(UiCue.Select, .18f);
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            var label = GetComponentInChildren<Text>();
            if (label != null)
                label.color = state == SelectionState.Disabled ? MenuUi.Muted :
                    state == SelectionState.Normal ? MenuUi.Ivory : MenuUi.Gold;
        }
    }
}
