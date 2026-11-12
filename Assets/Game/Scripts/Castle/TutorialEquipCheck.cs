using DarkFantasy.Equipment;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>Paid when a player stands in the volume with at least one item actually equipped.</summary>
    [RequireComponent(typeof(TutorialVolume))]
    public sealed class TutorialEquipCheck : TutorialStepTrigger
    {
        private TutorialVolume volume;
        private void Awake() { volume = GetComponent<TutorialVolume>(); step = TutorialStep.InspectEquip; }
        protected override bool Satisfied(ulong clientId, NetworkObject player)
        {
            if (!volume.Contains(player.transform.position)) return false;
            var equipment = player.GetComponent<NetworkEquipment>();
            if (equipment == null || !equipment.Ready) return false;
            var snapshot = equipment.Snapshot;
            for (int i = 0; i < EquipmentRules.SlotCount; i++) if (snapshot.Get((EquipmentSlot)i) != 0) return true;
            return false;
        }
    }
}
