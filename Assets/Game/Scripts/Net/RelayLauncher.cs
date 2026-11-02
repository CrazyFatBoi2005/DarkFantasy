using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
// Relay comes from com.unity.services.multiplayer, which bundles the whole Relay SDK under these
// namespaces. Do NOT also install com.unity.services.relay: both assemblies then declare the same
// fully-qualified types and every reference below turns into CS0433, which no alias can fix.
using Unity.Services.Relay.Models;
using UnityEngine;

namespace DarkFantasy.Net
{
    /// <summary>
    /// Relay path for the lobby. Ends in the same StartHost/StartClient as the direct-IP one, but
    /// the connection runs through a UGS allocation instead of an address, so nobody forwards a
    /// port. The host publishes a join code, the client types it in.
    /// </summary>
    public static class RelayLauncher
    {
        public const int DefaultMaxPlayers = 4;

        /// <summary>DTLS is the desktop default; WebGL would need "wss" instead.</summary>
        const string ConnectionType = "dtls";

        /// <summary>Code the host hands out. Empty on clients and before hosting.</summary>
        public static string JoinCode { get; private set; } = "";

        /// <summary>Last thing that happened, for the HUD. Also carries the failure text.</summary>
        static string status = "";
        public static string Status
        {
            get => RoomPrivacy.Enabled ? RoomPrivacy.SafeStatus(status) : status;
            private set => status = value;
        }

        public static bool Busy { get; private set; }

        /// <summary>Fast play mode keeps statics alive between sessions — see LobbyState.Bootstrap.</summary>
        internal static void ResetStatics()
        {
            JoinCode = "";
            Status = "";
            Busy = false;
        }

        // async void because these are button handlers with nothing to await them; every path is
        // wrapped so no exception escapes into the UI loop.
        public static async void Host(int maxPlayers = DefaultMaxPlayers)
        {
            if (!TryBegin(out var transport)) return;
            try
            {
                Status = "signing in…";
                await SignIn();

                Status = "allocating…";
                // The allocation counts peers, not players: the host does not connect to itself.
                var allocation = await RelayService.Instance.CreateAllocationAsync(Mathf.Max(1, maxPlayers - 1));
                JoinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

                var endpoint = PickEndpoint(allocation.ServerEndpoints);
                transport.SetHostRelayData(
                    endpoint.Host, (ushort)endpoint.Port,
                    allocation.AllocationIdBytes, allocation.Key, allocation.ConnectionData,
                    endpoint.Secure);

                NetworkManager.Singleton.StartHost();
                Status = "hosting";
            }
            catch (Exception e)
            {
                Fail(e);
            }
            finally
            {
                Busy = false;
            }
        }

        public static async void Join(string joinCode)
        {
            joinCode = Normalize(joinCode);
            if (string.IsNullOrEmpty(joinCode))
            {
                Status = "enter a join code";
                return;
            }

            if (!TryBegin(out var transport)) return;
            try
            {
                Status = "signing in…";
                await SignIn();

                Status = "joining…";
                var allocation = await RelayService.Instance.JoinAllocationAsync(joinCode);

                var endpoint = PickEndpoint(allocation.ServerEndpoints);
                transport.SetClientRelayData(
                    endpoint.Host, (ushort)endpoint.Port,
                    allocation.AllocationIdBytes, allocation.Key, allocation.ConnectionData,
                    allocation.HostConnectionData, endpoint.Secure);

                NetworkManager.Singleton.StartClient();
                JoinCode = joinCode;
                Status = "joined";
            }
            catch (Exception e)
            {
                Fail(e);
            }
            finally
            {
                Busy = false;
            }
        }

        /// <summary>
        /// Relay hands back one endpoint per protocol. Take the one we asked for; fall back to
        /// whatever is first rather than throwing, so a region that stops offering DTLS still works.
        /// </summary>
        internal static RelayServerEndpoint PickEndpoint(List<RelayServerEndpoint> endpoints)
        {
            if (endpoints == null || endpoints.Count == 0)
            {
                throw new InvalidOperationException("Relay returned an allocation with no endpoints.");
            }

            for (int i = 0; i < endpoints.Count; i++)
            {
                if (endpoints[i].ConnectionType == ConnectionType) return endpoints[i];
            }

            return endpoints[0];
        }

        public static string Normalize(string joinCode) =>
            string.IsNullOrWhiteSpace(joinCode) ? "" : joinCode.Trim().ToUpperInvariant();

        static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                await UnityServices.InitializeAsync();
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
        }

        static bool TryBegin(out UnityTransport transport)
        {
            transport = null;
            if (Busy) return false;

            var manager = NetworkManager.Singleton;
            if (manager == null)
            {
                Status = "no NetworkManager in the scene";
                return false;
            }

            if (manager.IsListening)
            {
                Status = "already connected";
                return false;
            }

            transport = manager.GetComponent<UnityTransport>();
            if (transport == null)
            {
                Status = "NetworkManager has no UnityTransport";
                return false;
            }

            Busy = true;
            return true;
        }

        static void Fail(Exception e)
        {
            // The first failure on a fresh machine is almost always an unlinked project, and the
            // raw exception text does not say where to fix it.
            Status = e is ServicesInitializationException
                ? "UGS not linked: Project Settings ▸ Services"
                : RoomPrivacy.Enabled ? "connection failed" : e.Message;

            JoinCode = "";
            if (RoomPrivacy.Enabled) Debug.LogError("[Relay] Connection failed (streamer mode).");
            else Debug.LogException(e);
        }
    }
}
