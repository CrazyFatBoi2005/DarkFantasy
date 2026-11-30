using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class DoorInteract : NetworkBehaviour
    {
        [SerializeField] private Vector3 openEuler = new(0, 100, 0);
        [SerializeField] private bool storyDriven;
        [SerializeField, Tooltip("Optional replacement for the standard opening creak.")] private AudioClip openingSound;
        private readonly NetworkVariable<bool> open = new();
        private Quaternion closed;
        private bool localOpen;
        private bool previousOpen;

        private bool IsOpen => IsSpawned && !storyDriven ? open.Value : localOpen;
        public bool Open => IsOpen;
        internal bool ClearForFrank => IsOpen && Quaternion.Angle(transform.localRotation, closed * Quaternion.Euler(openEuler)) < 12f;
        public bool IsClosed => Quaternion.Angle(transform.localRotation, closed) < .5f;
        public string Label => IsOpen ? "close door" : "open door";

        public void Configure(float angle, bool controlledByStory = false)
        { openEuler = new Vector3(0, angle, 0); storyDriven = controlledByStory; }

        private void Awake() => closed = transform.localRotation;

        public override void OnNetworkSpawn() => previousOpen = IsOpen;

        public bool CanToggle(ConveyorPlayerInteraction actor)
        {
            if (storyDriven || !isActiveAndEnabled || !actor || DarkFantasy.EventFocus.PlayerActionLocks.Blocks(actor)
                || !DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(actor)) return false;
            var panel = GetComponentInChildren<Collider>();
            return panel && actor.CanReach(transform, panel);
        }

        public void Toggle(ConveyorPlayerInteraction actor)
        {
            if (storyDriven) return;
            if (!IsSpawned) localOpen = !localOpen;
            else if (actor && actor.TryGetComponent<NetworkObject>(out var player) && player.IsOwner) RequestRpc();
        }

        internal void ApplyStoryState(bool value)
        {
            storyDriven = true;
            localOpen = value;
        }

        public void SetOpen(bool value) => SetOpen(value, false);

        internal void SetOpen(bool value, bool snap, bool silent = false)
        {
            if (!IsSpawned || storyDriven) localOpen = value;
            else if (IsServer) open.Value = value;
            if ((snap || silent) && IsOpen == value)
            {
                previousOpen = value;
                if (snap) transform.localRotation = value ? closed * Quaternion.Euler(openEuler) : closed;
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestRpc(RpcParams rpc = default)
        {
            if (!NetworkManager.ConnectedClients.TryGetValue(rpc.Receive.SenderClientId, out var client)
                || !client.PlayerObject || !client.PlayerObject.TryGetComponent<ConveyorPlayerInteraction>(out var actor)
                || !CanToggle(actor)) return;
            open.Value = !open.Value;
        }

        private void Update()
        {
            bool opening = IsOpen;
            if (opening && !previousOpen)
                FarmAudio.World(openingSound ? openingSound : FarmAudio.Clip("PorchDoor"), transform.position);
            previousOpen = opening;
            var target = opening ? closed * Quaternion.Euler(openEuler) : closed;
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation, target, 165f * Time.deltaTime);
        }
    }
}
