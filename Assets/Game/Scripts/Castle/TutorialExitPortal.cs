using DarkFantasy.Net;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>Server-side: past the open gate, sends players to the hub's normal portal area.</summary>
    [RequireComponent(typeof(TutorialVolume))]
    public sealed class TutorialExitPortal : MonoBehaviour
    {
        [SerializeField] private Transform returnPoint;
        private TutorialVolume volume;
        private void Awake() => volume = GetComponent<TutorialVolume>();

        private void Update()
        {
            var manager = NetworkManager.Singleton;
            var controller = CastleTutorialController.Instance;
            if (manager == null || !manager.IsServer || controller == null || !controller.IsSpawned || !controller.GateOpen || returnPoint == null) return;
            var ids = manager.ConnectedClientsIds;
            for (int i = 0; i < ids.Count; i++)
            {
                if (!manager.ConnectedClients.TryGetValue(ids[i], out var client) || client.PlayerObject == null) continue;
                if (!volume.Contains(client.PlayerObject.transform.position)) continue;
                var player = client.PlayerObject.GetComponent<NetPlayer>();
                if (player != null && player.IsSpawned) player.Teleport(returnPoint.position, returnPoint.rotation);
            }
        }
    }
}
