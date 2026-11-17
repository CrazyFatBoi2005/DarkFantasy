using System;
using System.Runtime.CompilerServices;
using DarkFantasy.Skeleton;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Items
{
    public interface IArtifactCarryReceiver { void ApplyNetworkHeldItem(HeldItem item, bool held); }

    public struct ArtifactCarrySnapshot : INetworkSerializable, IEquatable<ArtifactCarrySnapshot>
    {
        public ulong Carrier, Revision;
        public Vector3 Position, Velocity, LaunchOrigin, LaunchGravity;
        public float LaunchDamping, LaunchRadius;
        public bool Thrown;
        public Quaternion Rotation;
        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        { s.SerializeValue(ref Carrier); s.SerializeValue(ref Revision); s.SerializeValue(ref Position); s.SerializeValue(ref Velocity); s.SerializeValue(ref Rotation); s.SerializeValue(ref Thrown); s.SerializeValue(ref LaunchOrigin); s.SerializeValue(ref LaunchGravity); s.SerializeValue(ref LaunchDamping); s.SerializeValue(ref LaunchRadius); }
        public bool Equals(ArtifactCarrySnapshot other) => Carrier == other.Carrier && Revision == other.Revision && Position == other.Position && Rotation == other.Rotation && Velocity == other.Velocity;
    }

    [DisallowMultipleComponent, RequireComponent(typeof(NetworkObject), typeof(HeldItem))]
    public sealed class NetworkArtifactCarry : NetworkBehaviour
    {
        [SerializeField, Min(.1f)] private float pickupRange = 3f;
        [SerializeField, Min(.01f)] private float snapshotInterval = .05f;
        [SerializeField, Min(0f)] private float maximumThrowSpeed = 25f;
        [SerializeField] private LayerMask obstacles = ~0;
        private static ConditionalWeakTable<NetworkManager, ArtifactCarryRegistry> registries = new ConditionalWeakTable<NetworkManager, ArtifactCarryRegistry>();
        private readonly NetworkVariable<ArtifactCarrySnapshot> snapshot = new NetworkVariable<ArtifactCarrySnapshot>(new ArtifactCarrySnapshot { Carrier = ArtifactCarryRegistry.Nobody, Rotation = Quaternion.identity });
        private HeldItem item;
        private ItemHands appliedHands;
        private ulong appliedRevision;
        private double nextSnapshot, nextRequest;
        private ThrowLaunch? pendingLaunch;
        private Rigidbody body;
        public ArtifactCarrySnapshot Snapshot => snapshot.Value;
        public string LastTakeRejection { get; private set; }
        public HeldItem Item => item ? item : item = GetComponent<HeldItem>();
        public bool NetworkActive => IsSpawned && NetworkManager != null && NetworkManager.IsListening;
        public event Action<ArtifactCarrySnapshot> Changed;
        private ArtifactCarryRegistry Registry => registries.GetValue(NetworkManager, _ => new ArtifactCarryRegistry());
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetStatics() => registries = new ConditionalWeakTable<NetworkManager, ArtifactCarryRegistry>();
        private void Awake()
        {
            // Carrier snapshots own socket attachment; NGO parenting only accepts NetworkObject parents.
            var networkObject = GetComponent<NetworkObject>();
            if (networkObject) networkObject.AutoObjectParentSync = false;
        }
        public override void OnNetworkSpawn()
        {
            item = GetComponent<HeldItem>(); body = GetComponent<Rigidbody>(); NetworkObject.AutoObjectParentSync = false;
            snapshot.OnValueChanged += OnChanged;
            if (IsServer)
            {
                Registry.Register(NetworkObjectId); NetworkObject.DontDestroyWithOwner = true;
                snapshot.Value = new ArtifactCarrySnapshot { Carrier = ArtifactCarryRegistry.Nobody, Revision = 1, Position = transform.position, Rotation = transform.rotation };
                NetworkManager.OnClientDisconnectCallback += Disconnected;
            }
            Apply(snapshot.Value);
        }
        public override void OnNetworkDespawn()
        {
            snapshot.OnValueChanged -= OnChanged;
            if (IsServer && NetworkManager != null) { Registry.Remove(NetworkObjectId); NetworkManager.OnClientDisconnectCallback -= Disconnected; }
            ClearApplied(Vector3.zero); appliedRevision = 0;
        }
        private void Disconnected(ulong client)
        {
            var holder = Holder();
            if (holder == null || holder.OwnerClientId == client) ServerRelease();
        }
        public NetworkObject Holder() => NetworkManager != null && NetworkManager.SpawnManager != null && NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(snapshot.Value.Carrier, out var obj) ? obj : null;
        public bool ValidateHolder(ulong sender, ulong revision)
        {
            var holder = Holder();
            return IsServer && holder != null && holder.OwnerClientId == sender && Registry.IsHolder(NetworkObjectId, holder.NetworkObjectId, revision) && Eligible(holder, false);
        }
        public bool RequestTake(ItemHands hands)
        {
            var actor = hands ? hands.GetComponent<NetworkObject>() : null;
            if (!NetworkActive || !actor || !actor.IsOwner) return false;
            TakeRpc(actor.NetworkObjectId, snapshot.Value.Revision); return true;
        }
        public bool RequestRelease(ItemHands hands, Vector3 velocity)
        {
            var actor = hands ? hands.GetComponent<NetworkObject>() : null;
            if (!NetworkActive || !actor || !actor.IsOwner || snapshot.Value.Carrier != actor.NetworkObjectId || !Finite(velocity)) return false;
            ReleaseRpc(snapshot.Value.Revision, Vector3.ClampMagnitude(velocity, maximumThrowSpeed)); return true;
        }
        public bool RequestRelease(ItemHands hands, ThrowLaunch launch)
        {
            var actor = hands ? hands.GetComponent<NetworkObject>() : null;
            if (!NetworkActive || !actor || !actor.IsOwner || snapshot.Value.Carrier != actor.NetworkObjectId) return false;
            ThrowRpc(snapshot.Value.Revision, launch.Origin, launch.Velocity, launch.Gravity, launch.Damping, launch.Radius); return true;
        }
        /// <summary>Owner: ask the server to set the held item down at a pose (a put-down, not a throw).</summary>
        public bool RequestPlace(ItemHands hands, Vector3 position, Quaternion rotation)
        {
            var actor = hands ? hands.GetComponent<NetworkObject>() : null;
            if (!NetworkActive || !actor || !actor.IsOwner || snapshot.Value.Carrier != actor.NetworkObjectId || !Finite(position)) return false;
            PlaceRpc(snapshot.Value.Revision, position, rotation); return true;
        }
        [Rpc(SendTo.Server, RequireOwnership = false)] private void PlaceRpc(ulong revision, Vector3 position, Quaternion rotation, RpcParams rpc = default)
        {
            var holder = Holder();
            if (holder == null || holder.OwnerClientId != rpc.Receive.SenderClientId || !Finite(position) || !Registry.IsHolder(NetworkObjectId, holder.NetworkObjectId, revision)
                || !AcceptRequest() || Vector3.Distance(position, holder.transform.position + Vector3.up * 1.2f) > pickupRange) return;
            ServerPlace(position, rotation);
        }
        /// <summary>Server: release the held item and rest it at a pose, with no velocity. Counts as a put-down for every listener.</summary>
        public bool ServerPlace(Vector3 position, Quaternion rotation)
        {
            if (!IsServer || !Finite(position) || !Registry.TryGet(NetworkObjectId, out var state) || state.Carrier == ArtifactCarryRegistry.Nobody) return false;
            if (!Registry.Release(NetworkObjectId, state.Carrier, state.Revision)) return false;
            Publish(Vector3.zero);                     // leaves the hand (the release is applied right here on the server)
            transform.SetPositionAndRotation(position, rotation);
            if (body) { body.position = position; body.rotation = rotation; if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; } }
            Physics.SyncTransforms();
            Publish(Vector3.zero);                     // and every peer sees it resting at the chosen spot
            return true;
        }
        [Rpc(SendTo.Server, RequireOwnership = false)] private void ThrowRpc(ulong revision, Vector3 origin, Vector3 velocity, Vector3 gravity, float damping, float radius, RpcParams rpc = default)
        {
            var holder = Holder();
            if (holder == null || holder.OwnerClientId != rpc.Receive.SenderClientId || !Registry.IsHolder(NetworkObjectId, holder.NetworkObjectId, revision) || !AcceptRequest()
                || !Finite(origin) || !Finite(velocity) || !Finite(gravity) || !float.IsFinite(damping) || !float.IsFinite(radius)
                || Vector3.Distance(origin, holder.transform.position) > pickupRange || damping < 0 || damping > 20 || radius < .01f || radius > 2 || gravity != Physics.gravity) return;
            pendingLaunch = new ThrowLaunch(origin, Vector3.ClampMagnitude(velocity, maximumThrowSpeed), gravity, damping, radius);
            ServerRelease(pendingLaunch.Value.Velocity);
        }
        [Rpc(SendTo.Server, RequireOwnership = false)] private void TakeRpc(ulong actorId, ulong revision, RpcParams rpc = default)
        {
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(actorId, out var actor) || actor.OwnerClientId != rpc.Receive.SenderClientId) { LastTakeRejection = "Actor ownership"; return; }
            if (!Eligible(actor, true))
            {
                var h = actor.GetComponent<ItemHands>(); var sk = actor.GetComponent<SkeletonBody>();
                LastTakeRejection = "Actor unavailable: held=" + (h ? h.Held : null) + ", free=" + (h && h.HasFreeHand) + ", interact=" + (!sk || sk.CanInteract);
                return;
            }
            if (!AcceptRequest()) { LastTakeRejection = "Request rate"; return; }
            Vector3 start = actor.transform.position + Vector3.up * 1.2f;
            if ((transform.position - start).sqrMagnitude > pickupRange * pickupRange) { LastTakeRejection = "Out of pickup range " + Vector3.Distance(transform.position, start); return; }
            if (Occluded(start, actor.transform)) { LastTakeRejection = "Pickup obstructed"; return; }
            if (!Registry.Take(NetworkObjectId, actorId, revision)) { LastTakeRejection = "Stale carrier revision"; return; }
            LastTakeRejection = null; Publish();
        }
        [Rpc(SendTo.Server, RequireOwnership = false)] private void ReleaseRpc(ulong revision, Vector3 velocity, RpcParams rpc = default)
        {
            // Release remains possible when a character has just lost their interaction capability.
            var holder = Holder();
            if (holder == null || holder.OwnerClientId != rpc.Receive.SenderClientId || !Finite(velocity) || !Registry.IsHolder(NetworkObjectId, holder.NetworkObjectId, revision) || !AcceptRequest()) return;
            ServerRelease(Vector3.ClampMagnitude(velocity, maximumThrowSpeed));
        }
        public bool ServerRelease(Vector3 velocity = default)
        {
            if (!IsServer || !Registry.TryGet(NetworkObjectId, out var state) || state.Carrier == ArtifactCarryRegistry.Nobody) return false;
            if (!Registry.Release(NetworkObjectId, state.Carrier, state.Revision)) return false;
            Publish(velocity); return true;
        }
        public void ServerRestoreCheckpointPose(Pose pose)
        {
            if (!IsSpawned || !IsServer) return;
            ServerRelease();
            pendingLaunch = null;
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            if (body)
            {
                body.position = pose.position;
                body.rotation = pose.rotation;
                if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
            }
            Publish(Vector3.zero);
        }
        public bool ServerGive(NetworkObject recipient)
        {
            if (!IsServer || !Eligible(recipient, true) || !Registry.Take(NetworkObjectId,recipient.NetworkObjectId,snapshot.Value.Revision)) return false;
            Publish();
            return true;
        }
        public bool ServerTransfer(NetworkObject recipient)
        {
            var holder = Holder();
            if (!IsServer || holder == null || recipient == null || recipient.NetworkManager != NetworkManager || !Eligible(recipient, true) || Vector3.Distance(holder.transform.position, recipient.transform.position) > pickupRange) return false;
            if (!Registry.Transfer(NetworkObjectId, holder.NetworkObjectId, recipient.NetworkObjectId, snapshot.Value.Revision)) return false;
            Publish(); return true;
        }
        private bool AcceptRequest()
        {
            double now = NetworkManager.ServerTime.Time;
            if (now < nextRequest) return false;
            nextRequest = now + .02; return true;
        }
        private bool Eligible(NetworkObject actor, bool requireFree)
        {
            if (!actor || !actor.IsSpawned || actor.NetworkManager != NetworkManager) return false;
            var player = actor.GetComponent<DarkFantasy.Net.NetPlayer>();
            if (player && player.ArtifactActionsBlocked) return false;
            var hands = actor.GetComponent<ItemHands>(); var skeleton = actor.GetComponent<SkeletonBody>();
            if (!hands || skeleton && (skeleton.Blocked || !skeleton.HasHead || skeleton.ArmCount == 0
                || skeleton.World && skeleton.World.Carried(skeleton.BodyId))) return false;
            if (requireFree && (DarkFantasy.EventFocus.PlayerActionLocks.Blocks(hands) || skeleton && !skeleton.CanInteract)) return false;
            return !requireFree || !Registry.HasItem(actor.NetworkObjectId) && hands.HasFreeHand && hands.CanCarryItem(Item);
        }
        private bool Occluded(Vector3 start, Transform actor)
        {
            Vector3 delta = transform.position - start;
            foreach (var hit in Physics.RaycastAll(start, delta.normalized, delta.magnitude, obstacles, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(actor) && !hit.transform.IsChildOf(transform)) return true;
            return false;
        }
        private void Publish(Vector3 velocity = default)
        {
            if (!Registry.TryGet(NetworkObjectId, out var entry)) return;
            var value = new ArtifactCarrySnapshot { Carrier = entry.Carrier, Revision = entry.Revision, Position = transform.position, Rotation = transform.rotation, Velocity = velocity };
            if (pendingLaunch.HasValue) { var launch = pendingLaunch.Value; value.Thrown = true; value.LaunchOrigin = launch.Origin; value.LaunchGravity = launch.Gravity; value.LaunchDamping = launch.Damping; value.LaunchRadius = launch.Radius; pendingLaunch = null; }
            snapshot.Value = value; Apply(value);
        }
        private void OnChanged(ArtifactCarrySnapshot before, ArtifactCarrySnapshot after) { Apply(after); Changed?.Invoke(after); }
        private void ClearApplied(Vector3 velocity, ThrowLaunch? launch = null)
        {
            if (appliedHands)
                foreach (var component in appliedHands.GetComponents<MonoBehaviour>())
                    if (component is IArtifactCarryReceiver receiver) receiver.ApplyNetworkHeldItem(Item, false);
            appliedHands = null;
            if (Item.IsHeld) { if (launch.HasValue) Item.Release(launch.Value); else Item.Release(velocity); }
        }
        private void Apply(ArtifactCarrySnapshot value)
        {
            if (value.Revision != appliedRevision)
            {
                if (appliedHands || appliedRevision != 0 && Item.IsHeld)
                    ClearApplied(value.Velocity, value.Thrown ? new ThrowLaunch(value.LaunchOrigin, value.Velocity, value.LaunchGravity, value.LaunchDamping, value.LaunchRadius) : (ThrowLaunch?)null);
                var holder = Holder();
                if (value.Carrier != ArtifactCarryRegistry.Nobody && !holder) return;
                if (holder)
                {
                    var candidate = holder.GetComponent<ItemHands>();
                    if (!candidate || !candidate.RightSocket) return;
                    foreach (var component in candidate.GetComponents<MonoBehaviour>())
                        if (component is IArtifactCarryReceiver receiver) receiver.ApplyNetworkHeldItem(Item, true);
                    // The holder may arrive before its skeleton-capacity snapshot. Retry until adoption really succeeds.
                    if (candidate.Held != Item || !Item.IsHeld) return;
                    appliedHands = candidate;
                }
                appliedRevision = value.Revision;
            }
            if (!IsServer && value.Carrier == ArtifactCarryRegistry.Nobody) transform.SetPositionAndRotation(value.Position, value.Rotation);
            if (!IsServer && body) body.isKinematic = true;
        }
        private void LateUpdate()
        {
            if (!NetworkActive) return;
            if (!IsServer) { if (appliedRevision != snapshot.Value.Revision) Apply(snapshot.Value); return; }
            if (snapshot.Value.Carrier != ArtifactCarryRegistry.Nobody)
            {
                var holder = Holder();
                if (holder == null || !Eligible(holder, false) || !Item.IsHeld) ServerRelease();
            }
            if (NetworkManager.ServerTime.Time < nextSnapshot) return;
            nextSnapshot = NetworkManager.ServerTime.Time + snapshotInterval;
            if (snapshot.Value.Carrier == ArtifactCarryRegistry.Nobody) Publish(body ? body.linearVelocity : Vector3.zero);
        }
        public static bool Finite(Vector3 value) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
    }
}
