using DarkFantasy.UI;
using TMPro;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed class InspectionStoneRack : MonoBehaviour
    {
        [SerializeField] private ConveyorSorting sorting;
        [SerializeField] private TMP_Text plate;
        private InspectionStoneTarget[] targets;
        private int active = -1;

        public void Configure(ConveyorSorting cargo, TMP_Text legend)
        {
            sorting = cargo;
            plate = legend;
        }

        private void Awake()
        {
            if (!sorting) return;
            targets = new InspectionStoneTarget[sorting.Count];
            for (int i = 0; i < targets.Length; i++)
                if (sorting.AnimalVisual(i)) targets[i] = InspectionStoneTarget.Fit(sorting.AnimalVisual(i));
        }

        private void LateUpdate()
        {
            if (plate)
            {
                string text = UiLanguage.Text("СВЕТОКАМНИ · БРОСЬ В КЛЕТКУ", "GLOWSTONES · THROW INTO CAGE");
                if (text != plate.text) plate.text = text;
            }
            if (targets == null) return;
            int next = sorting.InspectionCreatureExposed ? sorting.Index : -1;
            if (next == active) return;
            if (active >= 0 && targets[active]) targets[active].gameObject.SetActive(false);
            active = next;
            if (active >= 0 && active < targets.Length && targets[active]) targets[active].gameObject.SetActive(true);
        }
    }
}
