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
        private CargoMotion displayedMotion;
        private bool displayedRejection;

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
            var motion = sorting.Snapshot.Motion;
            bool rejected = sorting.ShowRejected && sorting.Active && motion != CargoMotion.Unloading;
            if (displayedIndex == index && displayedDock == dock && displayedMotion == motion && displayedRejection == rejected) return;
            string number = index < 0 ? "НЕТ ГРУЗА" : $"ГРУЗ {index + 1:00}";
            string status = motion switch
            {
                CargoMotion.Feeding => "ПОДАЧА",
                CargoMotion.Moving => $"К ДОКУ {dock + 1}",
                CargoMotion.Docked => $"ДОК {dock + 1}",
                CargoMotion.Unloading => $"ВЫГРУЗКА · {dock + 1}",
                _ => "",
            };
            if (inspection) inspection.text = index < 0 ? number : $"{number}\n{status}";
            if (routing) routing.text = index < 0 ? number : $"{number}\n{(rejected ? "ОТКЛОНЕНО" : status)}";
            displayedIndex = index;
            displayedDock = dock;
            displayedMotion = motion;
            displayedRejection = rejected;
        }
    }
}
