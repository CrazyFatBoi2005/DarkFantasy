using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.Net
{
    /// <summary>
    /// Pre-game lobby built entirely on NGO named messages: no NetworkObject, no network prefab,
    /// nothing to place in a scene. The host owns the member list and republishes it on every
    /// change; clients only ever send their own name and ready flag.
    /// Needs exactly one thing from the project: a NetworkManager with UnityTransport in the scene.
    /// </summary>
    public sealed class LobbyState : MonoBehaviour
    {
        public const string MsgJoin = "lobby.join";
        public const string MsgReady = "lobby.ready";
        public const string MsgState = "lobby.state";
        public const ushort DefaultPort = 7777;

        public static LobbyState Instance { get; private set; }

        /// <summary>Raised on every peer the moment the host flips the lobby to started.</summary>
        public static event Action GameStarted;

        /// <summary>Scene the host loads on start. Empty = stay put and only raise <see cref="GameStarted"/>.</summary>
        public string gameScene = "";
        public string localName = "Player";

        readonly List<LobbyMember> members = new List<LobbyMember>();
        NetworkManager nm;

        public IReadOnlyList<LobbyMember> Members => members;
        public bool Started { get; private set; }
        public bool IsHost => nm != null && nm.IsServer;
        public bool IsConnected => nm != null && nm.IsListening;

        public bool LocalReady
        {
            get
            {
                if (nm == null) return false;
                int i = IndexOf(nm.LocalClientId);
                return i >= 0 && members[i].Ready;
            }
        }

        public bool EveryoneReady
        {
            get
            {
                if (members.Count == 0) return false;
                for (int i = 0; i < members.Count; i++)
                {
                    if (!members[i].Ready) return false;
                }
                return true;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            // Fast play mode keeps statics alive between sessions — clear them before re-creating.
            Instance = null;
            GameStarted = null;
            SessionLauncher.ResetStatics();

            var go = new GameObject(nameof(LobbyState));
            DontDestroyOnLoad(go);
            go.AddComponent<LobbyState>();
            go.AddComponent<PortalSessionFlow>();
            go.AddComponent<LobbyHud>();
            go.AddComponent<DarkFantasy.UI.AdaptiveMainMenu>();
            // Round status and the host's start button ride along: bootstrapping them here is the
            // one place that already survives a scene load, so no game scene has to remember them.
            go.AddComponent<RoundHud>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        void Update()
        {
            // The NetworkManager may be added to the scene after this object bootstraps, so keep
            // looking until it shows up. Costs one null check per frame once it has.
            if (nm != null) return;
            nm = NetworkManager.Singleton;
            if (nm == null) return;

            nm.OnServerStarted += OnServerStarted;
            nm.OnClientStarted += OnClientStarted;
            nm.OnClientConnectedCallback += OnClientConnected;
            nm.OnClientDisconnectCallback += OnClientDisconnected;
            nm.OnServerStopped += OnStopped;
            nm.OnClientStopped += OnStopped;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (nm == null) return;

            nm.OnServerStarted -= OnServerStarted;
            nm.OnClientStarted -= OnClientStarted;
            nm.OnClientConnectedCallback -= OnClientConnected;
            nm.OnClientDisconnectCallback -= OnClientDisconnected;
            nm.OnServerStopped -= OnStopped;
            nm.OnClientStopped -= OnStopped;
        }

        // ---------------------------------------------------------------- launching

        public static void StartHost(ushort port = DefaultPort)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || manager.IsListening) return;
            Configure("127.0.0.1", port, listenOnAll: true);
            manager.StartHost();
        }

        public static void StartClient(string address, ushort port = DefaultPort)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || manager.IsListening) return;
            Configure(address, port, listenOnAll: false);
            manager.StartClient();
        }

        public static void Disconnect()
        {
            var manager = NetworkManager.Singleton;
            if (manager != null && manager.IsListening) manager.Shutdown();
        }

        // Direct address only: the hidden developer path. Online rooms go through SessionLauncher,
        // which sets the Relay allocation on the same UnityTransport and calls the same Start methods.
        static void Configure(string address, ushort port, bool listenOnAll)
        {
            var utp = NetworkManager.Singleton.GetComponent<UnityTransport>();
            if (utp == null)
            {
                Debug.LogError("[Lobby] NetworkManager has no UnityTransport component.");
                return;
            }

            utp.SetConnectionData(address, port, listenOnAll ? "0.0.0.0" : null);
        }

        // ---------------------------------------------------------------- lifecycle

        void OnServerStarted()
        {
            members.Clear();
            Started = false;

            var messaging = nm.CustomMessagingManager;
            messaging.RegisterNamedMessageHandler(MsgJoin, OnJoinFromClient);
            messaging.RegisterNamedMessageHandler(MsgReady, OnReadyFromClient);
        }

        void OnClientStarted()
        {
            // The host writes the list directly, so only a pure client needs the snapshot handler.
            if (nm.IsServer) return;
            members.Clear();
            Started = false;
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgState, OnStateFromServer);
        }

        void OnClientConnected(ulong clientId)
        {
            if (nm.IsServer)
            {
                if (clientId == nm.LocalClientId) AddMember(clientId, localName);
                // A remote client announces its own name with MsgJoin; push the current list now
                // so it has something to draw in the meantime.
                Broadcast();
                return;
            }

            if (clientId != nm.LocalClientId) return;
            SendToServer(MsgJoin, writer => writer.WriteValueSafe(LobbyCodec.ClampName(localName)),
                sizeof(int) + LobbyCodec.MaxNameChars * 2);
        }

        void OnClientDisconnected(ulong clientId)
        {
            if (!nm.IsServer) return;
            int i = IndexOf(clientId);
            if (i < 0) return;
            members.RemoveAt(i);
            Broadcast();
        }

        void OnStopped(bool _)
        {
            var messaging = nm.CustomMessagingManager;
            if (messaging != null)
            {
                messaging.UnregisterNamedMessageHandler(MsgJoin);
                messaging.UnregisterNamedMessageHandler(MsgReady);
                messaging.UnregisterNamedMessageHandler(MsgState);
            }

            members.Clear();
            Started = false;
        }

        /// <summary>Host only. Reopens departure after a rolled-back sortie brought the team back to the hub.</summary>
        public void ReopenForRetry()
        {
            if (nm == null || !nm.IsServer) return;
            Started = false;
            Broadcast();
        }

        // ---------------------------------------------------------------- commands

        public void SetLocalReady(bool ready)
        {
            if (nm == null || !nm.IsListening || SceneManager.GetActiveScene().name == PortalSessionFlow.HubScene) return;

            if (nm.IsServer)
            {
                SetReady(nm.LocalClientId, ready);
                Broadcast();
                return;
            }

            SendToServer(MsgReady, writer => writer.WriteValueSafe(ready), sizeof(bool));
        }

        /// <summary>Host only. Commits a completed physical gathering to the expedition scene.</summary>
        public void StartGame()
        {
            if (nm == null || !nm.IsServer || Started) return;
            var portal = HubPortal.Instance;
            if (portal == null || !portal.CanDepart || PortalSessionFlow.Instance == null) return;
            if (!PortalSessionFlow.Instance.Depart()) return;
            Started = true;
            Broadcast();
            GameStarted?.Invoke();
        }

        // ---------------------------------------------------------------- messaging

        void OnJoinFromClient(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out string name);
            AddMember(sender, name);
            Broadcast();
        }

        void OnReadyFromClient(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out bool ready);
            SetReady(sender, ready);
            Broadcast();
        }

        void OnStateFromServer(ulong sender, FastBufferReader reader)
        {
            bool wasStarted = Started;
            LobbyCodec.Read(reader, members, out bool started);
            Started = started;
            if (started && !wasStarted) GameStarted?.Invoke();
        }

        void Broadcast()
        {
            if (nm == null || !nm.IsServer) return;

            var writer = new FastBufferWriter(LobbyCodec.MaxPayloadBytes(members.Count), Allocator.Temp);
            using (writer)
            {
                LobbyCodec.Write(writer, members, Started);
                var ids = nm.ConnectedClientsIds;
                for (int i = 0; i < ids.Count; i++)
                {
                    if (ids[i] == nm.LocalClientId) continue; // the host already holds the list
                    nm.CustomMessagingManager.SendNamedMessage(MsgState, ids[i], writer);
                }
            }
        }

        void SendToServer(string message, Action<FastBufferWriter> fill, int maxBytes)
        {
            var writer = new FastBufferWriter(maxBytes, Allocator.Temp);
            using (writer)
            {
                fill(writer);
                nm.CustomMessagingManager.SendNamedMessage(message, NetworkManager.ServerClientId, writer);
            }
        }

        // ---------------------------------------------------------------- list

        int IndexOf(ulong clientId)
        {
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i].ClientId == clientId) return i;
            }

            return -1;
        }

        void AddMember(ulong clientId, string name)
        {
            var member = new LobbyMember
            {
                ClientId = clientId,
                Name = LobbyCodec.ClampName(name),
                Ready = false
            };

            int i = IndexOf(clientId);
            if (i >= 0) members[i] = member;
            else members.Add(member);
        }

        void SetReady(ulong clientId, bool ready)
        {
            int i = IndexOf(clientId);
            if (i < 0) return;
            var member = members[i];
            member.Ready = ready;
            members[i] = member;
        }
    }
}
