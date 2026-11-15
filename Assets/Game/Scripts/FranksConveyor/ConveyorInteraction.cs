using UnityEngine;
using UnityEngine.InputSystem;
using DarkFantasy.Locomotion;

namespace DarkFantasy.FranksConveyor
{
    public enum FarmAction { LiftUp, LiftDown, LiftToggle, StartDelivery, Inspect, Catalogue, Operator, Clerk, Release, Rest, Key, Exit, Portal, Ritual, Feed, Pump, Brush, Game, Lore, Door }

    public sealed class ConveyorInteraction : MonoBehaviour
    {
        [SerializeField] private FarmAction action;
        [SerializeField] private string label;
        [SerializeField] private ConveyorLevel level;
        [SerializeField] private RuneFreightLift lift;
        public FarmAction Action => action;
        public RuneFreightLift Lift => lift;
        public bool MayRequestTrip(bool goUp) => goUp || !level || level.CanUseSurfaceLift;
        public string Label => TryGetComponent<DoorInteract>(out var door) ? door.Label : label;
        public bool Available => (!level || !level.SurfaceIntakeInProgress || action != FarmAction.Exit)
            && (!TryGetComponent<FarmBenchSeat>(out var bench) || bench.IsFree);
        private bool Up => action == FarmAction.LiftToggle ? !lift.AtUpper : action == FarmAction.LiftUp;

        public bool CanUse(ConveyorPlayerInteraction actor)
        {
            if (!isActiveAndEnabled || !Available) return false;
            if (TryGetComponent<FarmBenchSeat>(out var bench)) return bench.CanSit(actor);
            if (TryGetComponent<DoorInteract>(out var door)) return door.CanToggle(actor);
            if (!lift) return true;
            var network = FarmLiftNetwork.Active;
            return network && network.IsSpawned ? network.CanRequest(this, actor)
                : lift.Cabin && !lift.IsMoving && MayRequestTrip(Up) && lift.TravelSeconds(Up) >= .05f;
        }

        public void Configure(FarmAction value, string text, ConveyorLevel owner, RuneFreightLift freight = null)
        { action=value; label=text; level=owner; lift=freight; }
        public void Use() => Use(null);
        public void Use(ConveyorPlayerInteraction actor)
        {
            if (!Available || (actor && !CanUse(actor))) return;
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
            else if(level!=null) level.Interact(action);
        }
    }

}
