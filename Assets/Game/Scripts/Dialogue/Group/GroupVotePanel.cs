using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    /// <summary>What the local player has done this round. Purely presentational; the server decides everything.</summary>
    internal struct LocalVoteView
    {
        public int Selection;       // highlighted choice, -1 none
        public bool Sent;           // confirm pressed, server has not answered yet
        public string Rejection;    // last server refusal, shown until the next press
        public float CancelProgress; // 0..1 of the Esc hold
    }

    /// <summary>Vote panel: line, choices with their voters, counter, confirm state and the Charisma hint.</summary>
    internal sealed class GroupVotePanel
    {
        public const int MaxRows = 6;
        private readonly RectTransform root;
        private readonly Text speaker, line, counter, status, hint, keys, banner;
        private readonly Text[] choiceText = new Text[MaxRows], voterText = new Text[MaxRows];
        private readonly StringBuilder builder = new StringBuilder();

        public bool Visible => root.gameObject.activeSelf;
        public GroupVotePanel(Transform parent)
        {
            root = DialogueUi.Rect("Group vote panel", parent);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, 0f);
            root.sizeDelta = new Vector2(1000f, 580f); root.anchoredPosition = new Vector2(0f, 24f);
            DialogueUi.Box(root, DialogueUi.Backdrop);
            speaker = DialogueUi.Label(DialogueUi.At("Speaker", root, 24, 12, 952, 34), 26, DialogueUi.Accent, TextAnchor.MiddleLeft, false);
            line = DialogueUi.Label(DialogueUi.At("Line", root, 24, 50, 952, 110), 24, DialogueUi.Ink);
            for (int i = 0; i < MaxRows; i++)
            {
                float y = 168 + i * 46;
                choiceText[i] = DialogueUi.Label(DialogueUi.At("Choice " + i, root, 24, y, 570, 44), 22, DialogueUi.Ink, TextAnchor.MiddleLeft);
                voterText[i] = DialogueUi.Label(DialogueUi.At("Voters " + i, root, 600, y, 376, 44), 18, DialogueUi.Dim, TextAnchor.MiddleLeft);
            }
            counter = DialogueUi.Label(DialogueUi.At("Counter", root, 24, 452, 400, 30), 22, DialogueUi.Ink, TextAnchor.MiddleLeft, false);
            status = DialogueUi.Label(DialogueUi.At("Status", root, 430, 452, 546, 30), 20, DialogueUi.Dim, TextAnchor.MiddleRight, false);
            hint = DialogueUi.Label(DialogueUi.At("Charisma", root, 24, 488, 952, 30), 20, DialogueUi.Accent, TextAnchor.MiddleLeft, false);
            keys = DialogueUi.Label(DialogueUi.At("Keys", root, 24, 530, 952, 30), 17, DialogueUi.Dim, TextAnchor.MiddleLeft, false);
            banner = DialogueUi.Label(DialogueUi.At("Banner", root, 24, 168, 952, 270), 30, DialogueUi.Ink, TextAnchor.MiddleCenter);
            Hide();
        }

        public void Hide() => root.gameObject.SetActive(false);

        public void Render(GroupSnapshot s, ulong localId, LocalVoteView local)
        {
            root.gameObject.SetActive(true);
            speaker.text = s.NodeSpeaker; line.text = s.Line;
            bool voting = s.Kind == GroupPhase.Voting;
            bool showRows = voting || s.Kind == GroupPhase.Line;
            banner.gameObject.SetActive(!showRows);
            for (int i = 0; i < MaxRows; i++)
            {
                bool on = showRows && i < s.Choices.Length;
                choiceText[i].gameObject.SetActive(on); voterText[i].gameObject.SetActive(on);
                if (!on) continue;
                bool picked = local.Selection == i && voting;
                choiceText[i].text = (picked ? "> " : "   ") + (i + 1) + ". " + s.Choices[i].Text;
                choiceText[i].color = picked ? DialogueUi.Accent : DialogueUi.Ink;
                voterText[i].text = voting ? VotersOf(s, i) : "";
            }
            int voted = 0, weight = 1;
            foreach (var v in s.Voters) { if (v.Pick >= 0) voted++; if (v.ClientId == localId) weight = Mathf.Max(1, v.Weight); }
            bool charisma = voting && weight > 1;
            // The counter counts players, never weight: a Charisma vote is still one voter.
            counter.text = voting ? DialogueTexts.Voted(voted, s.Voters.Length) : "";
            status.text = voting ? StatusText(s, localId, local) : "";
            hint.text = charisma ? DialogueTexts.CharismaHint : "";
            keys.text = voting
                ? "↑↓ / 1–" + Mathf.Min(MaxRows, s.Choices.Length) + " — выбор · Enter — подтвердить · удерживайте Esc — прервать для всех" +
                  (local.CancelProgress > 0f ? "  [" + Mathf.RoundToInt(local.CancelProgress * 100f) + "%]" : "")
                : "удерживайте Esc — прервать для всех" + (local.CancelProgress > 0f ? "  [" + Mathf.RoundToInt(local.CancelProgress * 100f) + "%]" : "");
            if (!showRows) banner.text = BannerText(s);
        }

        private string VotersOf(GroupSnapshot s, int choice)
        {
            builder.Clear();
            foreach (var v in s.Voters)
            {
                if (v.Pick != choice) continue;
                if (builder.Length > 0) builder.Append(", ");
                builder.Append("● ").Append(v.Name); if (v.Weight > 1) builder.Append(" (вес ").Append(v.Weight).Append(')');
            }
            return builder.ToString();
        }

        private static string StatusText(GroupSnapshot s, ulong localId, LocalVoteView local)
        {
            foreach (var v in s.Voters)
                if (v.ClientId == localId && v.Pick >= 0) return "Голос принят сервером — ждём остальных";
            if (local.Sent) return "Голос отправлен, ждём подтверждения сервера…";
            if (!string.IsNullOrEmpty(local.Rejection)) return local.Rejection;
            return local.Selection < 0 ? "Выберите ответ" : "Нажмите Enter, чтобы подтвердить";
        }

        private static string BannerText(GroupSnapshot s)
        {
            string chosen = s.ChosenIndex >= 0 && s.ChosenIndex < s.Choices.Length ? s.Choices[s.ChosenIndex].Text : "";
            switch (s.Kind)
            {
                case GroupPhase.Unanimous: return "Единогласие\n\n" + DialogueTexts.Chosen(chosen);
                case GroupPhase.ChosenLine: return "<color=#ecb860>" + s.ResultSpeakerName + "</color>\n\n" + chosen;
                default: return "";
            }
        }
    }
}
