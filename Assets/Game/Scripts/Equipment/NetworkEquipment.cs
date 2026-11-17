using DarkFantasy.Skeleton;
using System;
using DarkFantasy.Net;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.Equipment
{
    [DisallowMultipleComponent, RequireComponent(typeof(PlayerEquipment), typeof(PlayerCharacteristics))]
    public sealed class NetworkEquipment : NetworkBehaviour
    {
        [SerializeField] private EquipmentCatalog catalog;
        [Tooltip("Sustained owner request interval. A small burst permits class + equipment changes together.")]
        [SerializeField, Min(.02f)] private float requestInterval = .05f;
        private readonly NetworkVariable<EquipmentSnapshot> snapshot = new NetworkVariable<EquipmentSnapshot>(default,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private PlayerEquipment equipment;
        private EquipmentSessionStore store;
        private double lastMutation, nextCheck;
        private double mutationTokens = 8;
        private bool catalogAcknowledged;
        public EquipmentCatalog Catalog => catalog;
        public EquipmentSnapshot Snapshot => snapshot.Value;
        public bool HasClass => snapshot.Value.ClassId != 0 && Ready;
        public bool Ready { get; private set; }
        public string LastError { get; private set; }
        public event Action<int> PublicRoll;
        public event Action<DiceCheckResult> CheckCompleted;
        public bool CanChooseClass => IsSpawned && ClassChoiceAllowed();

        private void Awake()
        {
            equipment = GetComponent<PlayerEquipment>();
            // Gate local mutations before spawn as well; the server snapshot is the only source.
            equipment.BindNetwork();
        }
        public override void OnNetworkSpawn()
        {
            if (catalog == null || !catalog.EnsureReady()) { LastError = "Invalid equipment catalog."; return; }
            snapshot.OnValueChanged += Changed;
            if (IsServer)
            {
                store = EquipmentSessionStore.For(NetworkManager);
                if (!store.TryGet(OwnerClientId, out var restored))
                    restored = new EquipmentSnapshot { Version = EquipmentSnapshot.CurrentVersion, CatalogHash = catalog.Fingerprint };
                if (!restored.Validate(catalog)) { LastError = "Stored equipment catalog mismatch."; return; }
                restored.Version = EquipmentSnapshot.CurrentVersion;
                snapshot.Value = restored;
                catalogAcknowledged = OwnerClientId == NetworkManager.LocalClientId;
            }
            Apply(snapshot.Value);
            if (IsOwner && !IsServer) ConfirmCatalogRpc(catalog.Fingerprint);
        }
        public override void OnNetworkDespawn()
        {
            snapshot.OnValueChanged -= Changed;
            // Changes are saved as they are committed, before scene teardown or disconnect ordering.
            Ready = false; catalogAcknowledged = false;
        }
        private void Changed(EquipmentSnapshot old, EquipmentSnapshot value) => Apply(value);
        private void Apply(EquipmentSnapshot value)
        {
            Ready = equipment.ApplyConfirmed(value, catalog);
            LastError = Ready ? null : "Equipment data/catalog mismatch.";
        }
        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void ConfirmCatalogRpc(uint hash, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            catalogAcknowledged = catalog != null && catalog.EnsureReady() && catalog.Fingerprint == hash;
            if (!catalogAcknowledged) NetworkManager.DisconnectClient(OwnerClientId, "Equipment catalog differs from host.");
        }
        public bool RequestClass(ushort id)
        {
            if (!SkeletonControlRouter.ValidateRequest(this, SkeletonControlRouter.CurrentStamp(this)) || !IsSpawned || !IsOwner || !Ready) return false;
            if (IsServer) return ServerClass(OwnerClientId, id);
            ClassRpc(id, SkeletonControlRouter.CurrentStamp(this)); return true;
        }
        public bool RequestEquip(ushort id)
        {
            if (!SkeletonControlRouter.ValidateRequest(this, SkeletonControlRouter.CurrentStamp(this)) || !IsSpawned || !IsOwner || !Ready) return false;
            if (IsServer) return ServerEquip(OwnerClientId, id);
            EquipRpc(id, SkeletonControlRouter.CurrentStamp(this)); return true;
        }
        public bool RequestUnequip(EquipmentSlot slot)
        {
            if (!SkeletonControlRouter.ValidateRequest(this, SkeletonControlRouter.CurrentStamp(this)) || !IsSpawned || !IsOwner || !Ready || (int)slot >= EquipmentRules.SlotCount) return false;
            if (IsServer) return ServerUnequip(OwnerClientId, slot);
            UnequipRpc(slot, SkeletonControlRouter.CurrentStamp(this)); return true;
        }
        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void ClassRpc(ushort id, SkeletonRouteStamp stamp, RpcParams rpc = default) { if (SkeletonControlRouter.ValidateRequest(this, stamp) && AcceptMutation(rpc.Receive.SenderClientId) && !ServerClass(rpc.Receive.SenderClientId, id)) RejectRpc("The class is not available, or the exit has already started.", RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp)); }
        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void EquipRpc(ushort id, SkeletonRouteStamp stamp, RpcParams rpc = default) { if (SkeletonControlRouter.ValidateRequest(this, stamp) && AcceptMutation(rpc.Receive.SenderClientId) && !ServerEquip(rpc.Receive.SenderClientId, id)) RejectRpc("This item does not belong to the character or is not available.", RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp)); }
        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void UnequipRpc(EquipmentSlot slot, SkeletonRouteStamp stamp, RpcParams rpc = default) { if (SkeletonControlRouter.ValidateRequest(this, stamp) && AcceptMutation(rpc.Receive.SenderClientId)) ServerUnequip(rpc.Receive.SenderClientId, slot); }
        private bool AcceptMutation(ulong sender)
        {
            if (!Authorized(sender)) return false;
            double now = Time.unscaledTimeAsDouble;
            mutationTokens = Math.Min(8, mutationTokens + Math.Max(0, now - lastMutation) / Math.Max(.02, requestInterval));
            lastMutation = now;
            if (mutationTokens < 1) return false;
            mutationTokens -= 1; return true;
        }
        private bool Authorized(ulong sender) => IsSpawned && IsServer && Ready && catalogAcknowledged && sender == OwnerClientId;
        public bool ServerClass(ulong sender, ushort id)
        {
            if (!Authorized(sender) || !ClassChoiceAllowed() || catalog.Class(id) == null) return false;
            var value = snapshot.Value; if (value.ClassId == id) return true;
            value.ClassId = id; return Commit(value);
        }
        public bool ServerEquip(ulong sender, ushort id)
        {
            if (!Authorized(sender) || !snapshot.Value.Owns(id)) return false;
            var item = catalog.Item(id); if (item == null) return false;
            var value = snapshot.Value; if (value.Get(item.Slot) == id) return true;
            value.Set(item.Slot, id); return Commit(value);
        }
        public bool ServerUnequip(ulong sender, EquipmentSlot slot)
        {
            if (!Authorized(sender) || (int)slot >= EquipmentRules.SlotCount) return false;
            var value = snapshot.Value; if (value.Get(slot) == 0) return true;
            value.Set(slot, 0); return Commit(value);
        }
        public bool ServerGrant(ushort id)
        {
            if (!IsSpawned || !IsServer || !Ready || catalog.Item(id) == null) return false;
            var value = snapshot.Value; if (value.Owns(id)) return true;
            value.Owned |= 1UL << (id - 1); return Commit(value);
        }
        public bool ServerRestore(EquipmentSnapshot value)
        { return IsSpawned && IsServer && Ready && Commit(value); }
        private bool Commit(EquipmentSnapshot value)
        {
            if (!value.Validate(catalog)) return false;
            value.Version = EquipmentSnapshot.CurrentVersion;
            value.Revision = snapshot.Value.Revision + 1;
            snapshot.Value = value;
            store.Save(OwnerClientId, value);
            return true;
        }
        private bool ClassChoiceAllowed()
        {
            if (PortalSessionFlow.Instance != null && PortalSessionFlow.Instance.Departing) return false;
            string scene = SceneManager.GetActiveScene().name;
            return scene == PortalSessionFlow.HubScene || scene == "ItemMechanicsLab" || scene == "NetworkEquipmentLab";
        }
        public bool ServerCheck(Characteristic stat, CheckContext context, int difficulty, out DiceCheckResult result)
        {
            result = default;
            if (!IsServer || !IsSpawned || !Ready || !HasClass || (int)stat < 0 || (int)stat >= 6 ||
                (int)context < 0 || (int)context >= 5 || difficulty < 1 || difficulty > 100) return false;
            result = equipment.State.Check(stat, context, UnityEngine.Random.Range(1, 21), UnityEngine.Random.Range(1, 21), difficulty);
            PublicRollRpc(result.Natural);
            OwnerResultRpc(result.Natural, result.Modifier, result.Difficulty, RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));
            return true;
        }
        public bool RequestCheck(NetworkCheckTarget target)
        {
            if (!SkeletonControlRouter.ValidateRequest(this, SkeletonControlRouter.CurrentStamp(this)) || !IsSpawned || !IsOwner || !Ready || target == null || !target.IsSpawned) return false;
            CheckRpc(new NetworkObjectReference(target.NetworkObject), SkeletonControlRouter.CurrentStamp(this)); return true;
        }
        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void CheckRpc(NetworkObjectReference reference, SkeletonRouteStamp stamp, RpcParams rpc = default)
        {
            if (!SkeletonControlRouter.ValidateRequest(this, stamp) || !Authorized(rpc.Receive.SenderClientId) || Time.unscaledTimeAsDouble < nextCheck) return;
            nextCheck = Time.unscaledTimeAsDouble + .5;
            if (!reference.TryGet(out var obj, NetworkManager)) return;
            var target = obj.GetComponent<NetworkCheckTarget>();
            if (target != null) target.Resolve(this);
        }
        public bool RequestPickup(EquipmentPickup pickup)
        {
            if (!SkeletonControlRouter.ValidateRequest(this, SkeletonControlRouter.CurrentStamp(this)) || !IsSpawned || !IsOwner || !Ready || pickup == null || !pickup.IsSpawned) return false;
            PickupRpc(new NetworkObjectReference(pickup.NetworkObject), SkeletonControlRouter.CurrentStamp(this)); return true;
        }
        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void PickupRpc(NetworkObjectReference reference, SkeletonRouteStamp stamp, RpcParams rpc = default)
        {
            if (!SkeletonControlRouter.ValidateRequest(this, stamp) || !AcceptMutation(rpc.Receive.SenderClientId) || !reference.TryGet(out var obj, NetworkManager)) return;
            var pickup = obj.GetComponent<EquipmentPickup>(); if (pickup != null) pickup.Claim(this);
        }
        [Rpc(SendTo.SpecifiedInParams)] private void RejectRpc(string reason, RpcParams rpc) => LastError = reason;
        [Rpc(SendTo.Everyone)] private void PublicRollRpc(int natural) => PublicRoll?.Invoke(natural);
        [Rpc(SendTo.SpecifiedInParams)] private void OwnerResultRpc(int natural, int modifier, int difficulty, RpcParams rpc)
            => CheckCompleted?.Invoke(new DiceCheckResult(natural, modifier, difficulty));
    }
}
