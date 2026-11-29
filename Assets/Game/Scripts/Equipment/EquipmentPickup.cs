using DarkFantasy.Interaction;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Equipment
{
    public sealed class EquipmentPickup : NetworkBehaviour
    {
        [SerializeField] private EquipmentDefinition item;
        [SerializeField, Min(.1f)] private float reach = 2.5f;
        private bool claimed;
        public override void OnNetworkSpawn()
        {
            claimed = false;
            InteractionVolume.Ensure(this, InteractionVolume.FindPhysical(this));
        }

        internal bool CanPreview(NetworkEquipment player)
            => isActiveAndEnabled && IsSpawned && !claimed && item && player && player.Ready
                && EquipmentInteraction.InReach(player.transform.position, transform.position, reach)
                && player.Catalog.Item(item.Id) == item && !player.Snapshot.Owns(item.Id);
        public bool Claim(NetworkEquipment player)
        {
            if (!IsServer || !IsSpawned || claimed || item == null || player == null || player.NetworkManager != NetworkManager ||
                !EquipmentInteraction.InReach(player.transform.position, transform.position, reach) ||
                player.Catalog.Item(item.Id) != item || player.Snapshot.Owns(item.Id)) return false;
            if (!player.ServerGrant(item.Id)) return false;
            claimed = true; NetworkObject.Despawn(); return true;
        }
    }
}
