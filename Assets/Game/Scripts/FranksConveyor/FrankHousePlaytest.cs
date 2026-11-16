using DarkFantasy.Net;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(NetworkManager))]
    public sealed class FrankHousePlaytest : MonoBehaviour
    {
        private void Start()
        {
            var manager = GetComponent<NetworkManager>();
            manager.AddNetworkPrefab(manager.NetworkConfig.PlayerPrefab);
            if (!manager.StartHost())
            {
                Debug.LogError("Frank house preview could not start its local session.");
                return;
            }
            if (manager.LocalClient?.PlayerObject is { } player)
                player.GetComponent<NetPlayer>().Teleport(transform.position, transform.rotation);
        }
    }
}
