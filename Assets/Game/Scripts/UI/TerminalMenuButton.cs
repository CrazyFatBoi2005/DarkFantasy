using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>Selection and hover use the same terminal highlight for keyboard and pointer users.</summary>
    public sealed class TerminalMenuButton : Button
    {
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
