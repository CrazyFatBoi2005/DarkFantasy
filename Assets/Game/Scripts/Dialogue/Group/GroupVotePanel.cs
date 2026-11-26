using Bindings = DarkFantasy.UI.ControlBindings;
using System.Text;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    internal struct LocalVoteView
    {
        public int Selection;
        public bool Sent;
        public string Rejection;
        public float CancelProgress;
        public bool ReducedMotion;
        public double Clock;
    }

    internal enum FooterAction { None, Confirm, ToggleMotion }

    internal sealed class GroupVotePanel
    {
        public const int MaxRows = 6;
        private readonly RectTransform root, info;
        private readonly CaptionBox caption;
        private readonly ChoiceList list;
        private readonly Text counter, status;
        private readonly ButtonBar bar;
        private readonly StringBuilder builder = new StringBuilder();
        public bool Visible => root.gameObject.activeSelf;

        public GroupVotePanel(Transform parent)
        {
            root = UiPrefabLibrary.Instantiate("Dialogue/Panel", parent);
            root.name = "Group vote panel";
            caption = new CaptionBox(root, 22, 30);
            list = new ChoiceList(root, MaxRows, 230, 26, 18);
            info = UiPrefabLibrary.Instantiate("List", root);
            counter = UiPrefabLibrary.Instantiate("Text/Meta", info).GetComponent<Text>();
            status = UiPrefabLibrary.Instantiate("Text/Meta", info).GetComponent<Text>();
            bar = new ButtonBar(root, 2, 22, 18, true);
            Hide();
        }

        public void Hide() => root.gameObject.SetActive(false);
        public int RowAt(Vector2 point) => Visible ? list.RowAt(point) : -1;
        public bool CancelHit(Vector2 point) => Visible && bar.CancelHit(point);
        public FooterAction ActionAt(Vector2 point, LocalVoteView local)
        {
            int button = Visible ? bar.ButtonAt(point) : -1;
            return button == 0 ? FooterAction.Confirm : button == 1 ? FooterAction.ToggleMotion : FooterAction.None;
        }

        public void Render(GroupSnapshot s, ulong localId, LocalVoteView local, int visibleLength = int.MaxValue)
        {
            root.gameObject.SetActive(true);
            bool voting = s.Kind == GroupPhase.Voting, line = s.Kind == GroupPhase.Line;
            bool result = s.Kind == GroupPhase.ChosenLine || s.Kind == GroupPhase.Unanimous;
            string answer = s.ChosenIndex >= 0 && s.ChosenIndex < s.Choices.Length ? s.Choices[s.ChosenIndex].Text : string.Empty;
            caption.Set(result ? s.ResultSpeakerId==localId?UiLanguage.Text("Вы","You"):s.ResultSpeakerName : s.NodeSpeaker, result ? answer : s.Line, visibleLength);
            int count = voting || line ? Mathf.Min(s.Choices.Length, MaxRows) : 0;
            list.SetVisibleCount(count);
            int accepted = 0, myPick = PickOf(s, localId);
            foreach (var voter in s.Voters) if (voter.Pick >= 0) accepted++;
            bool voted = myPick >= 0;
            int selected = voted ? myPick : local.Selection;
            for (int i = 0; i < count; i++)
                list.Set(i, (i == selected ? "› " : string.Empty) + (i + 1) + ". " + s.Choices[i].Text,
                    VotersOf(s, i, localId), i == selected ? RowState.Selected : RowState.Normal, WheelView.ColorOf(i));

            counter.text = voting ? accepted + "/" + s.Voters.Length + UiLanguage.Text(" проголосовали"," voted")
                : result ? s.Unanimous ? UiLanguage.Text("ОТВЕТ ГРУППЫ · единогласно","GROUP ANSWER · unanimous") : UiLanguage.Text("ОТВЕТ ГРУППЫ","GROUP ANSWER") : string.Empty;
            status.text = !string.IsNullOrEmpty(local.Rejection) ? local.Rejection
                : voting && voted ? WaitingFor(s)
                : result && myPick >= 0 && myPick != s.ChosenIndex ? UiLanguage.Text("Ваш голос: ","Your vote: ") + (myPick + 1) + UiLanguage.Text(" · Группа: "," · Group: ") + (s.ChosenIndex + 1)
                : result && s.Replayed ? UiLanguage.Text("Предыдущее решение группы","Earlier group decision") : string.Empty;
            counter.gameObject.SetActive(counter.text.Length > 0);
            status.gameObject.SetActive(status.text.Length > 0);
            info.gameObject.SetActive(counter.text.Length > 0 || status.text.Length > 0);

            bool canConfirm = voting && !voted && !local.Sent && local.Selection >= 0 && local.Selection < count;
            bar.Buttons[0].Set(local.Sent ? UiLanguage.Text("Отправка…","Sending…") : UiLanguage.Text("Голосовать  [","Vote  [") + Bindings.Name(Bindings.MenuConfirm) + "]", voting && !voted, canConfirm, canConfirm);
            bar.Buttons[1].Set(string.Empty, false, false, false);
            bar.SetCancel(local.CancelProgress > 0 ? UiLanguage.Text("Завершаем для всех…","Ending for all…") : UiLanguage.Text("Держите ","Hold ") + Bindings.Name(Bindings.Back) + UiLanguage.Text(" · завершить для всех"," · end for all"), local.CancelProgress);
            bool revealing = !result && visibleLength < (s.Line?.Length ?? 0);
            bar.SetHint(revealing ? Bindings.Name(Bindings.MenuConfirm) + UiLanguage.Text(" · показать реплику"," · show full line")
                : voting && !voted ? Bindings.MenuNavigation + UiLanguage.Text(" · выбрать"," · choose") : string.Empty);
        }

        private static int PickOf(GroupSnapshot s, ulong id)
        {
            foreach (var voter in s.Voters) if (voter.ClientId == id) return voter.Pick;
            return -1;
        }

        private string VotersOf(GroupSnapshot s, int choice, ulong localId)
        {
            builder.Clear();
            foreach (var voter in s.Voters)
            {
                if (voter.Pick != choice) continue;
                if (builder.Length > 0) builder.Append(", ");
                builder.Append(voter.ClientId == localId ? UiLanguage.Text("Вы","You") : voter.Name);
                if (voter.Weight > 1) builder.Append(" ×").Append(voter.Weight);
            }
            return builder.ToString();
        }

        private string WaitingFor(GroupSnapshot s)
        {
            builder.Clear();
            foreach (var voter in s.Voters)
            {
                if (voter.Pick >= 0) continue;
                if (builder.Length > 0) builder.Append(", ");
                builder.Append(voter.Name);
            }
            return builder.Length > 0 ? UiLanguage.Text("Ждём: ","Waiting: ") + builder : string.Empty;
        }
    }
}
