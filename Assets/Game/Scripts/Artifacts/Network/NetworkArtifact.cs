using DarkFantasy.Skeleton;
using System;
using System.Security.Cryptography;
using System.Text;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using DarkFantasy.Items;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy
{
    public struct ArtifactNetworkSnapshot : INetworkSerializable, IEquatable<ArtifactNetworkSnapshot>
    {
        public FixedString64Bytes DefinitionHash;
        public int PrimaryCharges, SelfCharges;
        public double PrimaryReadyAt, SelfReadyAt;
        public uint Revision;
        public bool Active;
        public byte Mode;
        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        { s.SerializeValue(ref DefinitionHash); s.SerializeValue(ref PrimaryCharges); s.SerializeValue(ref SelfCharges); s.SerializeValue(ref PrimaryReadyAt); s.SerializeValue(ref SelfReadyAt); s.SerializeValue(ref Revision); s.SerializeValue(ref Active); s.SerializeValue(ref Mode); }
        public bool Equals(ArtifactNetworkSnapshot x) => DefinitionHash.Equals(x.DefinitionHash) && PrimaryCharges == x.PrimaryCharges && SelfCharges == x.SelfCharges && PrimaryReadyAt == x.PrimaryReadyAt && SelfReadyAt == x.SelfReadyAt && Revision == x.Revision && Active == x.Active && Mode == x.Mode;
    }

    [DisallowMultipleComponent, RequireComponent(typeof(HeldItem), typeof(NetworkArtifactCarry))]
    public sealed class NetworkArtifact : NetworkBehaviour, IArtifactInputReceiver
    {
        [SerializeField] private ArtifactDefinition definition;
        [SerializeField, Min(.1f)] private float heartbeatTimeout = .75f;
        [SerializeField, Min(.01f)] private float heartbeatInterval = .1f;
        [SerializeField, Min(.1f)] private float maximumAimOriginOffset = 3f;
        private readonly NetworkVariable<ArtifactNetworkSnapshot> snapshot = new NetworkVariable<ArtifactNetworkSnapshot>();
        private ArtifactInstanceState state;
        private ArtifactNetworkSnapshot offlineSnapshot;
        private static ConditionalWeakTable<NetworkManager, ArtifactCooldownGroups> cooldownGroups = new ConditionalWeakTable<NetworkManager, ArtifactCooldownGroups>();
        private static ArtifactCooldownGroups offlineGroups = new ArtifactCooldownGroups();
        private ArtifactUseService service;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetGroups() { cooldownGroups = new ConditionalWeakTable<NetworkManager, ArtifactCooldownGroups>(); offlineGroups = new ArtifactCooldownGroups(); }
        private ArtifactActivation activation;
        private NetworkArtifactCarry carry;
        private Transform actor;
        private Ray aim;
        private SkeletonRouteStamp activeRouteStamp;
        private ArtifactUseMode mode;
        private ulong sequence, activeSender, activeCarrierRevision, activeSequence, observedActivation;
        private double lastHeartbeat, nextHeartbeat, nextBegin;
        private bool exhaustedHandled, localHeld, eventUse;
        private string status;
        private FixedString64Bytes catalogHash;
        private readonly Dictionary<ulong, ulong> requestHighwaters = new Dictionary<ulong, ulong>();
        public ArtifactDefinition Definition => definition;
        public ArtifactInstanceState State => state;
        private readonly NetworkVariable<double> previewSharedReadyAt=new NetworkVariable<double>(0);
        public bool PreviewReady(ArtifactUseMode mode,Transform user=null)
        {
            if(!Initialize()||!definition.ModeEnabled(mode))return false;
            if(!Online)return user?service.CanUse(state,mode,unchecked((ulong)user.GetEntityId().GetHashCode()),Now,out _):service.CanUse(state,mode,Now,out _);
            var value=snapshot.Value;
            bool self=definition.CooldownPool(mode)==1;
            double ready=self?value.SelfReadyAt:value.PrimaryReadyAt;
            int charges=definition.ChargePool(mode)==1?value.SelfCharges:value.PrimaryCharges;
            return !value.Active&&Now>=ready&&Now>=previewSharedReadyAt.Value&&(definition.ChargeSettings(definition.ChargePool(mode)).Unlimited||charges>=definition.Cost(mode));
        }
        public string Status
        {
            get
            {
                if (state == null) return status ?? string.Empty;
                string Resources(ArtifactUseMode use) => (definition.ChargeSettings(definition.ChargePool(use)).Unlimited ? "∞" : state.Charges(use).ToString()) + " / " + Math.Max(0, state.ReadyAt(use) - Now).ToString("0.0") + "s";
                return (status ?? "Ready") + " | Use " + Resources(ArtifactUseMode.Primary) + (definition.AllowSelfUse ? " | Self " + Resources(ArtifactUseMode.Self) : string.Empty);
            }
        }
        public ArtifactNetworkSnapshot Snapshot => Online ? snapshot.Value : offlineSnapshot;
        public event Action<ArtifactUseResult> UseConfirmed;
        public event Action<string> UseRejected;
        public event Action<ArtifactNetworkSnapshot> StateChanged;
        public void Configure(ArtifactDefinition value) { if (IsSpawned) throw new InvalidOperationException("Configure before spawn"); definition = value; state = null; }
        private bool Online => IsSpawned && NetworkManager != null && NetworkManager.IsListening;
        private double Now => Online ? NetworkManager.ServerTime.Time : Time.timeAsDouble;
        private void Awake() { carry = GetComponent<NetworkArtifactCarry>(); }
        private bool Initialize()
        {
            if (state != null) return true;
            if (!definition || !definition.Validate(out var error)) { status = "Invalid artifact definition"; return false; }
            service = new ArtifactUseService(Online ? cooldownGroups.GetValue(NetworkManager, manager => { var groups = new ArtifactCooldownGroups(); manager.OnServerStopped += _ => groups.Clear(); return groups; }) : offlineGroups);
            state = new ArtifactInstanceState(Online ? NetworkObjectId : unchecked((ulong)GetEntityId().GetHashCode()), definition);
            activation = new ArtifactActivation(service); catalogHash = InstanceFingerprint(); return true;
        }
        public override void OnNetworkSpawn()
        {
            carry = GetComponent<NetworkArtifactCarry>();
            ResetSessionState(); Initialize(); snapshot.OnValueChanged -= SnapshotChanged; snapshot.OnValueChanged += SnapshotChanged;
            if (IsServer) Publish(); else ApplySnapshot(snapshot.Value);
        }
        private void ResetSessionState()
        {
            activation?.Cancel(Now);
            state = null; activation = null; actor = null;
            sequence = activeSender = activeCarrierRevision = activeSequence = observedActivation = lastPresented = 0;
            lastHeartbeat = nextHeartbeat = nextBegin = 0;
            exhaustedHandled = localHeld = eventUse = false;
            requestHighwaters.Clear(); offlineSnapshot = default; status = null;
        }
        public override void OnNetworkDespawn() { snapshot.OnValueChanged -= SnapshotChanged; activation?.Cancel(Now); actor = null; localHeld = false; }
        private void OnDisable() { if (!Online || IsServer) activation?.Cancel(Now); localHeld = false; }
        public void BeginUse(ArtifactUseMode requestedMode, Ray requestedAim)
        {
            if (!Initialize() || Online && !snapshot.Value.DefinitionHash.Equals(catalogHash) || !ValidAim(requestedAim) || !Enum.IsDefined(typeof(ArtifactUseMode), requestedMode)) return;
            // LiveExecution reads the current context on each tick; rejected starts must not replace it.
            if (!Online && (activation.Active || state.busy)) return;
            localHeld = true;
            if (Online)
            {
                var holder = carry.Holder();
                if (!holder || !holder.IsOwner) return;
                BeginRpc(++sequence, catalogHash, (byte)requestedMode, carry.Snapshot.Revision, SkeletonControlRouter.CurrentStamp(holder), requestedAim.origin, requestedAim.direction);
            }
            else
            {
                var hands = GetComponentInParent<ItemHands>();
                if (!hands) { foreach (var candidate in FindObjectsByType<ItemHands>(FindObjectsSortMode.None)) if (candidate.Held == GetComponent<HeldItem>()) { hands = candidate; break; } }
                if (!hands) return;
                activeRouteStamp = SkeletonControlRouter.CurrentStamp(hands);
                actor = hands.transform; aim = hands.GetComponent<SkeletonBody>()?.Controls != null ? CanonicalAim(actor, requestedAim) : requestedAim; mode = requestedMode; lastHeartbeat = Now;
                StartActivation(unchecked((ulong)actor.GetEntityId().GetHashCode()), ++sequence);
            }
        }
        public void ContinueUse(Ray requestedAim)
        {
            if (!localHeld || !ValidAim(requestedAim)) return;
            if (!Online) { aim = actor && actor.GetComponent<SkeletonBody>()?.Controls != null ? CanonicalAim(actor, requestedAim) : requestedAim; lastHeartbeat = Now; return; }
            if (Now < nextHeartbeat) return;
            nextHeartbeat = Now + heartbeatInterval;
            ContinueRpc(sequence, requestedAim.origin, requestedAim.direction);
        }
        public void EndUse()
        {
            localHeld = false;
            if (Online) EndRpc(sequence); else activation?.Cancel(Now);
        }
        [Rpc(SendTo.Server, RequireOwnership = false)] private void BeginRpc(ulong requestSequence, FixedString64Bytes hash, byte requestedMode, ulong revision, SkeletonRouteStamp routeStamp, Vector3 origin, Vector3 direction, RpcParams rpc = default)
        {
            if (!Initialize() || !hash.Equals(catalogHash) || Now < nextBegin || !carry.ValidateHolder(rpc.Receive.SenderClientId, revision)) return;
            if (requestSequence == 0 || requestHighwaters.TryGetValue(rpc.Receive.SenderClientId, out var previousSequence) && requestSequence <= previousSequence) return;
            requestHighwaters[rpc.Receive.SenderClientId] = requestSequence;
            nextBegin = Now + .025;
            var holder = carry.Holder(); var proposedAim = new Ray(origin, direction);
            if (!holder || !SkeletonControlRouter.ValidateRequest(holder, routeStamp) || requestedMode > (byte)ArtifactUseMode.Self || !ValidateAimFor(holder.transform, proposedAim)) return;
            if (activation.Active || state.busy) return;
            activeRouteStamp = routeStamp;
            actor = holder.transform; activeSender = rpc.Receive.SenderClientId; activeCarrierRevision = revision;
            aim = CanonicalAim(holder.transform, proposedAim); mode = (ArtifactUseMode)requestedMode; lastHeartbeat = Now; activeSequence = requestSequence; eventUse = false;
            StartActivation(holder.NetworkObjectId, requestSequence);
        }
        private void StartActivation(ulong actorId, ulong requestSequence)
        {
            if (definition.Resolve(mode).Activation == ArtifactActivationKind.Event) { Reject("Requires server event"); return; }
            var execution = new LiveExecution(this);
            if (!execution.Validate(out var rejection)) { Reject(rejection); return; }
            if (!activation.Begin(state, new ArtifactUseRequest(actorId, requestSequence, mode), Now, execution)) { Reject("Artifact is unavailable or request is stale"); return; }
            activation.Update(Now, true, true);
            ObserveResult(); Publish(); HandleExhausted();
        }
        [Rpc(SendTo.Server, RequireOwnership = false)] private void ContinueRpc(ulong requestSequence, Vector3 origin, Vector3 direction, RpcParams rpc = default)
        {
            if (activation == null || !activation.Active || requestSequence != activeSequence) return;
            if (!actor || !SkeletonControlRouter.ValidateRequest(actor, activeRouteStamp) || rpc.Receive.SenderClientId != activeSender || !carry.ValidateHolder(activeSender, activeCarrierRevision) || !ValidateAimFor(actor, new Ray(origin, direction))) return;
            aim = CanonicalAim(actor, new Ray(origin, direction)); lastHeartbeat = Now;
        }
        [Rpc(SendTo.Server, RequireOwnership = false)] private void EndRpc(ulong requestSequence, RpcParams rpc = default)
        { if (rpc.Receive.SenderClientId == activeSender && requestSequence == activeSequence) { activation?.Cancel(Now); Publish(); } }
        public bool ServerEventUse(ArtifactUseMode requestedMode, Transform source, Ray eventAim, ulong eventSequence)
        {
            if (Online && !IsServer || !Initialize() || activation.Active || state.busy || !Enum.IsDefined(typeof(ArtifactUseMode), requestedMode) || !source || !ValidAim(eventAim) || definition.Resolve(requestedMode).Activation != ArtifactActivationKind.Event) return false;
            actor = source; aim = eventAim; mode = requestedMode; eventUse = true;
            var result = service.TryUse(state, new ArtifactUseRequest(unchecked((ulong)source.GetEntityId().GetHashCode()), eventSequence, mode), Now, new LiveExecution(this));
            Notify(result); Publish(); eventUse = false; return result.Committed;
        }
        public int ServerRecharge(ArtifactUseMode requestedMode, int amount)
        { if (Online && !IsServer || !Initialize()) return 0; int value = service.Recharge(state, requestedMode, amount); Publish(); return value; }
        private void Update()
        {
            if (!Initialize() || Online && !IsServer) return;
            service.UpdateRecharge(state, Now);
            bool permitted = actor && (!Online || carry.ValidateHolder(activeSender, activeCarrierRevision));
            if (actor)
            {
                var hands = actor.GetComponent<ItemHands>();
                var player = actor.GetComponent<DarkFantasy.Net.NetPlayer>();
                permitted &= !player || !player.ArtifactActionsBlocked;
                permitted &= SkeletonControlRouter.ValidateRequest(actor, activeRouteStamp);
                permitted &= hands && hands.Held == GetComponent<HeldItem>() && !DarkFantasy.EventFocus.PlayerActionLocks.Blocks(hands);
            }
            activation.Update(Now, Now - lastHeartbeat <= heartbeatTimeout, permitted);
            ObserveResult(); Publish(); HandleExhausted();
        }
        private void ObserveResult()
        {
            var result = activation.LastResult;
            if (result.Committed && result.ActivationId != observedActivation) { observedActivation = result.ActivationId; Notify(result); }
            else if (!activation.Active && !result.Committed && !string.IsNullOrEmpty(result.Reason) && status != result.Reason) Reject(result.Reason);
        }
        private void Notify(ArtifactUseResult result)
        {
            if (Online && IsServer) ConfirmRpc(result.ActivationId, (byte)result.Status, new FixedString512Bytes((result.Reason ?? string.Empty).Length > 120 ? result.Reason.Substring(0,120) : result.Reason ?? string.Empty));
            else { status = result.Reason ?? "Applied"; UseConfirmed?.Invoke(result); }
        }
        private void Reject(string reason)
        {
            status = reason;
            if (Online && IsServer) RejectRpc(new FixedString512Bytes(reason.Length > 120 ? reason.Substring(0,120) : reason), RpcTarget.Single(activeSender, RpcTargetUse.Temp));
            else UseRejected?.Invoke(reason);
        }
        private ulong lastPresented;
        [Rpc(SendTo.ClientsAndHost)] private void ConfirmRpc(ulong id, byte result, FixedString512Bytes reason)
        { if (id <= lastPresented) return; lastPresented = id; status = reason.Length == 0 ? "Applied" : reason.ToString(); UseConfirmed?.Invoke(new ArtifactUseResult((ArtifactUseStatus)result, id, reason.ToString())); }
        [Rpc(SendTo.SpecifiedInParams)] private void RejectRpc(FixedString512Bytes reason, RpcParams rpc = default) { status = reason.ToString(); UseRejected?.Invoke(status); }
        private void Publish()
        {
            if (state == null || Online && !IsServer) return;
            var value = new ArtifactNetworkSnapshot { DefinitionHash = catalogHash, PrimaryCharges = state.charges[0], SelfCharges = state.charges[1], PrimaryReadyAt = state.readyAt[0], SelfReadyAt = state.readyAt[1], Revision = state.Revision, Active = activation.Active, Mode = (byte)mode };
            if (Online) { var holder=carry?carry.Holder():null;previewSharedReadyAt.Value=holder?service.CooldownGroups.ReadyAt(holder.NetworkObjectId,definition.CooldownGroup):0;snapshot.Value = value; }
            else { offlineSnapshot = value; StateChanged?.Invoke(value); }
        }
        private void SnapshotChanged(ArtifactNetworkSnapshot oldValue, ArtifactNetworkSnapshot value) { ApplySnapshot(value); StateChanged?.Invoke(value); }
        private void ApplySnapshot(ArtifactNetworkSnapshot value)
        {
            if (!Initialize() || IsServer) return;
            if (!value.DefinitionHash.Equals(catalogHash)) { status = "Artifact catalog mismatch"; return; }
            state.charges[0] = value.PrimaryCharges; state.charges[1] = value.SelfCharges; state.readyAt[0] = value.PrimaryReadyAt; state.readyAt[1] = value.SelfReadyAt; state.Revision = value.Revision;
        }
        private void HandleExhausted()
        {
            if (!state.Exhausted || exhaustedHandled || definition.Exhaustion == ArtifactExhaustion.KeepEmpty) return;
            exhaustedHandled = true;
            if (Online) carry.ServerRelease();
            else { var hands = actor ? actor.GetComponent<ItemHands>() : null; if (hands && hands.Held == GetComponent<HeldItem>()) hands.DropForAssembly(); }
            if (definition.Exhaustion == ArtifactExhaustion.Replace && definition.Replacement)
            {
                if (Online)
                {
                    var prefab = definition.Replacement.GetComponent<NetworkObject>();
                    NetworkManager.SpawnManager.InstantiateAndSpawn(prefab, destroyWithScene: true, position: transform.position, rotation: transform.rotation);
                }
                else Instantiate(definition.Replacement, transform.position, transform.rotation);
            }
            if (Online) NetworkObject.Despawn(); else Destroy(gameObject);
        }
        private static string StableJson(UnityEngine.Object value) => System.Text.RegularExpressions.Regex.Replace(JsonUtility.ToJson(value), @"""instanceID"":-?\d+", @"""instanceID"":0");
        private FixedString64Bytes InstanceFingerprint()
        {
            var settings = GetComponent<ArtifactDeliverySettings>();
            string payload = Fingerprint(definition).ToString() + (settings ? settings.FingerprintPayload : string.Empty);
            using (var sha = SHA256.Create()) return new FixedString64Bytes(Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(payload))));
        }
        public static FixedString64Bytes Fingerprint(ArtifactDefinition value)
        {
            if (!value) return default;
            var content = new StringBuilder(StableJson(value));
            foreach (ArtifactUseMode use in new[] { ArtifactUseMode.Primary, ArtifactUseMode.Self })
                foreach (var effect in value.Effects(use)) if (effect) content.Append(effect.GetType().FullName).Append(effect.name).Append(StableJson(effect));
            using (var sha = SHA256.Create()) return new FixedString64Bytes(Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(content.ToString()))));
        }
        public static bool ValidAim(Ray ray) => NetworkArtifactCarry.Finite(ray.origin) && NetworkArtifactCarry.Finite(ray.direction) && ray.direction.sqrMagnitude > .5f && ray.direction.sqrMagnitude < 1.5f;
        private static Ray CanonicalAim(Transform source, Ray proposal)
        {
            var skeleton = source.GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            if (skeleton && skeleton.Controls)
            {
                var view = skeleton.ActionView;
                return new Ray(view.transform.position, skeleton.Controls.ReferenceRotation(skeleton) * Vector3.forward);
            }
            var skull = skeleton ? skeleton.Socket(DarkFantasy.Skeleton.SkeletonSlot.Skull) : null;
            Vector3 origin = skull ? skull.position : source.position + Vector3.up * 1.2f;
            return new Ray(origin, proposal.direction.normalized);
        }
        private bool ValidateAimFor(Transform source, Ray ray) => source && ValidAim(ray) && Vector3.Distance(source.position + Vector3.up * 1.2f, ray.origin) <= maximumAimOriginOffset;
        private sealed class LiveExecution : IArtifactExecution
        {
            private readonly NetworkArtifact owner;
            private IArtifactExecution execution;
            private readonly Ray lockedAim;
            public LiveExecution(NetworkArtifact owner) { this.owner = owner; lockedAim = owner.aim; }
            public bool Validate(out string reason)
            {
                if (!owner.actor) { reason = "Actor disappeared"; return false; }
                if (!owner.eventUse && !SkeletonControlRouter.ValidateRequest(owner.actor, owner.activeRouteStamp)) { reason = "Control route changed or inactive"; return false; }
                var player = owner.actor.GetComponent<DarkFantasy.Net.NetPlayer>();
                if (player && player.ArtifactActionsBlocked) { reason = "Actor actions blocked"; return false; }
                if (owner.Online && owner.definition.Exhaustion == ArtifactExhaustion.Replace)
                {
                    var replacement = owner.definition.Replacement;
                    if (!replacement || !replacement.GetComponent<NetworkObject>() || !owner.NetworkManager.NetworkConfig.Prefabs.Contains(replacement))
                    { reason = "Replacement prefab is not registered"; return false; }
                }
                if (owner.Online && !owner.eventUse && !owner.carry.ValidateHolder(owner.activeSender, owner.activeCarrierRevision)) { reason = "Holder changed"; return false; }
                if (execution == null || !owner.definition.LockTargetAtStart) execution = ArtifactExecutionBuilder.Build(owner.definition, owner.mode, owner.actor, owner.definition.LockTargetAtStart ? lockedAim : owner.aim, true, owner.GetComponent<ArtifactDeliverySettings>());
                return execution.Validate(out reason);
            }
            public void Commit(ulong activationId) => execution.Commit(activationId);
        }
    }
}
