using UnityEngine;
using UnityEngine.InputSystem;
using DarkFantasy.Locomotion;

namespace DarkFantasy.FranksConveyor
{
    public enum FarmAction { LiftUp, LiftDown, LiftToggle, StartDelivery, Inspect, Catalogue, Operator, Clerk, Release, Rest, Key, Exit, Portal, Ritual, Feed, Pump, Brush, Game, Lore }

    public sealed class ConveyorInteraction : MonoBehaviour
    {
        [SerializeField] private FarmAction action;
        [SerializeField] private string label;
        [SerializeField] private ConveyorLevel level;
        [SerializeField] private RuneFreightLift lift;
        public FarmAction Action => action;
        public string Label => label;
        public void Configure(FarmAction value, string text, ConveyorLevel owner, RuneFreightLift freight = null)
        { action=value; label=text; level=owner; lift=freight; }
        public void Use()
        {
            if (lift != null)
            {
                if (action==FarmAction.LiftToggle) lift.Request(!lift.AtUpper);
                else lift.Request(action==FarmAction.LiftUp);
            }
            else if(level!=null) level.Interact(action);
        }
    }

}
