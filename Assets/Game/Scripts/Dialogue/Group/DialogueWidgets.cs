using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    internal enum RowState { Normal, Selected, Dim, Winner, Loser }

    /// <summary>
    /// A vertical list of answer strips: number and full answer text on the left, the people who picked it on the right.
    /// Strips grow with their text (long Russian answers wrap instead of being cut). All layout is done by uGUI layout
    /// groups; hit testing for the mouse is done by the caller with <see cref="RowAt"/>.
    /// </summary>
    internal sealed class ChoiceList
    {
        private sealed class Row
        {
            public RectTransform Rect, Bar;
            public Image Strip, BarImage;
            public Text Choice, Voters;
        }

        private readonly Row[] rows;
        public RectTransform Root { get; }
        public int Capacity => rows.Length;

        public ChoiceList(Transform parent, int capacity, float votersWidth, int choiceSize, int votersSize)
        {
            Root = DialogueUi.Rect("Choices", parent);
            DialogueUi.VerticalLayout(Root, new RectOffset(0, 0, 0, 0), 6f, false);
            rows = new Row[capacity];
            for (int i = 0; i < capacity; i++)
            {
                var row = new Row { Rect = DialogueUi.Rect("Answer " + (i + 1), Root) };
                row.Strip = DialogueUi.Paper(row.Rect, DialogueLook.Strip);
                DialogueUi.HorizontalLayout(row.Rect, new RectOffset(16, 18, 9, 9), 14f);
                // A thin bar at the left edge carries the colour of the matching wheel sector; the number carries the meaning.
                row.Bar = DialogueUi.Rect("Bar", row.Rect);
                row.BarImage = DialogueUi.Box(row.Bar, Color.clear);
                DialogueUi.Element(row.Bar, -1f, 6f, -1f);
                var choiceRect = DialogueUi.Rect("Text", row.Rect);
                row.Choice = DialogueUi.Label(choiceRect, choiceSize, DialogueLook.StripText, TextAnchor.MiddleLeft, true);
                row.Choice.verticalOverflow = VerticalWrapMode.Overflow;
                DialogueUi.Element(choiceRect, -1f, -1f, 1f);
                if (votersWidth > 0f)
                {
                    var votersRect = DialogueUi.Rect("Voters", row.Rect);
                    row.Voters = DialogueUi.Label(votersRect, votersSize, DialogueLook.StripDim, TextAnchor.MiddleRight, true);
                    row.Voters.verticalOverflow = VerticalWrapMode.Overflow;
                    DialogueUi.Element(votersRect, -1f, votersWidth, -1f);
                }
                rows[i] = row;
            }
        }

        public void SetVisibleCount(int count)
        {
            for (int i = 0; i < rows.Length; i++) rows[i].Rect.gameObject.SetActive(i < count);
        }

        public void Set(int index, string choice, string voters, RowState state, Color barColor)
        {
            var row = rows[index];
            row.Choice.text = choice;
            if (row.Voters != null) row.Voters.text = voters ?? "";
            Color back = DialogueLook.Strip, text = DialogueLook.StripText, dim = DialogueLook.StripDim;
            switch (state)
            {
                case RowState.Selected: back = DialogueLook.StripSelected; text = DialogueLook.StripSelectedText; dim = DialogueLook.SpeakerInk; break;
                case RowState.Winner: back = DialogueLook.StripSelected; text = DialogueLook.StripSelectedText; dim = DialogueLook.SpeakerInk; break;
                case RowState.Dim: back = new Color(DialogueLook.Strip.r, DialogueLook.Strip.g, DialogueLook.Strip.b, .6f); text = DialogueLook.StripDim; break;
                case RowState.Loser: back = new Color(DialogueLook.Strip.r, DialogueLook.Strip.g, DialogueLook.Strip.b, .55f); text = DialogueLook.StripDim; dim = DialogueLook.StripDim; break;
            }
            row.Strip.color = back; row.Choice.color = text;
            if (row.Voters != null) row.Voters.color = dim;
            row.BarImage.color = barColor;
        }

        /// <summary>Index of the visible strip under a screen point, or -1.</summary>
        public int RowAt(Vector2 screenPoint)
        {
            for (int i = 0; i < rows.Length; i++) if (DialogueUi.Hit(rows[i].Rect, screenPoint)) return i;
            return -1;
        }
    }

    /// <summary>One clickable button of a <see cref="ButtonBar"/>.</summary>
    internal sealed class BarButton
    {
        public RectTransform Rect;
        public Image Back;
        public Text Label;

        public void Set(string text, bool visible, bool enabled, bool emphasised)
        {
            Rect.gameObject.SetActive(visible);
            if (!visible) return;
            Label.text = text;
            Back.color = !enabled ? new Color(DialogueLook.Strip.r, DialogueLook.Strip.g, DialogueLook.Strip.b, .55f)
                : emphasised ? DialogueLook.StripSelected : DialogueLook.Strip;
            Label.color = !enabled ? DialogueLook.StripDim : emphasised ? DialogueLook.StripSelectedText : DialogueLook.StripText;
        }

        public bool Hit(Vector2 screenPoint) => DialogueUi.Hit(Rect, screenPoint);
    }

    /// <summary>
    /// A row of buttons, a line of keyboard hints and, optionally, a small dim "hold to cancel" control placed apart from
    /// the buttons. The cancel control is deliberately weaker than the main buttons and needs a held press: a fill shows
    /// how far the hold is. Everything is on the panel itself so nobody needs outside explanation.
    /// </summary>
    internal sealed class ButtonBar
    {
        public RectTransform Root { get; }
        public BarButton[] Buttons { get; }
        private readonly Text hint;
        private readonly RectTransform cancelRoot, cancelFill;
        private readonly Text cancelLabel;

        public ButtonBar(Transform parent, int buttons, int labelSize, int hintSize, bool withCancel = false, float[] weights = null)
        {
            Root = DialogueUi.Rect("Controls", parent);
            DialogueUi.VerticalLayout(Root, new RectOffset(0, 0, 0, 0), 6f, false);
            var row = DialogueUi.Rect("Buttons", Root);
            var layout = DialogueUi.HorizontalLayout(row, new RectOffset(0, 0, 0, 0), 8f);
            layout.childForceExpandWidth = true;
            Buttons = new BarButton[buttons];
            for (int i = 0; i < buttons; i++)
            {
                var rect = DialogueUi.Rect("Button " + (i + 1), row);
                var button = new BarButton { Rect = rect, Back = DialogueUi.Paper(rect, DialogueLook.Strip) };
                var labelRect = DialogueUi.Rect("Text", rect);
                button.Label = DialogueUi.Label(labelRect, labelSize, DialogueLook.StripText, TextAnchor.MiddleCenter, true);
                button.Label.verticalOverflow = VerticalWrapMode.Overflow;
                DialogueUi.VerticalLayout(rect, new RectOffset(10, 10, 8, 8), 0f, false);
                DialogueUi.Element(rect, 44f, -1f, weights != null && i < weights.Length ? weights[i] : 1f);
                Buttons[i] = button;
            }
            var hintRect = DialogueUi.Rect("Hint", Root);
            DialogueUi.Paper(hintRect, DialogueLook.Controls);
            DialogueUi.VerticalLayout(hintRect, new RectOffset(16, 16, 7, 8), 0f, false);
            var hintText = DialogueUi.Rect("Text", hintRect);
            hint = DialogueUi.Label(hintText, hintSize, DialogueLook.ControlsText, TextAnchor.MiddleCenter, true);
            hint.verticalOverflow = VerticalWrapMode.Overflow;
            if (!withCancel) return;
            var cancelRow = DialogueUi.Rect("Cancel row", Root);
            var cancelLayout = DialogueUi.HorizontalLayout(cancelRow, new RectOffset(0, 0, 4, 0), 0f);
            cancelLayout.childAlignment = TextAnchor.MiddleRight; cancelLayout.childForceExpandWidth = false; cancelLayout.childForceExpandHeight = false;
            cancelRoot = DialogueUi.Rect("Cancel", cancelRow);
            DialogueUi.Paper(cancelRoot, new Color(DialogueLook.Strip.r, DialogueLook.Strip.g, DialogueLook.Strip.b, .5f));
            var fillRect = DialogueUi.Rect("Fill", cancelRoot);
            fillRect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            fillRect.anchorMin = Vector2.zero; fillRect.anchorMax = new Vector2(0f, 1f); fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            DialogueUi.Box(fillRect, new Color(DialogueLook.Warning.r, DialogueLook.Warning.g, DialogueLook.Warning.b, .55f));
            cancelFill = fillRect;
            var cancelText = DialogueUi.Rect("Text", cancelRoot);
            cancelLabel = DialogueUi.Label(cancelText, Mathf.Max(14, labelSize - 5), DialogueLook.StripDim, TextAnchor.MiddleCenter, true);
            cancelLabel.verticalOverflow = VerticalWrapMode.Overflow;
            DialogueUi.VerticalLayout(cancelRoot, new RectOffset(12, 12, 5, 5), 0f, false);
            DialogueUi.Element(cancelRoot, 30f, 380f, -1f);
        }

        public void SetHint(string text) { hint.text = text; }

        /// <summary>Shows the dim cancel control with its hold progress (0..1).</summary>
        public void SetCancel(string text, float progress)
        {
            if (cancelRoot == null) return;
            cancelLabel.text = text;
            cancelFill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
            cancelFill.offsetMin = cancelFill.offsetMax = Vector2.zero;
        }

        public bool CancelHit(Vector2 screenPoint) => cancelRoot != null && DialogueUi.Hit(cancelRoot, screenPoint);

        /// <summary>Index of the visible button under a screen point, or -1.</summary>
        public int ButtonAt(Vector2 screenPoint)
        {
            for (int i = 0; i < Buttons.Length; i++) if (Buttons[i].Hit(screenPoint)) return i;
            return -1;
        }
    }

    /// <summary>A parchment caption: small speaker name over the spoken text. Rich text is off; names are plain text.</summary>
    internal sealed class CaptionBox
    {
        public RectTransform Root { get; }
        private readonly Text speaker, body;

        public CaptionBox(Transform parent, int speakerSize, int bodySize)
        {
            Root = DialogueUi.Rect("Caption", parent);
            DialogueUi.Paper(Root, DialogueLook.Paper);
            DialogueUi.VerticalLayout(Root, new RectOffset(30, 30, 14, 18), 4f, false);
            speaker = DialogueUi.Label(DialogueUi.Rect("Speaker", Root), speakerSize, DialogueLook.SpeakerInk, TextAnchor.MiddleLeft, true);
            body = DialogueUi.Label(DialogueUi.Rect("Text", Root), bodySize, DialogueLook.Ink, TextAnchor.UpperLeft, true);
            speaker.verticalOverflow = VerticalWrapMode.Overflow; body.verticalOverflow = VerticalWrapMode.Overflow;
        }

        public void Set(string speakerName, string text, int visibleLength = int.MaxValue)
        {
            string upper = string.IsNullOrEmpty(speakerName) ? "" : speakerName.ToUpperInvariant();
            speaker.text = upper; speaker.gameObject.SetActive(upper.Length > 0);
            DialogueVoicePlayer.SetVisibleText(body, text, visibleLength);
        }
    }
}
