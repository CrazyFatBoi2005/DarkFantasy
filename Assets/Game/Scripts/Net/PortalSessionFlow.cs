using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.Net
{
    /// <summary>Session scene lifecycle. Scene callbacks only update state; transitions occur on Update.</summary>
    public sealed class PortalSessionFlow : MonoBehaviour
    {
        public const string HubScene = "PortalFloor";
        public static PortalSessionFlow Instance { get; private set; }
        readonly HashSet<ulong> synchronized = new HashSet<ulong>();
        NetworkManager manager;
        NetworkSceneManager sceneManager;
        bool hadSession, returning, loadingHub, startingRound;
        public bool Departing { get; private set; }
        public bool HubLoaded { get; private set; }
        public bool IsSynchronized(ulong id) => HubLoaded && synchronized.Contains(id);

        void Awake() => Instance = this;
        void Update()
        {
            if (manager == null) Bind(NetworkManager.Singleton);
            if (manager == null || returning) return;
            if (manager.IsListening && sceneManager == null)
            {
                sceneManager = manager.SceneManager;
                sceneManager.OnLoadEventCompleted += Loaded;
                sceneManager.OnSynchronizeComplete += Synchronized;
            }
            if (manager.IsConnectedClient) hadSession = true;
            if (hadSession && !manager.IsListening && !manager.ShutdownInProgress)
            {
                hadSession = false;
                StartCoroutine(ReturnToLobby());
                return;
            }
            if (!manager.IsServer || !manager.IsConnectedClient) return;
            if (!loadingHub && SceneManager.GetActiveScene().name == "Lobby")
            {
                var result = manager.SceneManager.LoadScene(HubScene, LoadSceneMode.Single);
                if (result == SceneEventProgressStatus.Started) loadingHub = true;
                else if (result != SceneEventProgressStatus.SceneEventInProgress)
                {
                    Debug.LogError("[PortalSession] Cannot load hub: " + result);
                    manager.Shutdown();
                }
            }
            if (startingRound && MazeGame.Instance != null && MazeGame.Instance.IsSpawned)
            {
                foreach (ulong id in manager.ConnectedClientsIds)
                    if (manager.ConnectedClients[id].PlayerObject == null) return;
                startingRound = false;
                MazeGame.Instance.StartRound();
            }
        }

        void Bind(NetworkManager value)
        {
            if (value == null) return;
            manager = value;
            DarkFantasy.Castle.CastleSessionRuntime.For(value); // every peer needs the vote/state message handlers, even in scenes without the tutorial
            manager.NetworkConfig.ConnectionApproval = true;
            manager.ConnectionApprovalCallback = Approve;
            manager.OnClientDisconnectCallback += Left;
        }
        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.Approved = !Departing && manager.ConnectedClientsIds.Count < RelayLauncher.DefaultMaxPlayers;
            response.CreatePlayerObject = response.Approved;
            response.Pending = false;
            response.Reason = response.Approved ? "" : "Room unavailable: full or expedition started.";
        }
        void Left(ulong id) => synchronized.Remove(id);
        void Synchronized(ulong id) { if (HubLoaded) synchronized.Add(id); }
        void Loaded(string scene, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            if (manager == null || !manager.IsServer) return;
            foreach (ulong id in timedOut)
                if (id != manager.LocalClientId && manager.ConnectedClients.ContainsKey(id)) manager.DisconnectClient(id);
            if (scene == HubScene)
            {
                HubLoaded = true;
                Departing = false; // also covers the return from a rolled-back sortie
                synchronized.Clear();
                foreach (ulong id in completed) synchronized.Add(id);
            }
            else if (scene == "Maze" && Departing) startingRound = true;
        }
        public bool Depart()
        {
            if (manager == null || !manager.IsServer || Departing || !HubLoaded) return false;
            foreach (ulong id in manager.ConnectedClientsIds)
            {
                var player = manager.ConnectedClients[id].PlayerObject;
                var equipment = player != null ? player.GetComponent<DarkFantasy.Equipment.NetworkEquipment>() : null;
                if (equipment == null || !equipment.HasClass) return false;
            }
            if (!DarkFantasy.Castle.CastleHooks.DepartureAllowed(manager)) return false;
            Departing = true;
            var result = manager.SceneManager.LoadScene("Maze", LoadSceneMode.Single);
            if (result == SceneEventProgressStatus.Started) { DarkFantasy.Castle.CastleHooks.Departed(manager); return true; }
            Departing = false;
            Debug.LogWarning("[PortalSession] Expedition load postponed: " + result);
            return false;
        }
        /// <summary>Server. Brings the team back to the hub after a rolled-back sortie; retried by the caller while a scene event is busy.</summary>
        public bool ReturnToHub()
        {
            if (manager == null || !manager.IsServer || !Departing || returning) return false;
            if (manager.SceneManager.LoadScene(HubScene, LoadSceneMode.Single) != SceneEventProgressStatus.Started) return false;
            HubLoaded = startingRound = false;
            synchronized.Clear();
            return true;
        }
        IEnumerator ReturnToLobby()
        {
            returning = true;
            Unbind();
            if (manager != null) Destroy(manager.gameObject);
            yield return null;
            manager = null;
            HubLoaded = loadingHub = Departing = startingRound = false;
            synchronized.Clear();
            RelayLauncher.ResetStatics();
            SceneManager.LoadScene("Lobby");
            returning = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        void Unbind()
        {
            if (sceneManager != null)
            {
                sceneManager.OnLoadEventCompleted -= Loaded;
                sceneManager.OnSynchronizeComplete -= Synchronized;
                sceneManager = null;
            }
            if (manager != null)
            {
                manager.OnClientDisconnectCallback -= Left;
                manager.ConnectionApprovalCallback = null;
            }
        }
        void OnDestroy() { Unbind(); if (Instance == this) Instance = null; }
    }
}
