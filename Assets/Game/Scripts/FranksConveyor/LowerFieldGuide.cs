using DarkFantasy.Interaction;
using DarkFantasy.UI;
using TMPro;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [DisallowMultipleComponent]
    public sealed class LowerFieldGuide : MonoBehaviour
    {
        [SerializeField] private LowerShiftEvents shift;
        [SerializeField] private Transform cover, turningSheet;
        [SerializeField] private BoxCollider coverHit, leftHit, rightHit;
        [SerializeField] private TMP_Text coverTitle, speciesName, penNumber, sharedTrait, fieldMark, folio;
        [SerializeField] private GameObject[] plates;

        private PageInk leftPage, rightPage, turningLeft, turningRight;
        private float leftDepth, rightDepth;
        private bool? titleRussian;

        private sealed class PageInk
        {
            public readonly Transform Root;
            private readonly TMP_Text first, second, folio;
            private readonly GameObject[] stamps;
            private int painted;
            private bool russian;

            public PageInk(TMP_Text first, TMP_Text second, TMP_Text folio = null, GameObject[] stamps = null)
            {
                Root = first.transform.parent;
                this.first = first;
                this.second = second;
                this.folio = folio;
                this.stamps = stamps;
            }

            public PageInk CopyTo(Transform hinge, bool reverse)
            {
                var copy = Instantiate(Root, hinge, false);
                copy.name = reverse ? "Reverse printed face" : "Front printed face";
                float depth = reverse ? .005f : -.005f;
                copy.SetLocalPositionAndRotation(new Vector3(Mathf.Abs(Root.localPosition.x), 0, depth),
                    reverse ? Quaternion.Euler(0, 180, 0) : Quaternion.identity);
                TMP_Text Copy(TMP_Text label) => copy.GetChild(label.transform.GetSiblingIndex()).GetComponent<TMP_Text>();
                if (folio) return new PageInk(Copy(first), Copy(second), Copy(folio));
                var impressions = new GameObject[stamps.Length];
                for (int i = 0; i < stamps.Length; i++)
                    impressions[i] = copy.GetChild(stamps[i].transform.GetSiblingIndex()).gameObject;
                return new PageInk(Copy(first), Copy(second), stamps: impressions);
            }

            public void Paint(int spread, bool useRussian)
            {
                if (spread == painted && useRussian == russian) return;
                painted = spread;
                russian = useRussian;
                int i = spread - 1;
                if (folio)
                {
                    first.text = (russian ? SharedRu : SharedEn)[i];
                    second.text = (russian ? MarksRu : MarksEn)[i];
                    folio.text = spread + " / " + LowerShiftStory.GuideSpecies;
                }
                else
                {
                    first.text = (russian ? NamesRu : NamesEn)[i];
                    second.text = (russian ? "ЗАГОН  " : "PEN  ") + spread;
                    for (int stamp = 0; stamp < stamps.Length; stamp++) stamps[stamp].SetActive(stamp == i);
                }
            }
        }

        private static readonly string[] NamesRu = { "Совомедведь", "Кокатрис", "Ржавник", "Мерцающий пёс", "Василиск" };
        private static readonly string[] NamesEn = { "Owlbear", "Cockatrice", "Rust monster", "Blink dog", "Basilisk" };
        private static readonly string[] SharedRu =
        {
            "Крюковатый\nклюв", "Крюковатый\nклюв", "Лап больше\nчетырёх",
            "Четыре лапы\nи хвост", "Лап больше\nчетырёх"
        };
        private static readonly string[] SharedEn =
        {
            "Hooked beak", "Hooked beak", "More than\nfour legs", "Four legs\nand a tail", "More than\nfour legs"
        };
        private static readonly string[] MarksRu =
        {
            "Широкие\nмедвежьи лапы", "Гребень и\nчешуйчатый\nхвост", "Два длинных\nусика и\nпанцирь",
            "Собачья морда,\nшерсть\nмерцает", "Низкая голова,\nтяжёлые веки"
        };
        private static readonly string[] MarksEn =
        {
            "Broad bear\npaws", "Rooster comb\nand scaly tail", "Two long\nfeelers and\na hard shell",
            "Canine muzzle,\nflickering coat", "Low-set head,\nheavy eyelids"
        };

        private void Awake()
        {
            FitPrint(speciesName, .53f);
            FitPrint(penNumber, .52f);
            FitPrint(sharedTrait, .52f);
            FitPrint(fieldMark, .52f);
            leftPage = new PageInk(speciesName, penNumber, stamps: plates);
            rightPage = new PageInk(sharedTrait, fieldMark, folio);
            leftDepth = cover.localPosition.z - leftPage.Root.localPosition.z;
            rightDepth = rightPage.Root.localPosition.z;
        }

        internal static void FitPrint(TMP_Text label, float width)
        {
            var area = label.rectTransform.sizeDelta;
            label.rectTransform.sizeDelta = new Vector2(width, area.y);
            label.textWrappingMode = TextWrappingModes.Normal;
            label.fontSizeMin = label.fontSizeMax * .55f;
            label.overflowMode = TextOverflowModes.Truncate;
        }

        internal static (int left, int right, int front, int back) PrintedSpreads(int from, int to, bool turning)
        {
            if (!turning)
            {
                int spread = Mathf.Max(1, to == 0 ? from : to);
                return (spread, spread, spread, spread);
            }
            return to > from ? (from, to, from, to) : (to, from, to, from);
        }

        private void LateUpdate()
        {
            if (!shift) return;
            var state = shift.State;
            int from = state.GuideFrom, to = state.GuideSpread;
            float progress = from == to ? 1 : Mathf.Clamp01((float)((ConveyorSorting.Clock - state.GuideTurnAt) /
                LowerShiftStory.GuideTurnSeconds));
            bool coverTurn = from == 0 || to == 0;
            bool reading = to != 0 && progress >= 1;
            SetSurface(coverHit, to == 0 && progress >= 1);
            SetSurface(leftHit, reading);
            SetSurface(rightHit, reading && to < LowerShiftStory.GuideSpecies);

            float smooth = Mathf.SmoothStep(0, 1, progress);
            float opening = coverTurn ? Mathf.Lerp(from == 0 ? 0 : 1, to == 0 ? 0 : 1, smooth) : 1;
            cover.localRotation = Quaternion.Euler(0, 180 * opening, 0);

            bool turning = !coverTurn && progress < 1;
            bool russian = UiLanguage.Text("р", "e") == "р";
            var print = PrintedSpreads(from, to, turning);
            leftPage.Paint(print.left, russian);
            rightPage.Paint(print.right, russian);
            if (titleRussian != russian)
            {
                titleRussian = russian;
                coverTitle.text = russian ? "ПОЛЕВОЙ\nАТЛАС" : "FIELD\nGUIDE";
            }

            if (turning)
            {
                if (turningRight == null)
                {
                    // Reuse both authored faces so page turns and the resting spreads show identical ink.
                    foreach (Transform child in turningSheet) child.gameObject.SetActive(false);
                    turningRight = rightPage.CopyTo(turningSheet, false);
                    turningLeft = leftPage.CopyTo(turningSheet, true);
                }
                turningRight.Paint(print.front, russian);
                turningLeft.Paint(print.back, russian);
                float sweep = to > from ? smooth : 1 - smooth;
                var position = turningSheet.localPosition;
                position.z = Mathf.Lerp(rightDepth, leftDepth, sweep);
                turningSheet.SetLocalPositionAndRotation(position, Quaternion.Euler(0, 180 * sweep, 0));
            }
            if (turningSheet.gameObject.activeSelf != turning) turningSheet.gameObject.SetActive(turning);
        }

        private static void SetSurface(BoxCollider physical, bool value)
        {
            if (physical.enabled != value) physical.enabled = value;
            // Both stock picking and server reach use the physical surface and its authored query box.
            var volume = InteractionVolume.ForPhysical(physical);
            if (volume && volume.Shape.enabled != value) volume.Shape.enabled = value;
        }
    }
}
