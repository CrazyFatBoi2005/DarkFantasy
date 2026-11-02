using System;
using DarkFantasy.Items;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Teeth
{
    /// <summary>A world tooth uses the same E target as props, but installs instead of occupying a hand.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(HeldItem))]
    public sealed class ToothPickup : NetworkBehaviour
    {
        [SerializeField] string rewardId;
        string instanceId;
        public bool Consumed { get; private set; }
        // NetworkObjectId is recyclable; a reward token is not. Authored IDs can survive level saves.
        public string GrantId => !string.IsNullOrWhiteSpace(rewardId) ? rewardId
            : instanceId ?? (instanceId = Guid.NewGuid().ToString("N"));
        public override void OnNetworkSpawn()
        {
            Consumed = false;
            if (IsServer && string.IsNullOrWhiteSpace(rewardId)) instanceId = Guid.NewGuid().ToString("N");
        }
        public override void OnNetworkDespawn() { instanceId = null; }
        public bool CanCollect(ToothMouth mouth) => mouth != null && mouth.CanCollect(this);
        public bool Collect(ToothMouth mouth) => mouth != null && mouth.RequestPickup(this);
        internal void Consume()
        {
            if (Consumed || (IsSpawned && !IsServer)) return;
            Consumed = true;
            foreach (Collider shape in GetComponentsInChildren<Collider>()) shape.enabled = false;
            if (IsSpawned) NetworkObject.Despawn(true);
            else gameObject.SetActive(false);
        }
    }
}
