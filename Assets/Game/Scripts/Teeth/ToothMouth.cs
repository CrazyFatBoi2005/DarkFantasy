using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Teeth
{
    [Serializable]
    public sealed class ToothMouthSnapshot
    {
        public string[] occupiedSlots = Array.Empty<string>();
        public string[] acceptedGrants = Array.Empty<string>();
    }

    /// <summary>One shared tooth visual in stable slots. Only the server chooses occupied slots.</summary>
    [DisallowMultipleComponent]
    public sealed class ToothMouth : NetworkBehaviour
    {
        [SerializeField] GameObject installedToothPrefab;
        [SerializeField] ToothSocket[] slots = Array.Empty<ToothSocket>();
        [SerializeField, Min(.1f)] float pickupDistance = 3f;
        [Tooltip("Fraction of normalized tooth height embedded in the gum; roots stay inside the mouth.")]
        [SerializeField, Range(0f, .8f)] float rootInsertion = .4f;
        readonly NetworkVariable<ulong> occupied = new NetworkVariable<ulong>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        ToothSlotState state;
        GameObject[] visuals;
        public int Capacity => slots?.Length ?? 0;
        public ulong OccupiedMask => IsSpawned ? occupied.Value : State?.Mask ?? 0;
        public int ToothCount
        {
            get { ulong mask = OccupiedMask; int n = 0; while (mask != 0) { mask &= mask - 1; n++; } return n; }
        }
        public bool HasFreeSlot => Capacity > 0 && ToothCount < Capacity;
        ToothSlotState State
        {
            get { if (state == null && Capacity > 0 && Capacity <= 64) state = new ToothSlotState(Capacity); return state; }
        }
        public void Configure(GameObject toothPrefab, ToothSocket[] authoredSlots)
        {
            if (IsSpawned) throw new InvalidOperationException("Configure teeth before network spawn.");
            if (authoredSlots == null || authoredSlots.Length == 0 || authoredSlots.Length > 64
                || authoredSlots.Any(s => s == null) || authoredSlots.Select(s => s.name).Distinct().Count() != authoredSlots.Length)
                throw new ArgumentException("Tooth slots need 1..64 unique stable names.");
            ClearVisuals(); installedToothPrefab = toothPrefab; slots = authoredSlots; state = new ToothSlotState(slots.Length);
        }
        void Awake() { ValidateLayout(); }
        void ValidateLayout()
        {
            if (Capacity == 0) return;
            if (Capacity > 64 || slots.Any(s => s == null) || slots.Select(s => s.name).Distinct().Count() != Capacity)
                throw new InvalidOperationException("Invalid tooth socket layout.");
        }
        public override void OnNetworkSpawn()
        {
            ValidateLayout();
            if (IsServer && State != null) occupied.Value = State.Mask;
            occupied.OnValueChanged += Changed;
            RefreshVisuals();
        }
        public override void OnNetworkDespawn() { occupied.OnValueChanged -= Changed; }
        void OnEnable() { RefreshVisuals(); }
        public override void OnDestroy() { ClearVisuals(); base.OnDestroy(); }
        void Changed(ulong before, ulong after) { RefreshVisuals(); }

        public bool CanCollect(ToothPickup pickup)
        {
            bool connected = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
            return pickup != null && !pickup.Consumed && HasFreeSlot
                && (!connected || (IsSpawned && IsOwner && pickup.IsSpawned));
        }
        public bool RequestPickup(ToothPickup pickup)
        {
            if (!CanCollect(pickup)) return false;
            if (!IsSpawned) return AcceptPickup(pickup);
            if (IsServer) return AcceptPickup(pickup);
            RequestPickupRpc(new NetworkObjectReference(pickup.NetworkObject));
            return true; // request only; the server publishes the actual accepted occupancy.
        }
        [Rpc(SendTo.Server)]
        void RequestPickupRpc(NetworkObjectReference reference, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId || !reference.TryGet(out NetworkObject obj)) return;
            AcceptPickup(obj.GetComponent<ToothPickup>());
        }
        bool AcceptPickup(ToothPickup pickup)
        {
            if (IsSpawned && !IsServer) return false;
            if (pickup == null || pickup.Consumed || !pickup.isActiveAndEnabled || !HasFreeSlot
                || pickup.GetComponent<DarkFantasy.Items.HeldItem>().IsHeld) return false;
            if (IsSpawned && !pickup.IsSpawned) return false;
            var ragdoll = GetComponent<DarkFantasy.Locomotion.PlayerRagdoll>();
            if (ragdoll != null && ragdoll.Dead) return false;
            Vector3 origin = slots[0].transform.parent != null ? slots[0].transform.parent.position : transform.position;
            Vector3 target = pickup.transform.position;
            Vector3 delta = target - origin;
            if (!float.IsFinite(delta.sqrMagnitude) || delta.sqrMagnitude > pickupDistance * pickupDistance) return false;
            foreach (var hit in Physics.RaycastAll(origin, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.collider.transform.IsChildOf(pickup.transform)) continue;
                return false;
            }
            if (!TryGrant(pickup.GrantId, out _)) return false;
            pickup.Consume(); return true;
        }
        /// <summary>Authority-only reward API. False preserves the reward when full or duplicated.</summary>
        public bool TryGrant(string grantId, out string slotId)
        {
            slotId = null;
            if ((IsSpawned && !IsServer) || State == null || !HasFreeSlot || installedToothPrefab == null) return false;
            if (!State.TryGrant(grantId, UnityEngine.Random.Range(0, State.FreeCount), out int index)) return false;
            slotId = slots[index].name;
            if (IsSpawned) occupied.Value = State.Mask;
            RefreshVisuals(); return true;
        }
        public ToothMouthSnapshot CaptureState()
        {
            if (IsSpawned && !IsServer) throw new InvalidOperationException("Only server captures authoritative reward history.");
            var ids = new List<string>();
            for (int i = 0; i < Capacity; i++) if ((OccupiedMask & (1UL << i)) != 0) ids.Add(slots[i].name);
            return new ToothMouthSnapshot { occupiedSlots = ids.ToArray(), acceptedGrants = State?.CaptureGrants() ?? Array.Empty<string>() };
        }
        public void RestoreState(ToothMouthSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (IsSpawned && !IsServer) throw new InvalidOperationException("Only server restores teeth.");
            ulong mask = 0;
            foreach (string id in snapshot.occupiedSlots ?? Array.Empty<string>())
            {
                int index = Array.FindIndex(slots, s => s != null && s.name == id);
                if (index < 0) throw new ArgumentException("Unknown tooth socket: " + id);
                mask |= 1UL << index;
            }
            State?.Restore(mask, snapshot.acceptedGrants);
            if (IsSpawned) occupied.Value = mask;
            RefreshVisuals();
        }
        void RefreshVisuals()
        {
            if (slots == null || installedToothPrefab == null) return;
            if (visuals == null || visuals.Length != Capacity) { ClearVisuals(); visuals = new GameObject[Capacity]; }
            ulong mask = OccupiedMask;
            for (int i = 0; i < Capacity; i++)
            {
                bool wanted = (mask & (1UL << i)) != 0 && slots[i] != null;
                if (wanted && visuals[i] == null)
                {
                    visuals[i] = Instantiate(installedToothPrefab, slots[i].transform, false);
                    visuals[i].name = "Installed tooth";
                    visuals[i].transform.localPosition = Vector3.down * rootInsertion;
                    visuals[i].transform.localRotation = Quaternion.identity;
                }
                else if (!wanted && visuals[i] != null) { DestroyObject(visuals[i]); visuals[i] = null; }
                if (wanted && visuals[i] != null)
                    visuals[i].transform.localPosition = Vector3.down * rootInsertion;
            }
        }
        void ClearVisuals()
        {
            if (visuals != null) foreach (GameObject visual in visuals) if (visual != null) DestroyObject(visual);
            visuals = null;
        }
        static void DestroyObject(GameObject obj)
        {
            if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
        }
    }
}
