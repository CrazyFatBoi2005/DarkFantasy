using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    /// <summary>
    /// Draws the server-decided wheel. It owns no randomness: the caller feeds it a rotation computed from the
    /// shared server time, and a highlight flag. One sector per participant, sector size = vote weight.
    /// </summary>
    internal sealed class WheelView
    {
        private const int MaxSectors = 12;
        private static readonly Color[] Palette =
        {
            new Color(.55f, .30f, .27f), new Color(.30f, .43f, .55f), new Color(.40f, .52f, .31f),
            new Color(.58f, .47f, .25f), new Color(.46f, .33f, .54f), new Color(.31f, .50f, .50f)
        };
        private readonly RectTransform root, disc;
        private readonly Image[] sectors = new Image[MaxSectors];
        private readonly Text[] labels = new Text[MaxSectors];
        private int shown;
        private readonly float[] centers = new float[MaxSectors];
        private readonly int[] colorIndex = new int[MaxSectors];

        /// <summary>Colour of the answer with this index. Colour only helps; every sector also carries the answer number.</summary>
        public static Color ColorOf(int choiceIndex) => Palette[Mathf.Abs(choiceIndex) % Palette.Length];

        public RectTransform Root => root;
        public WheelView(Transform parent, float diameter)
        {
            root = DialogueUi.At("Wheel", parent, 0, 0, diameter, diameter);
            disc = DialogueUi.Rect("Disc", root);
            disc.anchorMin = disc.anchorMax = disc.pivot = new Vector2(.5f, .5f); disc.anchoredPosition = Vector2.zero; disc.sizeDelta = new Vector2(diameter, diameter);
            DialogueUi.Box(DialogueUi.Rect("Rim", disc), new Color(.9f, .8f, .55f, .9f), DialogueUi.Circle).rectTransform.sizeDelta = new Vector2(diameter, diameter);
            for (int i = 0; i < MaxSectors; i++)
            {
                var rect = DialogueUi.Rect("Sector " + i, disc);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f); rect.sizeDelta = new Vector2(diameter - 8f, diameter - 8f);
                var image = DialogueUi.Box(rect, Color.white, DialogueUi.Circle);
                image.type = Image.Type.Filled; image.fillMethod = Image.FillMethod.Radial360;
                image.fillOrigin = (int)Image.Origin360.Top; image.fillClockwise = true;
                sectors[i] = image;
                var labelRect = DialogueUi.Rect("Label " + i, disc);
                labelRect.anchorMin = labelRect.anchorMax = labelRect.pivot = new Vector2(.5f, .5f); labelRect.sizeDelta = new Vector2(112f, 76f);
                labels[i] = DialogueUi.Label(labelRect, 16, Color.white, TextAnchor.MiddleCenter);
                labels[i].resizeTextForBestFit = true; labels[i].resizeTextMinSize = 10; labels[i].resizeTextMaxSize = 16;
                labels[i].verticalOverflow = VerticalWrapMode.Overflow;
            }
            // The pointer never rotates; it sits on the rim at the top.
            var pointer = DialogueUi.Box(DialogueUi.Rect("Pointer", root), DialogueLook.Accent);
            pointer.rectTransform.anchorMin = pointer.rectTransform.anchorMax = pointer.rectTransform.pivot = new Vector2(.5f, 1f);
            pointer.rectTransform.anchoredPosition = new Vector2(0f, 6f); pointer.rectTransform.sizeDelta = new Vector2(30f, 30f);
            pointer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Hide();
        }

        public void Show() => root.gameObject.SetActive(true);
        public void Hide() { root.gameObject.SetActive(false); shown = 0; }

        /// <summary>
        /// Lays out sectors from the snapshot. Each sector says which answer it votes for, whose it is and its weight
        /// ("Вес 1" / "Вес 2"); a Charisma sector says so in words as well, so no meaning rests on colour alone.
        /// </summary>
        public void Build(GroupSnapshot s)
        {
            shown = Mathf.Min(s.Sectors.Length, MaxSectors);
            float radius = root.sizeDelta.x * .5f * .64f;
            for (int i = 0; i < MaxSectors; i++)
            {
                bool on = i < shown; sectors[i].gameObject.SetActive(on); labels[i].gameObject.SetActive(on);
                if (!on) continue;
                var sector = s.Sectors[i];
                float start = 360f * sector.StartUnit / s.TotalWeight, sweep = 360f * sector.Weight / s.TotalWeight;
                sectors[i].fillAmount = Mathf.Max(0f, sweep - .6f) / 360f; // thin gap so equal neighbours stay distinguishable
                sectors[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -start);
                colorIndex[i] = Mathf.Abs(sector.ChoiceIndex) % Palette.Length;
                centers[i] = start + sweep * .5f;
                float rad = centers[i] * Mathf.Deg2Rad;
                labels[i].rectTransform.anchoredPosition = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * radius;
                labels[i].text = SectorLabel(sector, Owner(s, sector.ClientId));
            }
            SetRotation(0.0); Paint(-1);
        }

        /// <summary>Text of one sector: answer number, short player name, weight, and the Charisma word when the weight is above 1.</summary>
        public static string SectorLabel(SectorMsg sector, string owner) => DialogueTexts.SectorLabel(sector.ChoiceIndex, owner, sector.Weight);

        public void SetRotation(double degrees)
        {
            disc.localRotation = Quaternion.Euler(0f, 0f, -(float)degrees);
            // Labels counter-rotate so text stays readable while the disc spins.
            for (int i = 0; i < shown; i++) labels[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, (float)degrees);
        }

        /// <summary>Winner highlighted, the rest muted. Pass -1 to show every sector normally.</summary>
        public void Paint(int winner)
        {
            for (int i = 0; i < shown; i++)
            {
                var color = Palette[colorIndex[i]];
                if (winner >= 0) color = i == winner ? Color.Lerp(color, Color.white, .35f) : Color.Lerp(color, Color.black, .55f);
                sectors[i].color = color;
                labels[i].color = winner >= 0 && i != winner ? new Color(1f, 1f, 1f, .45f) : Color.white;
            }
        }

        private static string Owner(GroupSnapshot s, ulong id)
        {
            foreach (var v in s.Voters) if (v.ClientId == id) return v.Name;
            return "";
        }
    }

    /// <summary>
    /// The whole wheel screen: the wheel, the full text of every answer that has votes with its summed weight and
    /// voters, the result line, a synchronisation hint and the controls. It renders only what the snapshot says.
    /// </summary>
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
            root = DialogueUi.Rect("Wheel panel", parent);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
            root.sizeDelta = new Vector2(1180f, 640f); root.anchoredPosition = new Vector2(0f, 30f);
            DialogueUi.Paper(root, DialogueLook.Controls);
            title = DialogueUi.Label(DialogueUi.At("Title", root, 24, 14, 1132, 36), 26, DialogueLook.Accent, TextAnchor.MiddleCenter, false);
            wheel = new WheelView(root, 360f);
            wheel.Root.anchorMin = wheel.Root.anchorMax = wheel.Root.pivot = new Vector2(0f, 1f);
            wheel.Root.anchoredPosition = new Vector2(34f, -64f);
            var legendBox = DialogueUi.At("Legend", root, 430, 62, 730, 366);
            legend = new ChoiceList(legendBox, GroupVotePanel.MaxRows, 250f, 21, 18);
            legend.Root.anchorMin = Vector2.zero; legend.Root.anchorMax = Vector2.one; legend.Root.offsetMin = legend.Root.offsetMax = Vector2.zero;
            result = DialogueUi.Label(DialogueUi.At("Result", root, 24, 432, 1132, 66), 26, DialogueLook.StripText, TextAnchor.MiddleCenter, true);
            result.resizeTextForBestFit = true; result.resizeTextMinSize = 18; result.resizeTextMaxSize = 26;
            sync = DialogueUi.Label(DialogueUi.At("Sync", root, 24, 500, 1132, 28), 20, DialogueLook.StripDim, TextAnchor.MiddleCenter, false);
            bar = new ButtonBar(root, 3, 22, 19);
            var barRect = bar.Root;
            barRect.anchorMin = new Vector2(0f, 0f); barRect.anchorMax = new Vector2(1f, 0f); barRect.pivot = new Vector2(.5f, 0f);
            barRect.offsetMin = new Vector2(24f, 12f); barRect.offsetMax = new Vector2(-24f, 108f);
            Hide();
        }

        public void Hide() { root.gameObject.SetActive(false); wheel.Hide(); builtSession = builtRevision = -1; }

        public FooterAction ActionAt(Vector2 point, LocalVoteView local)
        {
            if (!Visible) return FooterAction.None;
            int button = bar.ButtonAt(point);
            if (button < 0) return FooterAction.None;
            if (local.CancelAsk) return button == 0 ? FooterAction.ConfirmCancel : button == 1 ? FooterAction.KeepTalking : FooterAction.None;
            return button == 1 ? FooterAction.AskCancel : button == 2 ? FooterAction.ToggleMotion : FooterAction.None;
        }

        /// <param name="serverNow">Server clock as this client estimates it; the rotation depends on nothing else.</param>
        public void Render(GroupSnapshot s, ulong localId, double serverNow, LocalVoteView local, int fullTurns, float accelFraction)
        {
            root.gameObject.SetActive(true); wheel.Show();
            if (builtSession != s.SessionId || builtRevision != s.Revision)
            {
                wheel.Build(s); builtSession = s.SessionId; builtRevision = s.Revision;
                BuildLegend(s);
            }
            double unitDegrees = 360.0 * (s.WinningUnit + .5) / Math.Max(1, s.TotalWeight);
            double final = WheelMath.FinalRotation(unitDegrees, fullTurns);
            double t = WheelMath.Normalized(serverNow, s.WheelStart, s.SpinSeconds);
            bool started = serverNow >= s.WheelStart, finished = t >= 1.0;
            // Rotation is a pure function of the shared server clock: every client parks on the same sector at the same moment.
            wheel.SetRotation(!started ? 0.0 : local.ReducedMotion ? final : WheelMath.RotationAt(t, final, accelFraction));
            wheel.Paint(finished ? s.WinnerSector : -1);
            for (int row = 0; row < legendChoice.Length && legendChoice[row] >= 0; row++)
            {
                var state = !finished ? RowState.Normal : legendChoice[row] == s.ChosenIndex ? RowState.Winner : RowState.Loser;
                legend.Set(row, (legendChoice[row] + 1) + ". " + s.Choices[legendChoice[row]].Text, LegendVoters(s, legendChoice[row]), state, WheelView.ColorOf(legendChoice[row]));
            }
            title.text = "Голоса разошлись — решает колесо";
            string chosen = s.ChosenIndex >= 0 && s.ChosenIndex < s.Choices.Length ? s.Choices[s.ChosenIndex].Text : "";
            result.text = finished ? DialogueTexts.Chosen(chosen) + "\nГоворит: " + s.ResultSpeakerName
                : "Шанс ответа равен его весу: сумма весов голосов, поданных за него";
            sync.text = SyncText(s, serverNow, started, finished, local);
            RenderBar(local);
        }

        private string SyncText(GroupSnapshot s, double now, bool started, bool finished, LocalVoteView local)
        {
            double end = s.WheelStart + s.SpinSeconds + s.HoldSeconds;
            if (!started) return "Колесо сейчас закрутится" + (local.ReducedMotion ? "" : "…");
            if (now > end + 1.5) return "Ждём синхронизации с сервером…";
            if (finished) return "";
            return local.ReducedMotion ? "Уменьшенное движение: итог показан сразу, продолжение у всех в один момент" : "";
        }

        private void RenderBar(LocalVoteView local)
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
            bar.Buttons[0].Set("", false, false, false);
            bar.Buttons[1].Set("Прервать для всех", true, true, false);
            bar.Buttons[2].Set("Уменьшить движение: " + (local.ReducedMotion ? "вкл" : "выкл") + "  (M)", true, true, false);
            bar.SetHint("Исход определил сервер до вращения и он одинаков у всех · Esc или Backspace (удерживать) — прервать для всех, коротко Esc — меню" + progress);
        }

        private void BuildLegend(GroupSnapshot s)
        {
            int rows = 0;
            for (int i = 0; i < legendChoice.Length; i++) legendChoice[i] = -1;
            for (int choice = 0; choice < s.Choices.Length && rows < legendChoice.Length; choice++)
            {
                int total = 0; foreach (var sector in s.Sectors) if (sector.ChoiceIndex == choice) total += sector.Weight;
                if (total > 0) legendChoice[rows++] = choice; // an answer nobody picked has weight 0 and is not on the wheel
            }
            legend.SetVisibleCount(rows);
        }

        private string LegendVoters(GroupSnapshot s, int choice)
        {
            int total = 0; builder.Clear();
            foreach (var sector in s.Sectors)
            {
                if (sector.ChoiceIndex != choice) continue;
                total += sector.Weight;
            }
            builder.Append("Вес ").Append(total).Append(": ");
            bool first = true;
            foreach (var sector in s.Sectors)
            {
                if (sector.ChoiceIndex != choice) continue;
                if (!first) builder.Append(", "); first = false;
                foreach (var v in s.Voters) if (v.ClientId == sector.ClientId) { builder.Append(v.Name); break; }
                if (sector.Weight > 1) builder.Append(" (Харизма, ").Append(sector.Weight).Append(')');
            }
            return builder.ToString();
        }
    }
}
