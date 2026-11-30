using System;
using DarkFantasy.Interaction;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Equipment
{
    public sealed class NetworkCheckTarget : NetworkBehaviour
    {
        [SerializeField] private Characteristic characteristic = Characteristic.Intelligence;
        [SerializeField] private CheckContext context = CheckContext.Reading;
        [SerializeField, Range(1, 100)] private int difficulty = 12;
        [SerializeField, Min(.1f)] private float reach = 2.5f;
        public event Action<NetworkEquipment, DiceCheckResult> Resolved;

        public override void OnNetworkSpawn() => InteractionVolume.Ensure(this, InteractionVolume.FindPhysical(this));

        internal bool CanPreview(NetworkEquipment player)
            => isActiveAndEnabled && IsSpawned && player && player.HasClass
                && EquipmentInteraction.InReach(player.transform.position, transform.position, reach);
        public bool Resolve(NetworkEquipment player)
        {
            if (!IsServer || !IsSpawned || player == null || player.NetworkManager != NetworkManager ||
                !EquipmentInteraction.InReach(player.transform.position, transform.position, reach)) return false;
            if (!player.ServerCheck(characteristic, context, difficulty, out var result)) return false;
            Resolved?.Invoke(player, result); return true;
        }
    }
    public static class EquipmentInteraction
    {
        public static bool InReach(Vector3 player, Vector3 target, float reach)
        {
            float distance = (player - target).sqrMagnitude;
            return !float.IsNaN(distance) && !float.IsInfinity(distance) && !float.IsNaN(reach) && !float.IsInfinity(reach)
                && reach > 0 && distance <= reach * reach;
        }
    }
}
