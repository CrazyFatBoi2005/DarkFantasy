using DarkFantasy.Equipment;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// After the orb: look at the item bought there on its pedestal with the real inspection screen (R), and put it on with the real
    /// equipment panel (Tab). Completion needs both, read on the server: the owner reported opening the inspection of THIS
    /// player's display (validated by <see cref="CastleTutorialController"/>: first item bought, distance, once), and the
    /// confirmed equipment snapshot has the bought item in its slot. Opening the inspection screen is a local UI event, so
    /// that half is an owner report cross-checked with server-known purchase and position; the equip half is fully server state.
    /// </summary>
    public sealed class EquipObstacle : TutorialObstacle
    {
        public override ObstacleFlow Flow => ObstacleFlow.Side;

        public override ObstacleResult ServerTick(CastleTutorialController controller, ulong clientId, NetworkObject player, float dt)
        {
            ushort first = controller.ServerFirstItem(clientId);
            if (first == 0 || !controller.ServerHasInspected(clientId)) return ObstacleResult.None;
            var equipment = player.GetComponent<NetworkEquipment>();
            if (equipment == null || !equipment.Ready || equipment.Catalog == null) return ObstacleResult.None;
            var definition = equipment.Catalog.Item(first);
            if (definition == null || equipment.Snapshot.Get(definition.Slot) != first) return ObstacleResult.None;
            return ObstacleResult.Completed;
        }
    }
}
