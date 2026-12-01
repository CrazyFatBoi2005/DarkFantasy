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
        private const float SealTint = .4f;
        private readonly RectTransform root, disc;
        private readonly Image resultSeal;
        private readonly Text resultNumber;
        private readonly Image[] sectors = new Image[MaxSectors];
        private readonly Text[] labels = new Text[MaxSectors];
        private readonly Image[] seals = new Image[MaxSectors];
        private readonly Text[] sealNumbers = new Text[MaxSectors];
        private readonly int[] choices = new int[MaxSectors];
        private readonly float[] fills = new float[MaxSectors];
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
            resultSeal = UiPrefabLibrary.Require<Image>(root, "Result seal");
            resultNumber = UiPrefabLibrary.Require<Text>(resultSeal.transform, "Number");
            for (int i = 0; i < MaxSectors; i++)
            {
                sectors[i] = UiPrefabLibrary.Require<Image>(disc, "Sector " + i);
                labels[i] = UiPrefabLibrary.Require<Text>(disc, "Label " + i);
                seals[i] = UiPrefabLibrary.Require<Image>(disc, "Seal " + i);
                sealNumbers[i] = UiPrefabLibrary.Require<Text>(seals[i].transform, "Number");
            }
            Hide();
        }

        public void Show() => root.gameObject.SetActive(true);
        public void Hide() { root.gameObject.SetActive(false); shown = 0; }
        public void Build(GroupSnapshot snapshot)
        {
            shown = Mathf.Min(snapshot.Sectors.Length, MaxSectors);
            int total = Math.Max(1, snapshot.TotalWeight);
            float radius = root.sizeDelta.x * .5f;
            float sealWidth = Mathf.Min(44f, 270f / Mathf.Max(1, shown));
            for (int i = 0; i < MaxSectors; i++)
            {
                bool visible = i < shown;
                sectors[i].gameObject.SetActive(visible);
                labels[i].gameObject.SetActive(visible);
                seals[i].gameObject.SetActive(visible);
                if (!visible) continue;

                var sector = snapshot.Sectors[i];
                float start = 360f * sector.StartUnit / total;
                float sweep = 360f * sector.Weight / total;
                float gap = Mathf.Min(3f, sweep * .12f);
                fills[i] = Mathf.Max(0f, sweep - gap) / 360f;
                sectors[i].rectTransform.localRotation = Quaternion.Euler(0, 0, -start - gap * .5f);
                choices[i] = sector.ChoiceIndex;

                float midpoint = start + sweep * .5f;
                seals[i].rectTransform.sizeDelta = Vector2.one * sealWidth;
                seals[i].rectTransform.anchoredPosition = AtAngle(midpoint, radius * style.LabelRadius);
                sealNumbers[i].text = (sector.ChoiceIndex + 1).ToString();
                labels[i].rectTransform.anchoredPosition = AtAngle(midpoint, radius * style.LabelRadius - sealWidth * .73f);
                labels[i].text = "×" + sector.Weight;
            }
            SetRotation(0d);
            Paint(-1);
        }

        public void Reveal(int count)
        {
            for (int i = 0; i < shown; i++)
            {
                bool revealed = i < count;
                sectors[i].fillAmount = revealed ? fills[i] : 0f;
                seals[i].gameObject.SetActive(revealed);
                labels[i].gameObject.SetActive(revealed);
            }
        }

        public void SetRotation(double degrees)
        {
            float clockwise = (float)(degrees % 360d);
            disc.localRotation = Quaternion.Euler(0, 0, -clockwise);
            // Keep the seal numbers and vote weights upright as their positions orbit.
            Quaternion upright = Quaternion.Euler(0, 0, clockwise);
            for (int i = 0; i < shown; i++)
            {
                seals[i].rectTransform.localRotation = upright;
                labels[i].rectTransform.localRotation = upright;
            }
        }

        private static Vector2 AtAngle(float degrees, float radius)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
        }

        public void Paint(int winner)
        {
            bool finished = winner >= 0 && winner < shown;
            for (int i = 0; i < shown; i++)
            {
                bool won = i == winner;
                Color color = style.ColorOf(choices[i]);
                sectors[i].color = !finished ? color : won
                    ? Color.Lerp(color, style.WinnerColor, style.WinnerLighten)
                    : Color.Lerp(color, Color.black, style.LoserDarken);
                Color sealColor = Color.Lerp(Color.white, color, SealTint);
                seals[i].color = won || !finished ? sealColor : Color.Lerp(sealColor, Color.black, style.LoserDarken * .65f);
                var ink = style.LabelColor;
                if (finished && !won) ink.a *= style.LoserLabelAlpha;
                labels[i].color = ink;
            }
            resultSeal.gameObject.SetActive(finished);
            if (finished)
            {
                resultNumber.text = (choices[winner] + 1).ToString();
                resultSeal.color = Color.Lerp(Color.white, style.ColorOf(choices[winner]), SealTint);
            }
        }

    }

    internal sealed class WheelPanel
    {
        private readonly RectTransform root;
        private readonly WheelView wheel;
        private readonly Text title, sync;
        private readonly ChoiceList legend;
        private readonly AudioSource revealAudio, spinAudio;
        private readonly ButtonBar bar;
        private readonly int[] legendChoice = new int[GroupVotePanel.MaxRows];
        private readonly StringBuilder builder = new StringBuilder();
        private int builtSession = -1, builtRevision = -1, revealed, spinSector = -1;
        private bool resultSoundPlayed, alternateTick;
        public bool Visible => root.gameObject.activeSelf;

        public WheelPanel(Transform parent)
        {
            root = UiPrefabLibrary.Instantiate("Dialogue/WheelPanel", parent);
            title = UiPrefabLibrary.Require<Text>(root, "Title");
            root.Find("Result").gameObject.SetActive(false);
            sync = UiPrefabLibrary.Require<Text>(root, "Sync");
            wheel = new WheelView(UiPrefabLibrary.Require<RectTransform>(root, "Wheel"));
            var scroll = UiPrefabLibrary.Require<ScrollRect>(root, "Legend");
            legend = new ChoiceList(scroll.viewport, GroupVotePanel.MaxRows, 230, 26, 18, true);
            scroll.content = legend.Root;
            bar = new ButtonBar(root.Find("Footer"), 2, 22, 18, true);
            revealAudio = UiAudio.AddSource(root.gameObject, .24f);
            revealAudio.clip = UiAudio.Clip(UiCue.RevealSector);
            spinAudio = UiAudio.AddSource(root.gameObject, .19f);
            spinAudio.clip = UiAudio.Clip(UiCue.Tick);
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
                wheel.Build(s); builtSession = s.SessionId; builtRevision = s.Revision;
                revealed = 0;
                spinSector = -1;
                resultSoundPlayed = alternateTick = false;
            }
            bool finished = s.WheelSkipped || serverNow >= s.ResultLineStart;
            int shown = finished ? s.Sectors.Length : Mathf.Max(revealed, WheelMath.RevealedSectors(serverNow,
                s.WheelAssemblyStart, s.SectorRevealSeconds, s.Sectors.Length));
            if (shown > revealed)
            {
                // Catch-up and unanimous skip can expose several arcs at once. Never replay their old sounds.
                double lastReveal = s.WheelAssemblyStart + s.SectorRevealSeconds * (shown - 1);
                if (!finished && serverNow - lastReveal <= .20d && revealAudio.clip != null)
                {
                    revealAudio.pitch = WheelMath.SectorCuePitch(shown - 1, s.Sectors.Length);
                    revealAudio.Play();
                }
                revealed = shown;
            }
            bool assembling = shown < s.Sectors.Length;
            wheel.Reveal(shown);
            double rotation = WheelMath.DiscRotation(serverNow, s, fullTurns, acceleration, local.ReducedMotion);
            wheel.SetRotation(rotation);
            UpdateSpinAudio(WheelMath.SpinningSectorIndex(serverNow, rotation, s, local.ReducedMotion));
            wheel.Paint(finished ? s.WinnerSector : -1);
            if (finished && !resultSoundPlayed)
            {
                resultSoundPlayed = true;
                if (revealAudio.isPlaying) revealAudio.Stop();
                if (serverNow - s.ResultLineStart < .2d) UiAudio.Play(UiCue.Result, .25f);
            }
            int rows = BuildLegend(s, shown);
            int mine = -1, skipCount = 0, humans = 0;
            bool mySkip = false;
            foreach (var voter in s.Voters)
            {
                if (voter.ClientId == localId) { mine = voter.Pick; mySkip = voter.SkipConfirmed; }
                if (SimulatedParticipants.IsSimulated(voter.ClientId)) continue;
                humans++;
                if (voter.SkipConfirmed) skipCount++;
            }
            for (int row = 0; row < rows; row++)
            {
                int choice = legendChoice[row];
                var state = finished ? choice == s.ChosenIndex ? RowState.Winner : RowState.Loser
                    : choice == mine ? RowState.Selected : RowState.Normal;
                legend.Set(row, (finished && choice == s.ChosenIndex ? "✓ " : string.Empty) + (choice + 1) + ". " + s.Choices[choice].Text,
                    Voters(s, choice, localId, shown), state, WheelView.ColorOf(choice));
            }
            string speaker=s.ResultSpeakerId==localId?UiLanguage.Text("Вы","You"):s.ResultSpeakerName;
            title.text = finished ? UiLanguage.Text("Ответ группы","Group answer") + " · " + speaker
                : assembling ? UiLanguage.Text("Открываем голоса","Revealing votes")
                : UiLanguage.Text("Голоса разделились · выбираем ответ","Different votes · drawing an answer");
            sync.text = serverNow > s.ResultLineStart + s.HoldSeconds + 1.5 && s.Kind == GroupPhase.Wheel ? UiLanguage.Text("Задержка соединения…","Connection delayed…") : string.Empty;
            sync.gameObject.SetActive(sync.text.Length > 0);
            bar.Buttons[0].Set(string.Empty, false, false, false);
            bar.Buttons[1].Set(UiLanguage.Text("Анимация ","Motion ") + (local.ReducedMotion ? UiLanguage.Text("выкл","off") : UiLanguage.Text("вкл","on")) + " [" + Bindings.Name(Bindings.DialogueMotion) + "]", true, true, false);
            bar.SetCancel(local.CancelProgress > 0 ? UiLanguage.Text("Завершаем для всех…","Ending for all…") : UiLanguage.Text("Держите ","Hold ") + Bindings.Name(UnityEngine.InputSystem.Key.Backspace) + UiLanguage.Text(" · завершить для всех"," · end for all"), local.CancelProgress);
            bar.SetHint(finished ? Bindings.Name(Bindings.MenuConfirm) + UiLanguage.Text(" · голос за пропуск"," · vote to skip") : mySkip
                ? UiLanguage.Text("Ждём остальных","Waiting for the group") + $" · {skipCount}/{humans}"
                : UiLanguage.Text("Пропуск · Enter, Space, E, F, ЛКМ","Skip · Enter, Space, E, F, LMB") + $" · {skipCount}/{humans}");
        }

        private void UpdateSpinAudio(int sector)
        {
            if (sector < 0)
            {
                if (spinAudio.isPlaying) spinAudio.Stop();
            }
            else if (spinSector >= 0 && sector != spinSector)
            {
                var clip = UiAudio.Clip(alternateTick ? UiCue.TickAlternate : UiCue.Tick);
                alternateTick = !alternateTick;
                if (clip != null)
                {
                    spinAudio.clip = clip;
                    spinAudio.Play();
                }
            }
            spinSector = sector;
        }

        private int BuildLegend(GroupSnapshot snapshot, int shown)
        {
            int rows = 0;
            for (int i = 0; i < shown && rows < legendChoice.Length; i++)
            {
                int choice = snapshot.Sectors[i].ChoiceIndex;
                if (Array.IndexOf(legendChoice, choice, 0, rows) < 0) legendChoice[rows++] = choice;
            }
            legend.SetVisibleCount(rows);
            return rows;
        }

        private string Voters(GroupSnapshot snapshot, int choice, ulong localId, int shown)
        {
            builder.Clear();
            for (int i = 0; i < shown; i++)
            {
                var sector = snapshot.Sectors[i];
                if (sector.ChoiceIndex != choice) continue;
                foreach (var voter in snapshot.Voters)
                {
                    if (voter.ClientId != sector.ClientId) continue;
                    if (builder.Length > 0) builder.Append(", ");
                    builder.Append(voter.ClientId == localId ? UiLanguage.Text("Вы","You") : voter.Name)
                        .Append(" ×").Append(voter.Weight);
                    break;
                }
            }
            return builder.ToString();
        }
    }
}
