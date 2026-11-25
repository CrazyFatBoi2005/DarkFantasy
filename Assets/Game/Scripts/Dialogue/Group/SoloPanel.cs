using Bindings = DarkFantasy.UI.ControlBindings;
using UnityEngine;

namespace DarkFantasy.Dialogue
{
    /// <summary>Private panel of the one Solo participant. Observers never get this view, only world labels.</summary>
    internal sealed class SoloPanel
    {
        public const int MaxRows = 8;
        private readonly RectTransform root;
        private readonly CaptionBox caption;
        private readonly ChoiceList list;
        private readonly ButtonBar bar;

        public bool Visible => root.gameObject.activeSelf;

        public SoloPanel(Transform parent)
        {
            root = DialogueUi.Rect("Solo panel", parent);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, 0f);
            root.sizeDelta = new Vector2(1180f, 100f); root.anchoredPosition = new Vector2(0f, 24f);
            DialogueUi.VerticalLayout(root, new RectOffset(0, 0, 0, 0), 8f, true);
            caption = new CaptionBox(root, 22, 30);
            list = new ChoiceList(root, MaxRows, 0f, 26, 20);
            bar = new ButtonBar(root, 1, 22, 20);
            Hide();
        }

        public void Hide() => root.gameObject.SetActive(false);
        public int RowAt(Vector2 point) => Visible ? list.RowAt(point) : -1;
        public bool LeaveHit(Vector2 point) => Visible && bar.ButtonAt(point) == 0;

        public void Render(SoloNodeMsg node, int selection, int visibleLength = int.MaxValue)
        {
            root.gameObject.SetActive(true);
            caption.Set(node.Speaker, node.Text, visibleLength);
            int count = node.Waiting ? 0 : Mathf.Min(node.Choices.Length, MaxRows);
            list.SetVisibleCount(count);
            for (int i = 0; i < count; i++)
            {
                bool picked = i == selection;
                list.Set(i, (picked ? "› " : "") + (i + 1) + ". " + node.Choices[i].Text, "", picked ? RowState.Selected : RowState.Normal, Color.clear);
            }
            bar.Buttons[0].Set($"Leave conversation  ({Bindings.Name(Bindings.Back)})", true, true, false);
            if (visibleLength < (node.Text?.Length ?? 0))
            {
                bar.SetHint($"{Bindings.Name(Bindings.MenuConfirm)} / click — show full line · {Bindings.Name(Bindings.Back)} — leave");
                return;
            }
            bar.SetHint(node.Waiting ? "You are speaking…" : $"{Bindings.MenuNavigation} / mouse — select · {Bindings.Name(Bindings.MenuConfirm)}, number, click — answer");
        }
    }
}
