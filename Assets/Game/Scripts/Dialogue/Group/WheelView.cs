using Bindings = DarkFantasy.UI.ControlBindings;
using System;
using System.Text;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    internal sealed class WheelView
    {
        private const int MaxSectors = 12;
        private readonly RectTransform root, disc;
        private readonly Image[] sectors = new Image[MaxSectors];
        private readonly Text[] labels = new Text[MaxSectors];
        private readonly int[] choices = new int[MaxSectors];
        private readonly UiWheelStyle style;
        private int shown;
        private static UiWheelStyle sourceStyle;
        public static Color ColorOf(int choice)
        {
            if (sourceStyle == null) sourceStyle = UiPrefabLibrary.Source<UiWheelStyle>("Dialogue/WheelDisc");
            return sourceStyle.ColorOf(choice);
        }
        public RectTransform Root => root;

        public WheelView(RectTransform root)
        {
            this.root = root; style = root.GetComponent<UiWheelStyle>();
            disc = UiPrefabLibrary.Require<RectTransform>(root, "Disc");
            for (int i = 0; i < MaxSectors; i++)
            {
                sectors[i] = UiPrefabLibrary.Require<Image>(disc, "Sector " + i);
                labels[i] = UiPrefabLibrary.Require<Text>(disc, "Label " + i);
            }
            Hide();
        }

        public void Show() => root.gameObject.SetActive(true);
        public void Hide() { root.gameObject.SetActive(false); shown = 0; }
        public void Build(GroupSnapshot snapshot, ulong localId)
        {
            shown = Mathf.Min(snapshot.Sectors.Length, MaxSectors);
            int total = Math.Max(1, snapshot.TotalWeight);
            float radius = root.sizeDelta.x * .5f * style.LabelRadius;
            for (int i = 0; i < MaxSectors; i++)
            {
                bool visible = i < shown; sectors[i].gameObject.SetActive(visible); labels[i].gameObject.SetActive(visible);
                if (!visible) continue;
                var sector = snapshot.Sectors[i];
                float start = 360f * sector.StartUnit / total, sweep = 360f * sector.Weight / total;
                sectors[i].fillAmount = Mathf.Max(0, sweep - .6f) / 360f;
                sectors[i].rectTransform.localRotation = Quaternion.Euler(0, 0, -start);
                choices[i] = sector.ChoiceIndex;
                float radians = (start + sweep * .5f) * Mathf.Deg2Rad;
                labels[i].rectTransform.anchoredPosition = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * radius;
                string owner = sector.ClientId == localId ? UiLanguage.Text("Вы","You") : Owner(snapshot, sector.ClientId);
                labels[i].text = DialogueTexts.CompactSectorLabel(sector.ChoiceIndex, owner, sector.Weight);
            }
            SetRotation(0); Paint(-1);
        }

        public void SetRotation(double degrees)
        {
            disc.localRotation = Quaternion.Euler(0, 0, -(float)degrees);
            for (int i = 0; i < shown; i++) labels[i].rectTransform.localRotation = Quaternion.Euler(0, 0, (float)degrees);
        }

        public void Paint(int winner)
        {
            for (int i = 0; i < shown; i++)
            {
                Color color = style.ColorOf(choices[i]);
                sectors[i].color = winner < 0 ? color : i == winner ? Color.Lerp(color, style.WinnerColor, style.WinnerLighten) : Color.Lerp(color, Color.black, style.LoserDarken);
                var ink = style.LabelColorFor(sectors[i].color);
                if(winner >= 0 && i != winner) ink.a *= style.LoserLabelAlpha;
                labels[i].color = ink;
            }
        }

        private static string Owner(GroupSnapshot snapshot, ulong id)
        {
            foreach (var voter in snapshot.Voters) if (voter.ClientId == id) return voter.Name;
            return string.Empty;
        }
    }

    internal sealed class WheelPanel
    {
        private readonly RectTransform root;
        private readonly WheelView wheel;
        private readonly Text title, result, sync;
        private readonly ChoiceList legend;
        private readonly ButtonBar bar;
        private readonly int[] legendChoice = new int[GroupVotePanel.MaxRows];
        private readonly StringBuilder builder = new StringBuilder();
        private int builtSession = -1, builtRevision = -1;
        public bool Visible => root.gameObject.activeSelf;

        public WheelPanel(Transform parent)
        {
            root = UiPrefabLibrary.Instantiate("Dialogue/WheelPanel", parent);
            title = UiPrefabLibrary.Require<Text>(root, "Title");
            result = UiPrefabLibrary.Require<Text>(root, "Result");
            sync = UiPrefabLibrary.Require<Text>(root, "Sync");
            wheel = new WheelView(UiPrefabLibrary.Require<RectTransform>(root, "Wheel"));
            var scroll = UiPrefabLibrary.Require<ScrollRect>(root, "Legend");
            legend = new ChoiceList(scroll.viewport, GroupVotePanel.MaxRows, 230, 26, 18, true);
            scroll.content = legend.Root;
            bar = new ButtonBar(root.Find("Footer"), 2, 22, 18, true);
            Hide();
        }

        public void Hide() { root.gameObject.SetActive(false); wheel.Hide(); builtSession = builtRevision = -1; }
        public bool CancelHit(Vector2 point) => Visible && bar.CancelHit(point);
        public FooterAction ActionAt(Vector2 point, LocalVoteView local) => Visible && bar.ButtonAt(point) == 1 ? FooterAction.ToggleMotion : FooterAction.None;

        public void Render(GroupSnapshot s, ulong localId, double serverNow, LocalVoteView local, int fullTurns, float acceleration)
        {
            root.gameObject.SetActive(true); wheel.Show();
            if (builtSession != s.SessionId || builtRevision != s.Revision)
            {
                wheel.Build(s, localId); builtSession = s.SessionId; builtRevision = s.Revision; BuildLegend(s);
            }
            double final = WheelMath.FinalRotation(360d * (s.WinningUnit + .5d) / Math.Max(1, s.TotalWeight), fullTurns);
            double t = WheelMath.Normalized(serverNow, s.WheelStart, s.SpinSeconds);
            bool started = serverNow >= s.WheelStart, finished = t >= 1;
            wheel.SetRotation(!started ? 0 : local.ReducedMotion ? final : WheelMath.RotationAt(t, final, acceleration));
            wheel.Paint(finished ? s.WinnerSector : -1);
            int mine = -1;
            foreach (var voter in s.Voters) if (voter.ClientId == localId) mine = voter.Pick;
            for (int row = 0; row < legendChoice.Length && legendChoice[row] >= 0; row++)
            {
                int choice = legendChoice[row];
                var state = finished ? choice == s.ChosenIndex ? RowState.Winner : RowState.Loser
                    : choice == mine ? RowState.Selected : RowState.Normal;
                legend.Set(row, (finished && choice == s.ChosenIndex ? "✓ " : string.Empty) + (choice + 1) + ". " + s.Choices[choice].Text,
                    Voters(s, choice, localId), state, WheelView.ColorOf(choice));
            }
            string speaker=s.ResultSpeakerId==localId?UiLanguage.Text("Вы","You"):s.ResultSpeakerName;
            title.text = finished ? UiLanguage.Text("Ответ группы","Group answer")+" · "+speaker : UiLanguage.Text("Голоса разделились — выбираем ответ","Different votes — drawing an answer");
            result.gameObject.SetActive(false);
            sync.text = serverNow > s.WheelStart + s.SpinSeconds + s.HoldSeconds + 1.5 && s.Kind == GroupPhase.Wheel ? UiLanguage.Text("Задержка соединения…","Connection delayed…") : string.Empty;
            sync.gameObject.SetActive(sync.text.Length > 0);
            bar.Buttons[0].Set(string.Empty, false, false, false);
            bar.Buttons[1].Set(UiLanguage.Text("Анимация ","Motion ") + (local.ReducedMotion ? UiLanguage.Text("выкл","off") : UiLanguage.Text("вкл","on")) + " [" + Bindings.Name(Bindings.DialogueMotion) + "]", true, true, false);
            bar.SetCancel(local.CancelProgress > 0 ? UiLanguage.Text("Завершаем для всех…","Ending for all…") : UiLanguage.Text("Держите ","Hold ") + Bindings.Name(Bindings.Back) + UiLanguage.Text(" · завершить для всех"," · end for all"), local.CancelProgress);
            bar.SetHint(string.Empty);
        }

        private void BuildLegend(GroupSnapshot s)
        {
            int rows = 0;
            for (int i = 0; i < legendChoice.Length; i++) legendChoice[i] = -1;
            for (int choice = 0; choice < s.Choices.Length && rows < legendChoice.Length; choice++)
            {
                bool voted = false;
                foreach (var sector in s.Sectors) if (sector.ChoiceIndex == choice) voted = true;
                if (voted) legendChoice[rows++] = choice;
            }
            legend.SetVisibleCount(rows);
        }

        private string Voters(GroupSnapshot s, int choice, ulong localId)
        {
            builder.Clear();
            foreach (var voter in s.Voters)
            {
                if (voter.Pick != choice) continue;
                if (builder.Length > 0) builder.Append(", ");
                builder.Append(voter.ClientId == localId ? UiLanguage.Text("Вы","You") : voter.Name).Append(" ×").Append(voter.Weight);
            }
            return builder.ToString();
        }
    }
}
