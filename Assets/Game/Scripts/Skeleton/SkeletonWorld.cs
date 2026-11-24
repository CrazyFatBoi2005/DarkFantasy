using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Skeleton
{
    public enum SkullPullPhase : byte { Idle, Pull, Windup, Release }

    public struct SkeletonPartSnapshot : INetworkSerializable, IEquatable<SkeletonPartSnapshot>
    {
        public ulong Id, OriginalBody, Target;
        public SkeletonSlot Slot;
        public PartLocation Location;
        public uint Revision;
        public byte DeathStage; // 0: alive, 1: airborne skull, 2: landed
        public Vector3 DeathVelocity;
        public double ReviveStart;
        public Vector3 RevivePosition;
        public Quaternion ReviveRotation;
        public float Health;
        public bool Returning;
        public Vector3 ReturnDirection, PullDirection;
        public SkullPullPhase PullPhase;
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 ForearmPosition, HandPosition;
        public Quaternion ForearmRotation, HandRotation;
        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref Id); s.SerializeValue(ref OriginalBody); s.SerializeValue(ref Target);
            s.SerializeValue(ref Slot); s.SerializeValue(ref Location); s.SerializeValue(ref Revision);
            s.SerializeValue(ref DeathStage); s.SerializeValue(ref DeathVelocity);
            s.SerializeValue(ref ReviveStart); s.SerializeValue(ref RevivePosition);
            s.SerializeValue(ref ReviveRotation); s.SerializeValue(ref Health);
            s.SerializeValue(ref Returning);
            s.SerializeValue(ref ReturnDirection);
            s.SerializeValue(ref PullDirection); s.SerializeValue(ref PullPhase);
            s.SerializeValue(ref Position); s.SerializeValue(ref Rotation);
            s.SerializeValue(ref ForearmPosition); s.SerializeValue(ref ForearmRotation);
            s.SerializeValue(ref HandPosition); s.SerializeValue(ref HandRotation);
        }
        public bool Equals(SkeletonPartSnapshot other) => Id == other.Id && OriginalBody == other.OriginalBody
            && Target == other.Target && Slot == other.Slot && Location == other.Location && Revision == other.Revision
            && DeathStage == other.DeathStage && DeathVelocity == other.DeathVelocity
            && ReviveStart == other.ReviveStart && RevivePosition.Equals(other.RevivePosition)
            && ReviveRotation.Equals(other.ReviveRotation) && Health == other.Health
            && Returning == other.Returning && ReturnDirection.Equals(other.ReturnDirection)
            && PullDirection.Equals(other.PullDirection) && PullPhase == other.PullPhase
            && Position == other.Position && Rotation.Equals(other.Rotation)
            && ForearmPosition == other.ForearmPosition && ForearmRotation.Equals(other.ForearmRotation)
            && HandPosition == other.HandPosition && HandRotation.Equals(other.HandRotation);
    }

    /// <summary>One authority for all parts. Commands reference revisions rather than client ownership transfers.</summary>
    public sealed partial class SkeletonWorld : NetworkBehaviour
    {
        [Header("Assembly")]
        [SerializeField, Min(.1f)] private float interactionDistance = 3f;
        [SerializeField, Min(.02f)] private float snapshotInterval = .1f;
        [Header("Recovery")]
        [SerializeField] private float lostBelow = -30f;
        [SerializeField, Min(1f)] private float returnHeight = 4f;
        [SerializeField] private LayerMask groundMask = ~0;
        [Header("Skull")]
        [SerializeField, Min(0f)] private float hopSpeed = 2f;
        [SerializeField, Min(0f)] private float hopUpSpeed = 3f;
        [SerializeField, Min(.05f)] private float hopInterval = .4f;
        [SerializeField, Min(.01f)] private float pullSpeed = 1.6f;
        [SerializeField, Min(.01f)] private float pullAcceleration = 12f;
        [SerializeField, Min(.05f)] private float hopWindup = .16f;
        internal float HopWindup => hopWindup;
        private NetworkList<SkeletonPartSnapshot> snapshots;
        private bool snapshotsChanged;
        private readonly HashSet<ulong> appliedSnapshotIds = new();
        private readonly SkeletonAssemblyState state = new SkeletonAssemblyState();
        private readonly Dictionary<ulong, SkeletonBody> bodies = new Dictionary<ulong, SkeletonBody>();
        private readonly Dictionary<ulong, SkeletonPartView> views = new Dictionary<ulong, SkeletonPartView>();
        private readonly Dictionary<ulong, double> hops = new Dictionary<ulong, double>();
        private float nextSnapshot;
        // A level may own recovery for skulls in its authored hazards.
        public Func<SkeletonPartView, bool> RecoverLostSkull { get; set; }

        public bool BeginSkullReturn(SkeletonPartView skull, Vector3 destination)
        {
            if (!Authority || !skull || Part(skull.Id) != skull || skull.Slot != SkeletonSlot.Skull ||
                skull.Location != PartLocation.World || skull.Returning || !float.IsFinite(destination.sqrMagnitude)) return false;
            skull.SetReturning(true, (destination - skull.transform.position).normalized);
            Publish();
            return true;
        }

        public void EndSkullReturn(SkeletonPartView skull, Vector3? landing, Collider[] transientOverlaps = null)
        {
            if (!Authority || !skull || Part(skull.Id) != skull || !skull.Returning) return;
            if (landing.HasValue && skull.Location == PartLocation.World) skull.LandFromReturn(landing.Value, transientOverlaps);
            skull.SetReturning(false, Vector3.zero);
            Publish();
        }
        internal bool IsGroundLayer(int layer) => (groundMask.value & (1 << layer)) != 0;
        public bool Authority => !Online || (IsSpawned && IsServer);
        public bool Online => Unity.Netcode.NetworkManager.Singleton && Unity.Netcode.NetworkManager.Singleton.IsListening;
        public SkeletonAssemblyState State => state;
        public string LastRejection { get; private set; }
        public IEnumerable<SkeletonPartView> Parts => views.Values;
        public IEnumerable<SkeletonBody> Bodies => bodies.Values;
        public SkeletonControlRouter Controls { get; private set; }
        private void Awake() { snapshots = new NetworkList<SkeletonPartSnapshot>(); Controls = GetComponent<SkeletonControlRouter>(); }
        public override void OnNetworkSpawn()
        {
            if (IsServer) snapshots.Clear();
            snapshots.OnListChanged += Changed;
            if (IsServer) NetworkManager.OnClientDisconnectCallback += Disconnected;
            Discover(); if (Authority) Publish(); else ApplySnapshots();
        }
        private void Start() { if (!Unity.Netcode.NetworkManager.Singleton) Discover(); }
        private void Discover()
        {
            foreach (var body in FindObjectsByType<SkeletonBody>(FindObjectsSortMode.None)) Register(body);
        }
        public override void OnNetworkDespawn()
        {
            snapshots.OnListChanged -= Changed;
            if (NetworkManager) NetworkManager.OnClientDisconnectCallback -= Disconnected;
            snapshotsChanged = false;
            appliedCheckpointRevision.Clear();
            foreach (var view in views.Values) if (view) { view.Restore(); Destroy(view.gameObject); }
            foreach (var body in bodies.Values) if (body) body.Unbind();
            views.Clear(); bodies.Clear(); state.Clear(); hops.Clear(); revives.Clear();
        }
        public SkeletonBody Body(ulong id) => bodies.TryGetValue(id, out var body) ? body : null;
        public SkeletonPartView Part(ulong id) => views.TryGetValue(id, out var view) ? view : null;
        public void Register(SkeletonBody body)
        {
            if (!body || (Online && (!IsSpawned || !body.IsSpawned))) return;
            ulong id = body.BodyId;
            if (bodies.TryGetValue(id, out var existing))
            {
                if (existing == body || Online) return;
                while (bodies.ContainsKey(++id)) { }
                body.AssignOfflineId(id);
            }
            bodies.Add(id, body); body.Bind(this);
            for (int slot = 0; slot < 3; slot++)
            {
                ulong partId = id * 3 + (ulong)slot;
                views.Add(partId, body.CreatePart(partId, (SkeletonSlot)slot));
            }
            if (Authority)
            {
                state.RegisterBody(id);
                for (int slot = 0; slot < 3; slot++) state.RegisterPart(id * 3 + (ulong)slot, id, (SkeletonSlot)slot);
                Publish();
            }
            else ApplySnapshots();
        }
        private void Changed(NetworkListEvent<SkeletonPartSnapshot> change)
        {
            if (!Authority) snapshotsChanged = true;
        }
        private void LateUpdate()
        {
            if (!snapshotsChanged) return;
            snapshotsChanged = false;
            ApplySnapshots();
        }
        private void ApplySnapshots()
        {
            if (Authority) return;
            appliedSnapshotIds.Clear();
            for (int i = 0; i < snapshots.Count; i++)
            {
                var snapshot = snapshots[i];
                // A join can replay an Add already present in the initial list. The server updates the first slot.
                if (appliedSnapshotIds.Add(snapshot.Id)) ApplyRemoteSnapshot(snapshot);
            }
            foreach (var body in bodies.Values) if (body) body.ApplyAssembly();
        }
        private void ApplyRemoteSnapshot(SkeletonPartSnapshot snapshot, bool checkpoint = false)
        {
            if (!views.TryGetValue(snapshot.Id, out var view) || snapshot.Revision < view.Revision) return;
            var body = snapshot.Slot == SkeletonSlot.Skull ? Body(snapshot.OriginalBody) : null;
            if (body)
            {
                body.Health = snapshot.Health;
                if (snapshot.DeathStage == 1) body.CaptureDeathAsh(snapshot.DeathVelocity);
                if (snapshot.DeathStage == 0)
                {
                    if (checkpoint) body.RestoreCheckpointPose(snapshot.RevivePosition, snapshot.ReviveRotation);
                    else if (body.AshDead) body.FinishRevive(snapshot.RevivePosition, snapshot.ReviveRotation);
                }
            }
            view.Apply(snapshot, false);
            view.SetRevivePreview(snapshot.ReviveStart, snapshot.RevivePosition, snapshot.ReviveRotation);
            if (body && snapshot.DeathStage != 0) body.ApplyDeath();
        }
        private void Publish(bool replicate = true, Dictionary<ulong, SkeletonPartSnapshot> checkpointFrame = null)
        {
            foreach (var p in state.Parts)
            {
                if (!views.TryGetValue(p.Id, out var view)) continue;
                var value = new SkeletonPartSnapshot { Id = p.Id, OriginalBody = p.OriginalBody, Slot = p.Slot,
                    Target = p.Target, Location = p.Location, Revision = p.Revision,
                    Position = view.transform.position, Rotation = view.transform.rotation,
                    Returning = view.Returning, ReturnDirection = view.ReturnDirection,
                    PullDirection = view.PullDirection, PullPhase = view.PullPhase };
                view.Apply(value, true);
                value.Position = view.transform.position; value.Rotation = view.transform.rotation;
                view.WriteArticulation(ref value);
                if (p.Slot == SkeletonSlot.Skull && Body(p.OriginalBody) is SkeletonBody owner && owner)
                {
                    value.Health = owner.Health;
                    value.RevivePosition = owner.LastRevivePosition;
                    value.ReviveRotation = owner.LastReviveRotation;
                    if (owner.AshDead)
                    {
                        value.DeathStage = view.DeathLanded ? (byte)2 : (byte)1;
                        value.DeathVelocity = owner.DeathVelocity;
                        if (p.Location == PartLocation.Carried && revives.TryGetValue(p.Target, out var revive) && revive.Skull == p.Id)
                        {
                            value.ReviveStart = revive.Start;
                            value.RevivePosition = revive.Position;
                            value.ReviveRotation = revive.Rotation;
                        }
                    }
                    view.SetRevivePreview(value.ReviveStart, value.RevivePosition, value.ReviveRotation);
                }
                if (replicate && Online && IsSpawned)
                {
                    checkpointFrame?.Add(p.Id, value);
                    int index = 0;
                    while (index < snapshots.Count && snapshots[index].Id != p.Id) index++;
                    if (index == snapshots.Count) snapshots.Add(value);
                    else if (!snapshots[index].Equals(value)) snapshots[index] = value;
                }
            }
            foreach (var body in bodies.Values) if (body) body.ApplyAssembly();
        }
        private void FixedUpdate()
        {
            if (!Authority) return;
            TickRevives();
            foreach (var view in views.Values)
            {
                if (!view) continue;
                bool free = view.Location == PartLocation.World && !view.Returning &&
                    !(view.Slot == SkeletonSlot.Skull && RecoverLostSkull?.Invoke(view) == true);
                if (view.Slot == SkeletonSlot.Skull) TickSkullPull(view, free);
                if (!free) continue;
                view.CheckSafeGround(groundMask);
                if (view.transform.position.y < lostBelow) view.ReturnFromSky(returnHeight, groundMask);
            }
            if (Time.unscaledTime < nextSnapshot) return;
            nextSnapshot = Time.unscaledTime + snapshotInterval; Publish();
        }
        public SkeletonPartView Installed(ulong body, SkeletonSlot slot)
        {
            foreach (var view in views.Values)
                if (view && view.Location == PartLocation.Installed && view.Target == body && view.Slot == slot) return view;
            return null;
        }
        public SkeletonPartView Carried(ulong body)
        {
            foreach (var view in views.Values)
                if (view && view.Location == PartLocation.Carried && view.Target == body) return view;
            return null;
        }
        private bool Near(Vector3 a, Vector3 b) => (a - b).sqrMagnitude <= interactionDistance * interactionDistance;
        private bool Authorized(SkeletonBody actor, ulong sender) => actor && (!Online || actor.OwnerClientId == sender);
        public void Request(ulong actor, ulong part, uint revision, ulong target, byte operation)
        {
            var stamp = Controls ? Controls.Stamp(actor) : default;
            if (Authority) Execute(actor, part, revision, target, operation, Online ? NetworkManager.LocalClientId : 0, stamp);
            else RequestRpc(actor, part, revision, target, operation, stamp);
        }
        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void RequestRpc(ulong actor, ulong part, uint revision, ulong target, byte operation, SkeletonRouteStamp stamp, RpcParams rpc = default)
            => Execute(actor, part, revision, target, operation, rpc.Receive.SenderClientId, stamp);
        private void Execute(ulong actorId, ulong partId, uint revision, ulong targetId, byte operation, ulong sender, SkeletonRouteStamp stamp)
        {
            var actor = Body(actorId); var view = Part(partId); var part = state.Get(partId);
            LastRejection = null;
            if (!Authorized(actor, sender) || !view || part == null || part.Revision != revision)
            { LastRejection = "sender, part or revision"; return; }
            if (Controls && Controls.isActiveAndEnabled && operation <= 2 && (!Controls.CanAct(actor) || !Controls.Stamp(actorId).Equals(stamp)))
            { LastRejection = "control route changed or inactive"; return; }
            if (operation == 4)
            {
                if (SkeletonAssemblyState.CanReleaseOwnSkull(part, actorId))
                    Detach(part.Target, SkeletonSlot.Skull);
                else LastRejection = "only your installed skull can detach";
                return;
            }
            bool accepted = false;
            if (operation == 0)
            {
                if (!actor.CanInteract) LastRejection = "actor cannot interact";
                else if (view.DeathFlightPending || view.Returning) LastRejection = "skull still in flight";
                else if (!actor.HandsFree) LastRejection = "hands occupied";
                else if (!Near(actor.InteractionPosition, view.transform.position)) LastRejection = "pickup distance " + Vector3.Distance(actor.InteractionPosition, view.transform.position);
                else if (!ClearLine(actor.InteractionPosition, view.transform.position, actor, view)) LastRejection = "pickup line of sight";
                else { accepted = state.Take(partId, revision, actorId); if (!accepted) LastRejection = "pickup state"; }
            }
            else if (operation == 1)
            {
                accepted = state.Drop(partId, revision, actorId);
                if (accepted) revives.Remove(actorId);
            }
            else if (operation == 2 || operation == 3)
            {
                var target = Body(targetId);
                bool self = operation == 3;
                if ((self && actor.AshDead) || (!self && !actor.CanInteract)) return;
                Vector3 origin = self ? view.transform.position : actor.InteractionPosition;
                if (!target) LastRejection = "missing target";
                else if (!Near(origin, target.Socket(view.Slot).position)) LastRejection = "distance " + Vector3.Distance(origin, target.Socket(view.Slot).position);
                else if (!view.CompatibleWith(target)) LastRejection = "incompatible rig";
                else if (!target.CanInstall(view.Slot)) LastRejection = "blocked target/socket: " + target.InstallBlockReason;
                else if (!ClearLine(origin, target.Socket(view.Slot).position, actor, view, target)) LastRejection = "line of sight";
                else { accepted = state.Install(partId, revision, actorId, targetId, self); if (!accepted) LastRejection = "assembly state"; }
            }
            if (accepted) Publish();
        }
        public void ReleaseOwnSkull(ulong actor)
        {
            var skull = Part(actor * 3);
            if (skull) Request(actor, skull.Id, skull.Revision, 0, 4);
        }
        private bool ClearLine(Vector3 from, Vector3 to, SkeletonBody actor, SkeletonPartView part, SkeletonBody target = null)
        {
            var delta = to - from;
            foreach (var hit in Physics.RaycastAll(from, delta.normalized, delta.magnitude, groundMask, QueryTriggerInteraction.Ignore))
            {
                var body = hit.collider.GetComponentInParent<SkeletonBody>();
                if (body == actor || (target && body == target) || hit.collider.GetComponentInParent<SkeletonPartView>() == part) continue;
                return false;
            }
            return true;
        }
        /// <summary>Trusted server entry for confirmed lethal events.</summary>
        public bool TryKill(ulong bodyId, Vector3 velocity, bool boostSkullFlight = false)
        {
            if (!Authority || !float.IsFinite(velocity.sqrMagnitude)) return false;
            var body = Body(bodyId);
            var part = state.Get(bodyId * 3);
            var skull = Part(bodyId * 3);
            if (!body || body.AshDead || !skull || part == null ||
                part.Location != PartLocation.Installed || part.Target != bodyId) return false;
            if (!state.Detach(part.Id, part.Revision)) return false;
            body.DropOrdinaryItem();
            body.CaptureDeathAsh(boostSkullFlight ? Vector3.zero : velocity);
            var carried = state.Carried(bodyId);
            if (carried != null) state.Drop(carried.Id, carried.Revision, bodyId);
            body.Health = 0f;
            revives.Remove(bodyId);
            body.ApplyDeath();
            skull.PrepareDeathFlight(velocity, boostSkullFlight);
            Publish();
            body.ReportDamageTaken();
            return true;
        }

        internal void DropHeldItems(ulong bodyId)
        {
            var body = Body(bodyId);
            if (!Authority || !body || body.AshDead) return;
            body.DropOrdinaryItem();
            var carried = state.Carried(bodyId);
            if (carried != null && state.Drop(carried.Id, carried.Revision, bodyId)) Publish();
        }

        public bool TryDamage(ulong bodyId, float amount)
        {
            var body = Body(bodyId);
            if (!Authority || !body || body.AshDead || !float.IsFinite(amount) || amount <= 0f) return false;
            revives.Remove(bodyId);
            if (amount >= body.Health) return body.TryDie();
            body.Health -= amount;
            Publish();
            body.ReportDamageTaken();
            return true;
        }

        public bool CanDisassemble(ulong bodyId)
        {
            var body = Body(bodyId);
            if (!Authority || !body || body.AshDead) return false;
            for (int i = 0; i < 3; i++) if (state.Installed(bodyId, (SkeletonSlot)i) != null) return true;
            return false;
        }
        public bool Disassemble(ulong bodyId)
        {
            if (!CanDisassemble(bodyId)) return false;
            var body = Body(bodyId); body.DropOrdinaryItem();
            var carried = state.Carried(bodyId);
            if (carried != null) state.Drop(carried.Id, carried.Revision, bodyId);
            bool changed = false;
            for (int i = 0; i < 3; i++)
            {
                var p = state.Installed(bodyId, (SkeletonSlot)i);
                if (p != null) changed |= state.Detach(p.Id, p.Revision);
            }
            if (changed) Publish(); return changed;
        }
        public bool Detach(ulong bodyId, SkeletonSlot slot)
        {
            if (!Authority || !SkeletonAssemblyState.ValidSlot(slot)) return false;
            var part = state.Installed(bodyId, slot); if (part == null) return false;
            var body = Body(bodyId); if (!body || body.AshDead) return false;
            body.DropForRemoval(slot);
            var carried = state.Carried(bodyId);
            if (carried != null && (slot == SkeletonSlot.Skull || slot == body.CarrySlot)) state.Drop(carried.Id, carried.Revision, bodyId);
            bool result = state.Detach(part.Id, part.Revision); Publish(); return result;
        }
        public void Hop(ulong actor, Vector3 direction)
        {
            if (Authority) HopServer(actor, direction, Online ? NetworkManager.LocalClientId : 0);
            else HopRpc(actor, direction);
        }
        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void HopRpc(ulong actor, Vector3 direction, RpcParams rpc = default) => HopServer(actor, direction, rpc.Receive.SenderClientId);
        private void HopServer(ulong actor, Vector3 direction, ulong sender)
        {
            if (!CanDriveSkull(actor, sender) || !float.IsFinite(direction.sqrMagnitude)) return;
            var skull = Part(actor * 3);
            if (!skull || skull.Returning || skull.DeathFlightPending || skull.Location != PartLocation.World || !skull.Grounded(groundMask)) return;
            double now = Online ? NetworkManager.ServerTime.Time : Time.timeAsDouble;
            if (hops.TryGetValue(actor, out var ready) && now < ready) return;
            hops[actor] = now + hopInterval;
            skull.QueueThreadHop(PlanarPull(direction), Time.time + hopWindup);
            Publish();
        }

        private bool CanDriveSkull(ulong actor, ulong sender)
        {
            var body = Body(actor);
            return Authorized(body, sender) && !DarkFantasy.EventFocus.PlayerActionLocks.Blocks(body);
        }

        public void PullSkull(ulong actor, Vector3 direction)
        {
            if (Authority) PullServer(actor, direction, Online ? NetworkManager.LocalClientId : 0);
            else PullRpc(actor, direction);
        }

        [Rpc(SendTo.Server, RequireOwnership = false, Delivery = RpcDelivery.Unreliable)]
        private void PullRpc(ulong actor, Vector3 direction, RpcParams rpc = default) => PullServer(actor, direction, rpc.Receive.SenderClientId);

        private void PullServer(ulong actor, Vector3 direction, ulong sender)
        {
            if (!CanDriveSkull(actor, sender) || !float.IsFinite(direction.sqrMagnitude)) return;
            var skull = Part(actor * 3);
            if (skull && skull.Location == PartLocation.World && !skull.Returning)
                skull.SetPullInput(PlanarPull(direction), Time.time + .25f);
        }

        public static Vector3 PlanarPull(Vector3 direction) =>
            Vector3.ClampMagnitude(Vector3.ProjectOnPlane(direction, Vector3.up), 1f);

        private void TickSkullPull(SkeletonPartView skull, bool free)
        {
            var body = Body(skull.OriginalBodyId);
            if (!free || skull.DeathFlightPending || !body || DarkFantasy.EventFocus.PlayerActionLocks.Blocks(body))
            {
                skull.ClearSkullPull();
                return;
            }
            bool grounded = (skull.HopPending || skull.HasPullInput) && skull.Grounded(groundMask);
            if (skull.HopPending)
            {
                if (!grounded) skull.ClearSkullPull();
                else if (Time.time >= skull.HopReadyAt)
                {
                    skull.PhysicsBody.linearVelocity = skull.PullDirection * hopSpeed + Vector3.up * hopUpSpeed;
                    skull.ReleaseThreadHop();
                    Publish();
                }
                return;
            }
            if (skull.ShowingRelease) return;
            if (grounded)
            {
                var velocity = skull.PhysicsBody.linearVelocity;
                var lateral = Vector3.MoveTowards(Vector3.ProjectOnPlane(velocity, Vector3.up), skull.PullInput * pullSpeed,
                    pullAcceleration * Time.fixedDeltaTime);
                skull.PhysicsBody.linearVelocity = lateral + Vector3.up * velocity.y;
                skull.SetPullPresentation(SkullPullPhase.Pull, skull.PullInput);
            }
            else skull.SetPullPresentation(SkullPullPhase.Idle, Vector3.zero);
        }

        private void Disconnected(ulong client)
        {
            foreach (var body in bodies.Values) if (body && body.OwnerClientId == client) state.DisconnectCarrier(body.BodyId);
            Publish();
        }
    }
}
