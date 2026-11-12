using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    /// <summary>Private panel of the one Solo participant. Observers never get this view, only world labels.</summary>
    internal sealed class SoloPanel
    {
        private readonly RectTransform root;
        private readonly Text speaker, body;
        private readonly StringBuilder builder = new StringBuilder();
        public bool Visible => root.gameObject.activeSelf;

        public SoloPanel(Transform parent)
        {
            root = DialogueUi.Rect("Solo panel", parent);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, 0f);
            root.sizeDelta = new Vector2(1000f, 420f); root.anchoredPosition = new Vector2(0f, 24f);
            DialogueUi.Box(root, DialogueUi.Backdrop);
            speaker = DialogueUi.Label(DialogueUi.At("Speaker", root, 24, 12, 952, 34), 26, DialogueUi.Accent, TextAnchor.MiddleLeft, false);
            body = DialogueUi.Label(DialogueUi.At("Body", root, 24, 52, 952, 356), 24, DialogueUi.Ink);
            Hide();
        }

        public void Hide() => root.gameObject.SetActive(false);

        public void Render(SoloNodeMsg node, int selection)
        {
            root.gameObject.SetActive(true);
            speaker.text = node.Speaker;
            builder.Clear().Append(node.Text).Append("\n\n");
            if (!node.Waiting)
            {
                for (int i = 0; i < node.Choices.Length; i++)
                    builder.Append(i == selection ? "> " : "   ").Append(i + 1).Append(". ").Append(node.Choices[i].Text).Append('\n');
                builder.Append("\n↑↓ — выбор · Enter — ответ · Esc — закончить");
            }
            body.text = builder.ToString();
        }
    }
}
