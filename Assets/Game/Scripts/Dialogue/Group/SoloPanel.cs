using Bindings = DarkFantasy.UI.ControlBindings;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Dialogue
{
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
            root = UiPrefabLibrary.Instantiate("Dialogue/Panel", parent);
            root.name = "Solo panel";
            caption = new CaptionBox(root, 22, 30);
            list = new ChoiceList(root, MaxRows, 0, 26, 18);
            bar = new ButtonBar(root, 1, 22, 18);
            Hide();
        }

        public void Hide() => root.gameObject.SetActive(false);
        public int RowAt(Vector2 point) => Visible ? list.RowAt(point) : -1;
        public bool LeaveHit(Vector2 point) => Visible && bar.ButtonAt(point) == 0;

        public void Render(SoloNodeMsg node, int selection, int visibleLength, bool escapeAdvances)
        {
            root.gameObject.SetActive(true);
            caption.Set(node.Waiting?UiLanguage.Text("Вы","You"):node.Speaker, node.Text, visibleLength);
            int count = node.Waiting ? 0 : Mathf.Min(node.Choices.Length, MaxRows);
            list.SetVisibleCount(count);
            for (int i = 0; i < count; i++)
                list.Set(i, (i == selection ? "› " : string.Empty) + (i + 1) + ". " + node.Choices[i].Text,
                    string.Empty, i == selection ? RowState.Selected : RowState.Normal, Color.clear);
            var leaveKey = Bindings.Back == Key.Escape && escapeAdvances ? Key.Backspace : Bindings.Back;
            bar.Buttons[0].Set(UiLanguage.Text("Выйти  [","Leave  [") + Bindings.Name(leaveKey) + "]", true, true, false);
            bar.SetHint(visibleLength < (node.Text?.Length ?? 0) ? Bindings.Name(Bindings.MenuConfirm) + UiLanguage.Text(" · показать реплику"," · show full line")
                : node.Waiting ? Bindings.Name(Bindings.MenuConfirm) + UiLanguage.Text(" · продолжить"," · continue") : Bindings.MenuNavigation + UiLanguage.Text(" · выбрать    "," · choose    ") + Bindings.Name(Bindings.MenuConfirm) + UiLanguage.Text(" · ответить"," · answer"));
        }
    }
}
