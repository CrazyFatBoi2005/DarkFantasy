using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Multiplayer;

namespace DarkFantasy.Net
{
    /// <summary>
    /// Lets a session start the game's own NetworkManager. The stock handler swaps in its own
    /// lifecycle and warns whenever the game calls Shutdown itself, which the hub, the farm and every
    /// laboratory do. This one only hands the Relay allocation to UnityTransport and starts host or
    /// client; approval, entry-class payload and farm configuration stay exactly as the caller set them.
    /// </summary>
    sealed class GameSessionNetwork : INetworkHandler
    {
        NetworkManager started;

        public Task StartAsync(NetworkConfiguration configuration)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null)
                throw new SessionException("No NetworkManager in the scene.", SessionError.NetworkManagerNotInitialized, null);
            if (manager.IsListening)
                throw new SessionException("NetworkManager is already running.", SessionError.InvalidOperation, null);
            if (configuration.Type != NetworkType.Relay)
                throw new SessionException("Only Relay sessions are supported.", SessionError.InvalidNetworkConfig, null);

            var transport = manager.GetComponent<UnityTransport>();
            if (transport == null)
                throw new SessionException("NetworkManager has no UnityTransport.", SessionError.TransportComponentMissing, null);

            // The SDK passes the allocation for this peer in RelayServerData for both roles.
            transport.SetRelayServerData(configuration.RelayServerData);
            bool ok = configuration.Role == NetworkRole.Client ? manager.StartClient() : manager.StartHost();
            if (!ok)
                throw new SessionException("NetworkManager failed to start.", SessionError.NetworkManagerStartFailed, null);

            started = manager;
            return Task.CompletedTask;
        }

        public Task StopAsync()
        {
            // Only stop the manager this session started: after a disconnect the hub loads a fresh
            // Lobby scene with a new NetworkManager that may already be hosting the next room.
            var manager = started;
            started = null;
            if (manager != null && manager.IsListening && !manager.ShutdownInProgress) manager.Shutdown();
            return Task.CompletedTask;
        }
    }
}
