using DarkFantasy.EventFocus;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.Skeleton;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(NetworkObject))]
    [DisallowMultipleComponent]
    public sealed class FarmBenchSeat : NetworkBehaviour
    {
        [SerializeField] private Transform seated;
        [SerializeField] private Transform standing;
        [SerializeField] private Collider seatCollider;
        private readonly NetworkVariable<ulong> occupant = new(ulong.MaxValue);
        private ConveyorPlayerInteraction applied;
        public bool IsFree => IsSpawned ? occupant.Value == ulong.MaxValue : !applied;

        public void Configure(Transform seatedFeet, Transform exitFeet, Collider surface)
        { seated=seatedFeet; standing=exitFeet; seatCollider=surface; }

        public void Toggle(ConveyorPlayerInteraction actor)
        {
            if (!actor) return;
            if (IsSpawned) ToggleRpc();
            else if (applied == actor) Stand(actor);
            else if (!applied && CanSit(actor)) Sit(actor);
        }

        [Rpc(SendTo.Server, InvokePermission=RpcInvokePermission.Everyone)]
        private void ToggleRpc(RpcParams rpc=default)
        {
            if (!NetworkManager.ConnectedClients.TryGetValue(rpc.Receive.SenderClientId,out var client) ||
                !client.PlayerObject || !client.PlayerObject.TryGetComponent<ConveyorPlayerInteraction>(out var actor)) return;
            if (occupant.Value == client.PlayerObject.NetworkObjectId) Stand(actor);
            else if (IsFree && CanSit(actor)) Sit(actor);
        }

        private bool CanSit(ConveyorPlayerInteraction actor)
        {
            if (!actor.TryGetComponent<ProceduralRig>(out _) || actor.Bench ||
                PlayerActionLocks.Blocks(actor) || !SkeletonBody.AllowsBodyInput(actor)) return false;
            var eye=actor.transform.position+Vector3.up*1.2f;
            var offset=seatCollider.ClosestPoint(eye)-eye;
            if (offset.sqrMagnitude>3.5f*3.5f || transform.InverseTransformPoint(actor.transform.position).z<-.12f) return false;
            foreach (var hit in Physics.RaycastAll(eye,offset.normalized,offset.magnitude,~0,QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(actor.transform)) return false;
            return true;
        }

        private void Sit(ConveyorPlayerInteraction actor)
        {
            if (IsSpawned) occupant.Value=actor.GetComponent<NetworkObject>().NetworkObjectId;
            Place(actor,seated);
            Apply(actor);
        }

        private void Stand(ConveyorPlayerInteraction actor)
        {
            var controller=actor.GetComponent<CharacterController>();
            Vector3 centre=standing.position+standing.rotation*controller.center;
            float h=Mathf.Max(0,controller.height*.5f-controller.radius);
            foreach(var blocker in Physics.OverlapCapsule(centre+Vector3.up*h,centre-Vector3.up*h,
                controller.radius*.9f,~0,QueryTriggerInteraction.Ignore))
                if (!blocker.transform.IsChildOf(actor.transform)) return;
            Place(actor,standing);
            Clear();
        }

        private void Clear()
        {
            if (IsSpawned && IsServer) occupant.Value=ulong.MaxValue;
            Apply(null);
        }

        private void Update()
        {
            if (!IsSpawned) return;
            ConveyorPlayerInteraction actor=null;
            if (!IsFree && NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(occupant.Value,out var target))
                actor=target.GetComponent<ConveyorPlayerInteraction>();
            if (IsServer && !IsFree && (!actor || !SkeletonBody.AllowsBodyInput(actor) ||
                Vector3.Distance(actor.transform.position,seated.position)>1.25f ||
                (actor.TryGetComponent<PlayerImpactReceiver>(out var impact) && impact.Ragdoll &&
                    (impact.Ragdoll.KnockedDown || impact.Ragdoll.Rising || impact.Ragdoll.Dead))))
            { Clear(); return; }
            Apply(actor);
        }

        private void Apply(ConveyorPlayerInteraction actor)
        {
            if (actor == applied) return;
            if (applied)
            {
                applied.Bench=null;
                applied.GetComponent<ProceduralRig>().SeatedHipHeight=null;
                if (applied.TryGetComponent<PlayerBodyMover>(out var oldMover)) oldMover.ResetMotionAfterRecovery();
            }
            applied=actor;
            if (!applied) return;
            applied.Bench=this;
            applied.GetComponent<ProceduralRig>().SeatedHipHeight=seatCollider.bounds.max.y+.10f;
            if (applied.TryGetComponent<PlayerBodyMover>(out var mover) && mover.isActiveAndEnabled)
            {
                mover.ResetMotionAfterRecovery();
                mover.SetEventFocusLook(seated.rotation);
            }
        }

        private static void Place(ConveyorPlayerInteraction actor,Transform anchor)
        {
            if (actor.TryGetComponent<NetPlayer>(out var net) && net.IsSpawned)
                net.Teleport(anchor.position,anchor.rotation);
            else
            {
                var body=actor.GetComponent<CharacterController>();
                bool on=body.enabled;
                body.enabled=false;
                actor.transform.SetPositionAndRotation(anchor.position,anchor.rotation);
                body.enabled=on;
            }
        }

        public override void OnNetworkDespawn() => Apply(null);
        private void OnDisable() => Apply(null);
    }
}
