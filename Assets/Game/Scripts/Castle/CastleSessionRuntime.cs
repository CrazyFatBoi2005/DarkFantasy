using System.Collections.Generic;
using DarkFantasy.Equipment;
using DarkFantasy.Net;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Session-lifetime half of the castle system. It sits on the NetworkManager object (like
    /// <see cref="EquipmentSessionStore"/>) because the economy state and the rollback must survive the hub
    /// scene being unloaded when the team departs, and the failure vote must work inside the expedition scene,
    /// which has no castle scene object. The vote therefore uses named messages instead of RPCs.
    /// </summary>
    public sealed class CastleSessionRuntime : MonoBehaviour
    {
        public const string MsgVote = "castle.vote";
        public const string MsgState = "castle.state";
        private const float RejectedShowSeconds = 3f;

        private NetworkManager manager;
        private CustomMessagingManager registeredFor;
        private readonly VoluntaryReturnVote vote = new VoluntaryReturnVote();
        private bool dirty, pendingReturn;
        private float rejectedAt;

        /// <summary>Server only.</summary>
        public CastleSessionState State { get; private set; }
        /// <summary>Server only. Set while a hub with the tutorial is alive.</summary>
        public bool TutorialPresent { get; set; }

        // Mirror for the HUD, valid on every peer.
        public bool ViewInSortie { get; private set; }
        public int ViewAttempt { get; private set; }
        public VoteStatus ViewVote { get; private set; }
        public int ViewYes { get; private set; }
        public int ViewTotal { get; private set; }
        public bool ViewVotedByMe { get; private set; }

        public static CastleSessionRuntime Find(NetworkManager manager) => manager == null ? null : manager.GetComponent<CastleSessionRuntime>();
        public static CastleSessionRuntime For(NetworkManager manager)
        {
            var runtime = Find(manager);
            if (runtime == null) runtime = manager.gameObject.AddComponent<CastleSessionRuntime>();
            if (manager.GetComponent<CastleHud>() == null) manager.gameObject.AddComponent<CastleHud>();
            return runtime;
        }

        private void Awake()
        {
            manager = GetComponent<NetworkManager>();
            manager.OnClientDisconnectCallback += OnLeft;
            manager.OnClientConnectedCallback += OnJoined;
            manager.OnServerStopped += OnStopped;
        }

        private void OnDestroy()
        {
            if (manager == null) return;
            manager.OnClientDisconnectCallback -= OnLeft; manager.OnClientConnectedCallback -= OnJoined; manager.OnServerStopped -= OnStopped;
            Unregister();
        }

        private void OnStopped(bool _) { State = null; vote.Reset(); pendingReturn = false; TutorialPresent = false; ViewInSortie = false; }
        private void OnJoined(ulong id) { if (manager.IsServer) dirty = true; }
        private void OnLeft(ulong id)
        {
            if (!manager.IsServer) return;
            State?.RemovePlayer(id);
            dirty = true;
        }

        /// <summary>Server. The first caller fixes the rules for the session.</summary>
        public CastleSessionState EnsureState(CastleRules rules)
        {
            if (State == null) State = new CastleSessionState(rules ?? CastleRules.Default());
            return State;
        }

        // ------------------------------------------------------------------ departure and rollback

        public bool DepartureAllowed()
        {
            if (State == null || !TutorialPresent) return true;
            return State.Progress.Check(manager.ConnectedClientsIds).Ready;
        }

        public bool ServerBeginDeparture()
        {
            if (!manager.IsServer) return false;
            EnsureState(null);
            State.BeginDeparture(new List<ulong>(manager.ConnectedClientsIds), EquipmentOf);
            vote.Reset(); pendingReturn = false; dirty = true;
            return true;
        }

        public bool ServerReportTeamDown() => ServerFail(FailReason.TeamDown);
        public bool ServerReportSortieSucceeded()
        {
            if (!manager.IsServer || State == null || !State.EndSortieSuccess(State.AttemptId)) return false;
            vote.Reset(); dirty = true; return true;
        }

        public bool ServerFail(FailReason reason)
        {
            if (!manager.IsServer || State == null) return false;
            var flow = PortalSessionFlow.Instance;
            // Outside a sortie there is nothing to roll back; a stray signal must not touch the hub.
            if (flow != null && !flow.Departing) return false;
            var report = State.TryFail(State.AttemptId, RestoreEquipment);
            if (!report.Applied) return false;
            vote.Reset(); pendingReturn = true; dirty = true;
            Debug.Log($"[Castle] Sortie {report.AttemptId} rolled back ({reason}): restored {report.RestoredPlayers}, not restored {report.FailedPlayers.Count}.");
            return true;
        }

        private EquipmentSnapshot EquipmentOf(ulong id)
        {
            var equipment = EquipmentFor(id);
            return equipment != null ? equipment.Snapshot : default;
        }

        private bool RestoreEquipment(ulong id, EquipmentSnapshot snapshot)
        {
            var equipment = EquipmentFor(id);
            return equipment != null && equipment.ServerRestore(snapshot);
        }

        private NetworkEquipment EquipmentFor(ulong id)
        {
            if (!manager.ConnectedClients.TryGetValue(id, out var client) || client.PlayerObject == null) return null;
            return client.PlayerObject.GetComponent<NetworkEquipment>();
        }

        // ------------------------------------------------------------------ vote

        /// <summary>Any peer. Yes opens the vote (or confirms a pending one); no declines a pending one.</summary>
        public void RequestVote(bool yes)
        {
            if (manager == null || !manager.IsListening) return;
            if (manager.IsServer) { ServerVote(manager.LocalClientId, yes); return; }
            using (var writer = new FastBufferWriter(2, Allocator.Temp))
            {
                writer.WriteValueSafe(yes);
                manager.CustomMessagingManager.SendNamedMessage(MsgVote, NetworkManager.ServerClientId, writer);
            }
        }

        private void ServerVote(ulong sender, bool yes)
        {
            if (State == null || !State.InSortie) return;
            var ids = manager.ConnectedClientsIds;
            if (vote.Status != VoteStatus.Pending)
            {
                if (!yes) return;
                vote.Open(State.AttemptId);
            }
            if (vote.AttemptId != State.AttemptId) return;
            var status = vote.Cast(sender, yes, ids);
            dirty = true;
            if (status == VoteStatus.Passed) ServerFail(FailReason.VoluntaryReturn);
            else if (status == VoteStatus.Rejected) rejectedAt = Time.unscaledTime;
        }

        // ------------------------------------------------------------------ messaging

        private void Register()
        {
            var messaging = manager != null && manager.IsListening ? manager.CustomMessagingManager : null;
            if (messaging == null || messaging == registeredFor) return;
            registeredFor = messaging;
            messaging.RegisterNamedMessageHandler(MsgVote, OnVoteMessage);
            messaging.RegisterNamedMessageHandler(MsgState, OnStateMessage);
        }

        private void Unregister()
        {
            if (registeredFor == null) return;
            registeredFor.UnregisterNamedMessageHandler(MsgVote);
            registeredFor.UnregisterNamedMessageHandler(MsgState);
            registeredFor = null;
        }

        private void OnVoteMessage(ulong sender, FastBufferReader reader)
        {
            if (!manager.IsServer) return;
            reader.ReadValueSafe(out bool yes);
            ServerVote(sender, yes);
        }

        private void OnStateMessage(ulong sender, FastBufferReader reader)
        {
            if (manager.IsServer) return;
            reader.ReadValueSafe(out int attempt); reader.ReadValueSafe(out bool inSortie);
            reader.ReadValueSafe(out byte status); reader.ReadValueSafe(out int yes);
            reader.ReadValueSafe(out int total); reader.ReadValueSafe(out bool mine);
            ViewAttempt = attempt; ViewInSortie = inSortie; ViewVote = (VoteStatus)status;
            ViewYes = yes; ViewTotal = total; ViewVotedByMe = mine;
        }

        private void BroadcastState()
        {
            var ids = manager.ConnectedClientsIds;
            ViewAttempt = State.AttemptId; ViewInSortie = State.InSortie; ViewVote = vote.Status;
            ViewYes = vote.YesCount(ids); ViewTotal = ids.Count; ViewVotedByMe = vote.HasVoted(manager.LocalClientId);
            for (int i = 0; i < ids.Count; i++)
            {
                if (ids[i] == manager.LocalClientId) continue;
                using (var writer = new FastBufferWriter(24, Allocator.Temp))
                {
                    writer.WriteValueSafe(ViewAttempt); writer.WriteValueSafe(ViewInSortie);
                    writer.WriteValueSafe((byte)ViewVote); writer.WriteValueSafe(ViewYes);
                    writer.WriteValueSafe(ViewTotal); writer.WriteValueSafe(vote.HasVoted(ids[i]));
                    manager.CustomMessagingManager.SendNamedMessage(MsgState, ids[i], writer);
                }
            }
        }

        // ------------------------------------------------------------------ loop

        private void Update()
        {
            Register();
            if (manager == null || !manager.IsListening) return;
            ReadKeys();
            if (!manager.IsServer || State == null) return;

            if (vote.Status == VoteStatus.Pending && vote.Evaluate(manager.ConnectedClientsIds) == VoteStatus.Passed)
                ServerFail(FailReason.VoluntaryReturn);
            if (vote.Status == VoteStatus.Rejected && Time.unscaledTime - rejectedAt > RejectedShowSeconds) { vote.Reset(); dirty = true; }
            if (pendingReturn) TryReturnToHub();
            if (dirty) { dirty = false; BroadcastState(); }
        }

        private void TryReturnToHub()
        {
            var flow = PortalSessionFlow.Instance;
            if (flow == null) { pendingReturn = false; return; }
            // The scene load can be refused while another scene event runs; keep retrying.
            if (!flow.ReturnToHub()) return;
            pendingReturn = false;
            if (LobbyState.Instance != null) LobbyState.Instance.ReopenForRetry();
        }

        private void ReadKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (ViewInSortie || (manager.IsServer && State != null && State.InSortie))
            {
                if (keyboard.f10Key.wasPressedThisFrame) RequestVote(true);
                if (keyboard.f11Key.wasPressedThisFrame) RequestVote(false);
            }
            // Debug stand-in for "the whole team died": there is no death system yet.
            if (manager.IsServer && (Application.isEditor || Debug.isDebugBuild) && keyboard.f9Key.wasPressedThisFrame)
                ServerReportTeamDown();
        }
    }
}
