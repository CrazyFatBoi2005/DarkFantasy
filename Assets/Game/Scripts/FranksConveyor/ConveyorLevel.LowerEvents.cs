using System;
using DarkFantasy.UI;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorLevel
    {
        private bool boundLowerEvents;
        private LowerShiftEvents lowerEvents;
        internal LowerShiftEvents ShiftEvents
        {
            get
            {
                if (!boundLowerEvents)
                {
                    lowerEvents = GetComponent<LowerShiftEvents>();
                    boundLowerEvents = true;
                }
                return lowerEvents;
            }
        }
        internal Transform ShiftPlayer => player;
        internal bool CanTeach => YardReady && !rollbackPending && !PartyFailurePlaying && phase <= ConveyorPhase.NightDelivery;
        internal bool HasSessionPlayer => player && player.gameObject.activeInHierarchy &&
            (!sheepRound || sheepRound.IsSpawned);
        internal int RequiredPen => sorting.ExpectedPen;
        internal GameObject ShiftAnimal(int i) => sorting.AnimalVisual(i);
        internal FarmSheepRound ShiftRound => sheepRound;
        internal bool AtWorkArea(FarmAction action, Transform member, float radius)
        {
            if (!member || !stations.TryGetValue(action, out var list)) return false;
            foreach (var station in list)
                if (station && station.isActiveAndEnabled && (station.transform.position-member.position).sqrMagnitude <= radius*radius) return true;
            return false;
        }

        public event Action<FarmAction, int> LocalStationPressed;
        public event Action<FarmAction, int, ManifestResult> LocalStationResult;
        public event Action<FarmAction, int> StationAccepted;
        internal void ShowAcceptedStation(StationCommand command, int delta) => StationAccepted?.Invoke(StationFor(command), delta);

        private bool TryLowerStationAction(FarmAction action, ConveyorPlayerInteraction actor)
        {
            switch (action)
            {
                case FarmAction.Inspect: RequestStation(StationCommand.Inspect, 0, actor); return true;
                case FarmAction.Catalogue: RequestStation(StationCommand.Catalogue, 0, actor); return true;
                case FarmAction.RepeatLesson: RequestStation(StationCommand.Repeat, 0, actor); return true;
                case FarmAction.Signal: RequestStation(StationCommand.Signal, 0, actor); return true;
                default: return false;
            }
        }

        private ManifestResult ReadStation(StationCommand cmd, int delta)
        {
            if (cmd == StationCommand.Repeat) return CanTeach ? ManifestResult.Accepted : ManifestResult.Inactive;
            if (cmd == StationCommand.Catalogue) return delta is >= -1 and <= 1 && CanTeach ? ManifestResult.Accepted : ManifestResult.Inactive;
            if (sorting.Snapshot.Motion == CargoMotion.Departing) return ManifestResult.Departing;
            if (phase is not (ConveyorPhase.DayDelivery or ConveyorPhase.NightDelivery) || !sorting.Active)
                return ManifestResult.Inactive;
            if (cmd == StationCommand.Signal) return ManifestResult.Accepted;
            if (sorting.Snapshot.Motion == CargoMotion.Feeding) return ManifestResult.Feeding;
            if (sorting.Snapshot.Motion == CargoMotion.Unloading) return ManifestResult.Busy;
            if (!sorting.Snapshot.AtInspection) return ManifestResult.WrongDock;
            return sorting.Docked ? ManifestResult.Accepted : ManifestResult.Moving;
        }

        internal void ShowInspectionClues()
        {
            if (!sorting.Active || !sorting.Docked || !sorting.Snapshot.AtInspection) return;
            string russian = sorting.Index switch
            {
                0 => "Крючковатый клюв, широкие медвежьи лапы.",
                1 or 5 => "Перья, петушиный гребень и чешуйчатый хвост.",
                2 => "Ржавый панцирь. Два длинных усика ощупывают решётку.",
                3 or 6 => "Собачья морда, острые уши. Силуэт ненадолго мерцает.",
                4 => "Восемь лап, чешуя и низкое тяжёлое тело.",
                _ => "Шерсть овцы. Глаза человеческие. Сервисная защёлка у окна приёмки.",
            };
            string english = sorting.Index == 7 ? "Sheep's wool. Human eyes. The service latch is by the intake window." : sorting.Features;
            Say(UiLanguage.Text(russian, english), 7f);
        }

        internal void ConfirmShiftAction(StationCommand command, int delta, ulong sender, ConveyorPlayerInteraction actor)
        {
            if (command == StationCommand.Inspect && !sorting.MarkInspected(actor)) return;
            if (ShiftEvents) ShiftEvents.Accept(command, sender);
            if (sheepRound && sheepRound.IsSpawned) sheepRound.SendStationAccepted(command, delta);
            else ShowAcceptedStation(command, delta);
        }
    }
}
