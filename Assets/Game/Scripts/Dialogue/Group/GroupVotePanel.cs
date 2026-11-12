using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    /// <summary>What the local player has done this round. Purely presentational; the server decides everything.</summary>
    internal struct LocalVoteView
    {
        public int Selection;        // highlighted choice, -1 none
        public bool Sent;            // confirm pressed, server has not answered yet
        public string Rejection;     // last server refusal, shown until the next press
        public float CancelProgress; // 0..1 of the Backspace hold
        public bool CancelAsk;       // mouse cancel: waiting for the second click
        public bool ReducedMotion;
        public double Clock;         // unscaled seconds, only for the waiting dots
    }

    /// <summary>What a button press on a panel footer means.</summary>
    internal enum FooterAction { None, Confirm, AskCancel, ConfirmCancel, KeepTalking, ToggleMotion }

    /// <summary>
    /// Group panel: the line, every answer with its voters, the counter, who we are still waiting for and the controls.
    /// Everything is derived from the latest server snapshot plus the local selection.
    /// </summary>
    internal sealed class GroupVotePanel
    {
        public const int MaxRows = 6;
        private readonly RectTransform root;
        private readonly CaptionBox caption;
        private readonly ChoiceList list;
        private readonly RectTransform info;
        private readonly Text counter, status, charisma;
        private readonly ButtonBar bar;
        private readonly StringBuilder builder = new StringBuilder();

        public bool Visible => root.gameObject.activeSelf;

        public GroupVotePanel(Transform parent)
        {
            root = DialogueUi.Rect("Group vote panel", parent);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, 0f);
            root.sizeDelta = new Vector2(1180f, 100f); root.anchoredPosition = new Vector2(0f, 24f);
            DialogueUi.VerticalLayout(root, new RectOffset(0, 0, 0, 0), 8f, true);
            caption = new CaptionBox(root, 22, 30);
            list = new ChoiceList(root, MaxRows, 330f, 26, 20);
            info = DialogueUi.Rect("Info", root);
            DialogueUi.Paper(info, DialogueLook.Controls);
            DialogueUi.VerticalLayout(info, new RectOffset(18, 18, 8, 9), 2f, false);
            counter = Info("Counter", 24, DialogueLook.ControlsText);
            status = Info("Status", 21, DialogueLook.StripDim);
            charisma = Info("Charisma", 21, DialogueLook.Accent);
            bar = new ButtonBar(root, 3, 22, 20);
            Hide();
        }

        private Text Info(string name, int size, Color color)
        {
            var text = DialogueUi.Label(DialogueUi.Rect(name, info), size, color, TextAnchor.MiddleLeft, true);
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        public void Hide() => root.gameObject.SetActive(false);

        /// <summary>Row under the pointer, or -1.</summary>
        public int RowAt(Vector2 point) => Visible ? list.RowAt(point) : -1;

        public FooterAction ActionAt(Vector2 point, LocalVoteView local)
        {
            if (!Visible) return FooterAction.None;
            int button = bar.ButtonAt(point);
            if (button < 0) return FooterAction.None;
            if (local.CancelAsk) return button == 0 ? FooterAction.ConfirmCancel : button == 1 ? FooterAction.KeepTalking : FooterAction.None;
            return button == 0 ? FooterAction.Confirm : button == 1 ? FooterAction.AskCancel : FooterAction.ToggleMotion;
        }

        public void Render(GroupSnapshot s, ulong localId, LocalVoteView local)
        {
            root.gameObject.SetActive(true);
            var kind = s.Kind;
            bool voting = kind == GroupPhase.Voting, line = kind == GroupPhase.Line;
            bool chosen = kind == GroupPhase.ChosenLine, unanimous = kind == GroupPhase.Unanimous;
            string chosenText = s.ChosenIndex >= 0 && s.ChosenIndex < s.Choices.Length ? s.Choices[s.ChosenIndex].Text : "";

            // The chosen line itself is shown over the player who speaks it (see SoloObserverLabels), not here.
            caption.Root.gameObject.SetActive(!chosen);
            if (unanimous) caption.Set("Единогласие", DialogueTexts.Chosen(chosenText));
            else if (!chosen) caption.Set(s.NodeSpeaker, s.Line);

            bool rows = voting || line;
            int count = rows ? Mathf.Min(s.Choices.Length, MaxRows) : 0;
            list.SetVisibleCount(count);
            bool voted = false; int votedCount = 0, weight = 1;
            foreach (var v in s.Voters)
            {
                if (v.Pick >= 0) votedCount++;
                if (v.ClientId == localId) { voted = v.Pick >= 0; weight = Mathf.Max(1, v.Weight); }
            }
            int mine = voted ? PickOf(s, localId) : local.Selection;
            for (int i = 0; i < count; i++)
            {
                var state = line ? RowState.Dim : mine == i ? RowState.Selected : RowState.Normal;
                string prefix = state == RowState.Selected ? "› " : "";
                list.Set(i, prefix + (i + 1) + ". " + s.Choices[i].Text, voting ? VotersOf(s, i, localId) : "", state, WheelView.ColorOf(i));
            }

            // The counter counts players, never weight: a Charisma vote is still one voter.
            counter.text = voting ? DialogueTexts.Voted(votedCount, s.Voters.Length) : chosen ? ChosenHeader(s, localId) : unanimous ? "" : "Сейчас откроется голосование";
            counter.gameObject.SetActive(counter.text.Length > 0);
            status.text = voting ? StatusText(s, localId, voted, local) : chosen && s.Replayed ? "Ответ уже был выбран раньше — он не переигрывается" : "";
            status.gameObject.SetActive(status.text.Length > 0);
            charisma.text = voting && weight > 1 ? DialogueTexts.CharismaHint : "";
            charisma.gameObject.SetActive(charisma.text.Length > 0);
            info.gameObject.SetActive(counter.gameObject.activeSelf || status.gameObject.activeSelf || charisma.gameObject.activeSelf);

            RenderBar(s, local, voting, voted);
        }

        private void RenderBar(GroupSnapshot s, LocalVoteView local, bool voting, bool voted)
        {
            if (local.CancelAsk)
            {
                bar.Buttons[0].Set("Да, прервать для всех", true, true, false);
                bar.Buttons[1].Set("Нет, продолжить", true, true, true);
                bar.Buttons[2].Set("", false, false, false);
                bar.SetHint("Прервать разговор может любой участник, но он прервётся у всех сразу");
                return;
            }
            string progress = local.CancelProgress > 0f ? "  [" + Mathf.RoundToInt(local.CancelProgress * 100f) + "%]" : "";
            bool canConfirm = voting && !voted && !local.Sent && local.Selection >= 0 && local.Selection < s.Choices.Length;
            bar.Buttons[0].Set(voted ? "Голос принят" : local.Sent ? "Отправляем…" : "Подтвердить  (Enter)", voting, canConfirm, canConfirm);
            bar.Buttons[1].Set("Прервать для всех", true, true, false);
            bar.Buttons[2].Set("Уменьшить движение: " + (local.ReducedMotion ? "вкл" : "выкл") + "  (M)", true, true, false);
            bar.SetHint((voting && !voted
                ? "↑ ↓ или мышь — выбрать ответ · Enter или двойной щелчок — подтвердить"
                : "Все участники должны выбрать ответ; ждать можно сколько нужно")
                + " · Esc или Backspace (удерживать) — прервать для всех, коротко Esc — меню" + progress);
        }

        private string ChosenHeader(GroupSnapshot s, ulong localId)
            => (s.ResultSpeakerId == localId ? "Вы говорите" : "Говорит " + s.ResultSpeakerName) + (s.Unanimous ? " — единогласное решение" : "");

        private static int PickOf(GroupSnapshot s, ulong id)
        {
            foreach (var v in s.Voters) if (v.ClientId == id) return v.Pick;
            return -1;
        }

        private string VotersOf(GroupSnapshot s, int choice, ulong localId)
        {
            builder.Clear();
            foreach (var v in s.Voters)
            {
                if (v.Pick != choice) continue;
                if (builder.Length > 0) builder.Append(", ");
                builder.Append(v.Name); if (v.ClientId == localId) builder.Append(" (вы)");
                if (v.Weight > 1) builder.Append(" (Харизма, вес ").Append(v.Weight).Append(')');
            }
            return builder.ToString();
        }

        private string StatusText(GroupSnapshot s, ulong localId, bool voted, LocalVoteView local)
        {
            if (voted)
            {
                builder.Clear();
                foreach (var v in s.Voters)
                {
                    if (v.Pick >= 0) continue;
                    if (builder.Length > 0) builder.Append(", ");
                    builder.Append(v.Name);
                }
                return "Ваш голос принят сервером. Ждём: " + builder + Dots(local);
            }
            if (local.Sent) return "Голос отправлен, ждём подтверждения сервера" + Dots(local);
            if (!string.IsNullOrEmpty(local.Rejection)) return local.Rejection;
            return local.Selection < 0 ? "Выберите ответ" : "Нажмите Enter, чтобы подтвердить";
        }

        // A waiting indicator that does not move when reduced motion is on.
        private static string Dots(LocalVoteView local)
            => local.ReducedMotion ? "…" : new string('.', 1 + (int)(local.Clock * 2.0) % 3);
    }
}
