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
        [SerializeField] private Transform cover, turningSheet, secondFold, outerFold;
        [SerializeField] private BoxCollider coverHit, leftHit, rightHit;
        [SerializeField] private TMP_Text coverTitle, speciesName, penNumber, sharedTrait, fieldMark, folio;
        [SerializeField] private GameObject[] plates;

        private int painted = -1;
        private bool paintedRussian;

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
            "Широкие\nмедвежьи лапы", "Гребень и\nчешуйчатый хвост", "Два длинных\nусика и панцирь",
            "Собачья морда,\nшерсть мерцает", "Низкая голова,\nтяжёлые веки"
        };
        private static readonly string[] MarksEn =
        {
            "Broad bear\npaws", "Rooster comb\nand scaly tail", "Two long feelers\nand a hard shell",
            "Canine muzzle,\nflickering coat", "Low-set head,\nheavy eyelids"
        };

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
            if (turningSheet.gameObject.activeSelf != turning) turningSheet.gameObject.SetActive(turning);
            if (turning)
            {
                float sweep = to > from ? smooth : 1 - smooth;
                float curl = Mathf.Sin(Mathf.PI * sweep);
                turningSheet.localRotation = Quaternion.Euler(0, 180 * sweep + 20 * curl, 0);
                secondFold.localRotation = Quaternion.Euler(0, -17 * curl, 0);
                outerFold.localRotation = Quaternion.Euler(0, -25 * curl, 0);
            }

            // Swap the destination ink as the paper passes upright; the leather endpaper carries the left plate.
            int visible = coverTurn ? Mathf.Max(1, Mathf.Max(from, to)) : progress < .5f ? from : to;
            bool russian = UiLanguage.Text("р", "e") == "р";
            if (visible == painted && russian == paintedRussian) return;
            painted = visible;
            paintedRussian = russian;
            int i = visible - 1;
            coverTitle.text = russian ? "ПОЛЕВОЙ\nАТЛАС" : "FIELD\nGUIDE";
            speciesName.text = russian ? NamesRu[i] : NamesEn[i];
            penNumber.text = (russian ? "ЗАГОН  " : "PEN  ") + visible;
            sharedTrait.text = russian ? SharedRu[i] : SharedEn[i];
            fieldMark.text = russian ? MarksRu[i] : MarksEn[i];
            folio.text = visible + " / " + LowerShiftStory.GuideSpecies;
            for (int p = 0; p < plates.Length; p++) plates[p].SetActive(p == i);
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
