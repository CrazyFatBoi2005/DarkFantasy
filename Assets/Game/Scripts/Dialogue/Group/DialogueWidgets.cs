using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    internal enum RowState { Normal, Selected, Dim, Winner, Loser }

    internal sealed class ChoiceList
    {
        private sealed class Row
        {
            public RectTransform Rect;
            public Image Bar;
            public Text Choice, Voters;
            public UiWidgetStates States;
        }

        private readonly Row[] rows;
        private readonly UiChoiceViewport viewport;
        private int selected=-1;
        public RectTransform Root { get; }
        public int Capacity => rows.Length;

        public ChoiceList(Transform parent, int capacity, float votersWidth, int choiceSize, int votersSize, bool scroll = false)
        {
            Root = UiPrefabLibrary.Instantiate(scroll ? "ScrollContent" : "Dialogue/ChoiceViewport", parent);
            Root.name = "Choices";
            var scrollRect = scroll ? parent.GetComponentInParent<ScrollRect>() : Root.GetComponent<ScrollRect>();
            viewport = scrollRect.GetComponent<UiChoiceViewport>() ?? scrollRect.gameObject.AddComponent<UiChoiceViewport>();
            var content = scroll ? Root : scrollRect.content;
            rows = new Row[capacity];
            for (int i = 0; i < capacity; i++)
            {
                var rect = UiPrefabLibrary.Instantiate("Dialogue/ChoiceRow", content);
                rect.name = "Answer " + (i + 1);
                var row = new Row
                {
                    Rect = rect, Bar = UiPrefabLibrary.Require<Image>(rect, "Bar"),
                    Choice = UiPrefabLibrary.Require<Text>(rect, "Text"), Voters = UiPrefabLibrary.Require<Text>(rect, "Voters"),
                    States = rect.GetComponent<UiWidgetStates>()
                };
                row.Voters.gameObject.SetActive(votersWidth > 0f);
                rows[i] = row;
            }
        }

        public void SetVisibleCount(int count)
        {
            Root.gameObject.SetActive(count>0);
            for (int i = 0; i < rows.Length; i++) rows[i].Rect.gameObject.SetActive(i < count);
        }

        public void Set(int index, string choice, string voters, RowState state, Color barColor)
        {
            var row = rows[index]; bool changed=row.Choice.text!=choice; row.Choice.text = choice; row.Voters.text = voters ?? string.Empty;
            row.States.Apply(state == RowState.Selected || state == RowState.Winner ? UiWidgetState.Selected
                : state == RowState.Dim || state == RowState.Loser ? UiWidgetState.Disabled : UiWidgetState.Normal);
            row.Bar.color = barColor;
            if ((state is RowState.Selected or RowState.Winner) && (index != selected || changed))
            {
                selected = index;
                viewport.Show(row.Rect);
            }
        }

        public int RowAt(Vector2 screenPoint)
        {
            if(viewport!=null && !DialogueUi.Hit(Root,screenPoint))return -1;
            for (int i = 0; i < rows.Length; i++) if (DialogueUi.Hit(rows[i].Rect, screenPoint)) return i;
            return -1;
        }
    }

    internal sealed class BarButton
    {
        public RectTransform Rect;
        public Image Back;
        public Text Label;
        public UiWidgetStates States;
        public Button Input;

        public void Set(string text, bool visible, bool enabled, bool emphasised)
        {
            Rect.gameObject.SetActive(visible);
            if (!visible) return;
            Label.text = text; Input.interactable = enabled;
            States.Apply(!enabled ? UiWidgetState.Disabled : emphasised ? UiWidgetState.Selected : UiWidgetState.Normal);
        }

        public bool Hit(Vector2 screenPoint) => Input.interactable && DialogueUi.Hit(Rect, screenPoint);
    }

    internal sealed class ButtonBar
    {
        public RectTransform Root { get; }
        public BarButton[] Buttons { get; }
        private readonly Text hint;
        private readonly RectTransform cancelRoot, cancelFill;
        private readonly Text cancelLabel;

        public ButtonBar(Transform parent, int buttons, int labelSize, int hintSize, bool withCancel = false, float[] weights = null)
        {
            Root = UiPrefabLibrary.Instantiate("Dialogue/Footer", parent);
            Root.name = "Controls";
            if(parent.GetComponent<LayoutGroup>()==null)UiLayout.Stretch(Root);
            var row = Root.Find("Buttons");
            Buttons = new BarButton[buttons];
            for (int i = 0; i < buttons; i++)
            {
                var rect = UiPrefabLibrary.Instantiate("Button", row);
                rect.name = "Button " + (i + 1);
                Buttons[i] = new BarButton
                {
                    Rect = rect, Back = rect.GetComponent<Image>(), Input = rect.GetComponent<Button>(),
                    Label = UiPrefabLibrary.Require<Text>(rect, "Label"), States = rect.GetComponent<UiWidgetStates>()
                };
            }
            hint = UiPrefabLibrary.Require<Text>(row, "Hint");
            if (withCancel)
            {
                cancelRoot = UiPrefabLibrary.Instantiate("Dialogue/CancelControl", row);
                cancelFill = UiPrefabLibrary.Require<RectTransform>(cancelRoot, "Fill");
                cancelLabel = UiPrefabLibrary.Require<Text>(cancelRoot, "Label");
            }
            hint.transform.SetAsLastSibling();
        }

        public void SetHint(string text) { hint.text = text; hint.gameObject.SetActive(!string.IsNullOrEmpty(text)); }

        public void SetCancel(string text, float progress)
        {
            if (cancelRoot == null) return;
            cancelLabel.text = text;
            cancelFill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
            cancelFill.offsetMin = cancelFill.offsetMax = Vector2.zero;
        }

        public bool CancelHit(Vector2 screenPoint) => cancelRoot != null && DialogueUi.Hit(cancelRoot, screenPoint);
        public int ButtonAt(Vector2 screenPoint)
        {
            for (int i = 0; i < Buttons.Length; i++) if (Buttons[i].Hit(screenPoint)) return i;
            return -1;
        }
    }

    internal sealed class CaptionBox
    {
        public RectTransform Root { get; }
        private readonly Text speaker, body;

        public CaptionBox(Transform parent, int speakerSize, int bodySize)
        {
            Root = DialogueUi.InlineCaption(parent);
            speaker = UiPrefabLibrary.Require<Text>(Root, "Content/Speaker");
            body = UiPrefabLibrary.Require<Text>(Root, "Content/Text");
        }

        public void Set(string speakerName, string text, int visibleLength = int.MaxValue)
        {
            speaker.text = (speakerName ?? string.Empty).ToUpperInvariant();
            speaker.gameObject.SetActive(speaker.text.Length > 0);
            DialogueVoicePlayer.SetVisibleText(body, text, visibleLength);
        }
    }
}
