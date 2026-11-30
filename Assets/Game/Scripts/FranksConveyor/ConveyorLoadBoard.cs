using TMPro;
using DarkFantasy.UI;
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
        private bool displayedRejection, displayedRussian;

        public void Configure(ConveyorSorting source, TMP_Text inspectionDisplay, TMP_Text routingDisplay)
        {
            sorting = source;
            inspection = inspectionDisplay;
            routing = routingDisplay;
        }

        void LateUpdate()
        {
            if (!sorting) return;
            int index = sorting.Active || sorting.Snapshot.Motion == CargoMotion.Departing ? sorting.Index : -1;
            int dock = index < 0 ? -1 : sorting.Dock;
            var motion = sorting.Snapshot.Motion;
            bool rejected = sorting.ShowRejected && sorting.Active && motion != CargoMotion.Unloading;
            bool russian = UiLanguage.Text("ru", "en") == "ru";
            if (displayedRussian == russian && displayedIndex == index && displayedDock == dock && displayedMotion == motion && displayedRejection == rejected) return;
            string number = index < 0 ? (russian ? "НЕТ ГРУЗА" : "NO CARGO") : (russian ? $"ГРУЗ {index + 1:00}" : $"CARGO {index + 1:00}");
            string status = motion switch
            {
                CargoMotion.Feeding => russian ? "ПОДАЧА" : "FEEDING",
                CargoMotion.Departing => russian ? "ПОРОЖНЯК → ВЫХОД" : "EMPTY → EXIT",
                CargoMotion.Moving when dock < 0 => russian ? "К ПРИЁМКЕ" : "TO INTAKE",
                CargoMotion.Docked when dock < 0 => russian ? "ПРИЁМКА" : "AT INTAKE",
                CargoMotion.Moving => russian ? $"К ДОКУ {dock + 1}" : $"TO DOCK {dock + 1}",
                CargoMotion.Docked => russian ? $"ДОК {dock + 1}" : $"DOCK {dock + 1}",
                CargoMotion.Unloading => russian ? $"ВЫГРУЗКА / {dock + 1}" : $"UNLOADING / {dock + 1}",
                _ => "",
            };
            if (inspection) inspection.text = index < 0 ? number : $"{number}\n{status}";
            if (routing) routing.text = index < 0 ? number : $"{number}\n{(rejected ? (russian ? "ОТКЛОНЕНО" : "REJECTED") : status)}";
            displayedRussian = russian;
            displayedIndex = index;
            displayedDock = dock;
            displayedMotion = motion;
            displayedRejection = rejected;
        }
    }
}
