using UnityEngine;
using UnityEngine.InputSystem;
using DarkFantasy.Locomotion;

namespace DarkFantasy.FranksConveyor
{
    public enum FarmAction { LiftUp, LiftDown, LiftToggle, StartDelivery, Inspect, Catalogue, Operator, Clerk, Release, Rest, Key, Exit, Portal, Ritual, Feed, Pump, Brush, Game, Lore, Door, Crank, WindowLadder, RecoverSheep, CellKey, CellDoor, RepeatLesson, Signal, PreviousDock, NextDock, ManifestSpecies, ManifestPen, CataloguePrevious, CatalogueNext, ManifestHandoff }

    public sealed class ConveyorInteraction : MonoBehaviour
    {
        [SerializeField] private FarmAction action;
        [SerializeField] private string label;
        [SerializeField] private ConveyorLevel level;
        [SerializeField] private RuneFreightLift lift;
        public FarmAction Action => action;
        public Transform OutlineRoot => action == FarmAction.Crank
            && TryGetComponent<WellCrank>(out var crank) && crank.VisualRoot ? crank.VisualRoot : transform;
        public RuneFreightLift Lift => lift;
        public bool MayRequestTrip(bool goUp) => goUp || !level || level.CanUseSurfaceLift;
        public string Label => level && level.TryPanelLabel(action, out string prompt) ? prompt : action switch
        {
            FarmAction.WindowLadder when TryGetComponent<HouseWindowLadder>(out var ladder) && ladder.NeedsRaising => "Поднять лестницу",
            FarmAction.Portal when level && level.NightSheepDelivered => "Return to the castle",
            FarmAction.CellDoor when level && level.LocalCanReachCellLatch => "Дотянуться до задвижки",
            FarmAction.CellDoor => label,
            _ => TryGetComponent<DoorInteract>(out var door) ? door.Label : label,
        };
        public bool Available => (!level || !level.SurfaceIntakeInProgress || action != FarmAction.Exit)
            && (action != FarmAction.RecoverSheep || level && level.CanRecoverSheep)
            && (!TryGetComponent<FarmBenchSeat>(out var bench) || bench.IsFree);
        private bool Up => action == FarmAction.LiftToggle ? !lift.AtUpper : action == FarmAction.LiftUp;

        public bool CanUse(ConveyorPlayerInteraction actor)
        {
            if (!isActiveAndEnabled || !Available) return false;
            if (action == FarmAction.WindowLadder) return TryGetComponent<HouseWindowLadder>(out var ladder) && ladder.CanUse(actor);
            if (action is FarmAction.CellKey or FarmAction.CellDoor)
                return level && level.CanUseNightCell(action, actor);
            if (action == FarmAction.Crank) return TryGetComponent<WellCrank>(out var crank) && crank.CanTurn(actor);
            if (TryGetComponent<FarmBenchSeat>(out var bench)) return bench.CanSit(actor);
            if (TryGetComponent<DoorInteract>(out var door)) return door.CanToggle(actor);
            if (!lift) return true;
            var network = FarmLiftNetwork.Active;
            return network && network.IsSpawned ? network.CanRequest(this, actor)
                : lift.Cabin && !lift.IsMoving && MayRequestTrip(Up) && lift.TravelSeconds(Up) >= .05f;
        }

        private void Start() =>
            DarkFantasy.Interaction.InteractionVolume.Ensure(this, DarkFantasy.Interaction.InteractionVolume.FindPhysical(this));

        public void Configure(FarmAction value, string text, ConveyorLevel owner, RuneFreightLift freight = null)
        { action=value; label=text; level=owner; lift=freight; }
        public void UseHeld(ConveyorPlayerInteraction actor, float seconds)
        {
            if (action == FarmAction.Crank && isActiveAndEnabled && Available && TryGetComponent<WellCrank>(out var crank))
                crank.TryTurn(actor, seconds);
        }

        public void Use() => Use(null);
        public void Use(ConveyorPlayerInteraction actor)
        {
            if (action == FarmAction.Crank) return;
            if (!Available || (actor && !CanUse(actor))) return;
            if (action == FarmAction.WindowLadder)
            {
                if (TryGetComponent<HouseWindowLadder>(out var ladder)) ladder.Use(actor);
                return;
            }
            if (action is FarmAction.CellKey or FarmAction.CellDoor)
            {
                if (level) level.UseNightCell(action, actor);
                return;
            }
            if (actor && TryGetComponent<FarmBenchSeat>(out var seat)) { seat.Toggle(actor); return; }
            if (TryGetComponent<DoorInteract>(out var door))
            {
                door.Toggle(actor);
                return;
            }
            if (lift != null)
            {
                if (FarmLiftNetwork.Active && FarmLiftNetwork.Active.IsSpawned)
                {
                    if (actor) FarmLiftNetwork.Active.Request(this);
                    return;
                }
                if (MayRequestTrip(Up)) lift.Request(Up);
            }
            else if(level!=null) level.InteractFrom(action, actor);
        }
    }

}
