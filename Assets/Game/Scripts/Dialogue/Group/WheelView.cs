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
        private float[] centers = new float[MaxSectors];
        private int[] colorIndex = new int[MaxSectors];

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
                labelRect.anchorMin = labelRect.anchorMax = labelRect.pivot = new Vector2(.5f, .5f); labelRect.sizeDelta = new Vector2(120f, 60f);
                labels[i] = DialogueUi.Label(labelRect, 16, Color.white, TextAnchor.MiddleCenter);
            }
            // The pointer never rotates; it sits on the rim at the top.
            var pointer = DialogueUi.Box(DialogueUi.Rect("Pointer", root), DialogueUi.Accent);
            pointer.rectTransform.anchorMin = pointer.rectTransform.anchorMax = pointer.rectTransform.pivot = new Vector2(.5f, 1f);
            pointer.rectTransform.anchoredPosition = new Vector2(0f, 6f); pointer.rectTransform.sizeDelta = new Vector2(30f, 30f);
            pointer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Hide();
        }

        public void Show() => root.gameObject.SetActive(true);
        public void Hide() { root.gameObject.SetActive(false); shown = 0; }

        /// <summary>Lays out sectors from the snapshot. Short label = answer number, owner and weight; full text lives in the legend.</summary>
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
                labels[i].text = (sector.ChoiceIndex + 1) + "\n" + Short(Owner(s, sector.ClientId)) + "\nвес " + sector.Weight;
            }
            SetRotation(0.0); Paint(-1);
        }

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
        private static string Short(string name) => name != null && name.Length > 12 ? name.Substring(0, 11) + "…" : name;
    }
}
