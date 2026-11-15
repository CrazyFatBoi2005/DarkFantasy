using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class DoorInteract : NetworkBehaviour
    {
        [SerializeField] private Vector3 openEuler = new(0, 100, 0);
        private readonly NetworkVariable<bool> open = new();
        private Quaternion closed;
        private bool localOpen;
        private bool IsOpen => IsSpawned ? open.Value : localOpen;
        public string Label => IsOpen ? "закрыть дверь" : "открыть дверь";

        private void Awake() => closed = transform.localRotation;

        public void Toggle(ConveyorPlayerInteraction actor)
        {
            if (!IsSpawned) localOpen = !localOpen;
            else if (actor && actor.TryGetComponent<NetworkObject>(out var player) && player.IsOwner) RequestRpc();
        }

        public void SetOpen(bool value)
        {
            if (!IsSpawned) localOpen = value;
            else if (IsServer) open.Value = value;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestRpc(RpcParams rpc = default)
        {
            if (!NetworkManager.ConnectedClients.TryGetValue(rpc.Receive.SenderClientId, out var client) || !client.PlayerObject
                || DarkFantasy.EventFocus.PlayerActionLocks.Blocks(client.PlayerObject)
                || !DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(client.PlayerObject)) return;
            var eye = client.PlayerObject.transform.position + Vector3.up * 1.2f;
            var panel = GetComponentInChildren<Collider>();
            if (!panel) return;
            var offset = panel.ClosestPoint(eye) - eye;
            if (offset.sqrMagnitude > 3.5f * 3.5f) return;
            foreach (var hit in Physics.RaycastAll(eye, offset.normalized, offset.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(client.PlayerObject.transform)) return;
            open.Value = !open.Value;
        }

        private void Update()
        {
            var target = IsOpen ? closed * Quaternion.Euler(openEuler) : closed;
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation, target, 165f * Time.deltaTime);
        }
    }
}
