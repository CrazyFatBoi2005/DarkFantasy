using TMPro;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [DisallowMultipleComponent]
    public sealed class ConveyorLoadBoard : MonoBehaviour
    {
        [SerializeField] private ConveyorSorting sorting;
        [SerializeField] private TMP_Text inspection;
        [SerializeField] private TMP_Text routing;
        private int displayedIndex = int.MinValue;
        private int displayedDock = -1;
        private bool displayedDocked;

        public void Configure(ConveyorSorting source, TMP_Text inspectionDisplay, TMP_Text routingDisplay)
        {
            sorting = source;
            inspection = inspectionDisplay;
            routing = routingDisplay;
        }

        void LateUpdate()
        {
            if (!sorting) return;
            int index = sorting.Active ? sorting.Index : -1;
            int dock = index < 0 ? -1 : sorting.Dock;
            bool docked = index >= 0 && sorting.Docked;
            if (displayedIndex == index && displayedDock == dock && displayedDocked == docked) return;
            // The load number is common context for radio calls. It never encodes a pen.
            string text = index < 0 ? "НЕТ ГРУЗА" : $"ГРУЗ № {index + 1:00}";
            if (inspection && displayedIndex != index) inspection.text = text;
            if (routing) routing.text = dock < 0 ? text : $"{text}\n{(docked ? "ДОК" : "К ДОКУ")} {dock + 1}";
            displayedIndex = index;
            displayedDock = dock;
            displayedDocked = docked;
        }
    }
}
