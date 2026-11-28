using DarkFantasy.FranksConveyor;
using UnityEngine;

namespace DarkFantasy.Castle
{
    public sealed class CastleHubDoorInitialState : MonoBehaviour
    {
        [SerializeField, Tooltip("Shared door whose authored hinge remains the closed pose.")] private DoorInteract door;
        public void Configure(DoorInteract value) => door = value;
        private void Start() { if (door) door.SetOpen(true); }
    }
}
