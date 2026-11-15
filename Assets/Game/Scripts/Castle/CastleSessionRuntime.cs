using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;
using DarkFantasy.EventFocus;
using DarkFantasy.Net;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Session-lifetime half of the castle system. It sits on the NetworkManager object (like
    /// <see cref="EquipmentSessionStore"/>) because the economy state, the checkpoints and the return vote must survive the
    /// hub scene being unloaded when the team departs, and must work inside the expedition scene, which has no castle
    /// scene object. It therefore talks through named messages instead of RPCs.
    ///
    /// Named handlers are registered whenever a messaging manager exists and are unregistered when it stops listening,
    /// when this component is destroyed and when the session is stopped.
    /// </summary>
    public sealed class CastleSessionRuntime : MonoBehaviour
    {
        public const string MsgVote = "castle.vote";
        public const string MsgState = "castle.state";
        public const string MsgSneak = "castle.sneak";
        private const float RejectedShowSeconds = 3f;
        private const float KitScanSeconds = .5f;
        private const int StateBufferBytes = 512;

        private NetworkManager manager;
        private CustomMessagingManager registeredFor;
        private readonly VoluntaryReturnVote vote = new VoluntaryReturnVote();
        private TeamWipeTracker wipe = new TeamWipeTracker(1.5);
        private bool dirty, pendingReturn;
        private double rejectedAt, levelRestoreDeadline, nextKitScan;
        private readonly List<ulong> scratch = new List<ulong>();

        /// <summary>Server only.</summary>
        public CastleSessionState State { get; private set; }
        /// <summary>Server only. Set while a hub with the tutorial is alive.</summary>
        public bool TutorialPresent { get; set; }
        /// <summary>
        /// Server only. How "return to the castle" is carried out. Null means the normal hub flow
        /// (<see cref="PortalSessionFlow.ReturnToHub"/>); the test lab sets its own.
        /// </summary>
        public Func<bool> ReturnHandler { get; set; }
        public CastleTuning Tuning { get; private set; }
        /// <summary>Server. The economy was restored to a checkpoint (level restore, wipe or voluntary return). The hints glue resyncs from it.</summary>
        public event Action<RestoreCause> EconomyRestored;

        // Mirror for the HUD, valid on every peer.
        public bool ViewInSortie { get; private set; }
        public int ViewSortie { get; private set; }
        public VoteStatus ViewVote { get; private set; }
        public int ViewYes { get; private set; }
        public int ViewTotal { get; private set; }
        public bool ViewVotedByMe { get; private set; }
        public int ViewFalls { get; private set; }
        public int ViewReturns { get; private set; }
        public int ViewCheckpoints { get; private set; }
        public readonly List<KeyValuePair<ulong, bool?>> ViewVoters = new List<KeyValuePair<ulong, bool?>>();
        public double ViewSortieStartedAt { get; private set; }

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

        private void OnStopped(bool _)
        {
            State = null; vote.Reset(); wipe.Reset(); pendingReturn = false; TutorialPresent = false; ViewInSortie = false;
            levelRestoreDeadline = 0; ReturnHandler = null; ViewVoters.Clear();
            Unregister();
        }
        private void OnJoined(ulong id) { if (manager.IsServer) dirty = true; }
        private void OnLeft(ulong id)
        {
            if (!manager.IsServer) return;
            State?.RemovePlayer(id);
            dirty = true;
        }

        /// <summary>Server. The first caller fixes the rules for the session.</summary>
        public CastleSessionState EnsureState(CastleRules rules, CastleTuning tuning = null)
        {
            if (State == null) State = new CastleSessionState(rules ?? CastleRules.Default());
            if (tuning != null && tuning != Tuning)
            {
                Tuning = tuning;
                wipe = new TeamWipeTracker(tuning.WipeGraceSeconds);
            }
            return State;
        }

        private double Now => Time.unscaledTimeAsDouble;
        private float LevelRestoreGrace => Tuning != null ? Tuning.LevelRestoreGraceSeconds : 8f;

        // ------------------------------------------------------------------ departure, checkpoints, restore

        public bool DepartureAllowed()
        {
            if (State == null || !TutorialPresent) return true;
            return State.Progress.Check(manager.ConnectedClientsIds).Ready;
        }

        /// <summary>Players that have a readable equipment state; only they can be part of a checkpoint.</summary>
        private List<ulong> Members()
        {
            var list = new List<ulong>();
            var ids = manager.ConnectedClientsIds;
            for (int i = 0; i < ids.Count; i++)
            {
                var equipment = EquipmentFor(ids[i]);
                if (equipment != null && equipment.Ready) list.Add(ids[i]);
            }
            return list;
        }

        public bool ServerBeginDeparture()
        {
            if (!manager.IsServer) return false;
            EnsureState(null);
            State.BeginDeparture(Members(), EquipmentOf);
            vote.Reset(); pendingReturn = false; levelRestoreDeadline = 0; wipe.Reset(); dirty = true;
            ViewSortieStartedAt = Now;
            return true;
        }

        /// <summary>Server. A level saved a checkpoint; the economy is captured at this moment.</summary>
        public bool ServerSaveCheckpoint(string id)
        {
            if (!manager.IsServer || State == null) return false;
            if (!State.SaveCheckpoint(id, Members(), EquipmentOf)) return false;
            dirty = true;
            Debug.Log($"[Castle] Checkpoint '{id}' saved (segment {State.Last.Segment}).");
            return true;
        }

        /// <summary>Server. The level restored its own world; restore the economy to the same checkpoint.</summary>
        public bool ServerCheckpointRestored()
        {
            if (!manager.IsServer || State == null || pendingReturn) return false;
            var report = State.TryRestore(RestoreCause.LevelCheckpoint, Now, manager.ConnectedClientsIds, RestoreEquipment);
            if (!report.Applied) return false;
            levelRestoreDeadline = 0; vote.Reset(); dirty = true;
            EconomyRestored?.Invoke(RestoreCause.LevelCheckpoint);
            Debug.Log($"[Castle] Level restored to '{report.CheckpointId}': {report.RestoredPlayers} players restored, {report.FailedPlayers.Count} not restored.");
            return true;
        }

        public bool ServerReportTeamDown() => ServerReturn(RestoreCause.TeamWipe);

        /// <summary>Server. Restores the economy (last checkpoint, or the departure for a voluntary return) and sends the team to the castle.</summary>
        public bool ServerReturn(RestoreCause cause)
        {
            if (!manager.IsServer || State == null || pendingReturn) return false;
            var report = State.TryRestore(cause, Now, manager.ConnectedClientsIds, RestoreEquipment);
            if (!report.Applied) return false;
            vote.Reset(); pendingReturn = true; levelRestoreDeadline = 0; dirty = true;
            EconomyRestored?.Invoke(cause);
            Debug.Log($"[Castle] Sortie {State.SortieId} returns to the castle ({cause}) from '{report.CheckpointId}': restored {report.RestoredPlayers}, not restored {report.FailedPlayers.Count}.");
            return true;
        }

        /// <summary>Server. The sortie succeeded: loot stays (nothing is restored), failure signals stop mattering, the team returns.</summary>
        public bool ServerReportSortieSucceeded()
        {
            if (!manager.IsServer || State == null || pendingReturn || !State.EndSortieSuccess()) return false;
            vote.Reset(); pendingReturn = true; levelRestoreDeadline = 0; dirty = true;
            Debug.Log($"[Castle] Sortie {State.SortieId} succeeded: loot committed.");
            return true;
        }

        public bool ServerAward(ulong clientId, string key, int amount)
        {
            if (!manager.IsServer || State == null || !manager.ConnectedClients.ContainsKey(clientId)) return false;
            if (!State.TryAward(clientId, key, amount)) return false;
            dirty = true; return true;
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
            var player = CastleBody.PlayerOf(manager, id);
            return player != null ? player.GetComponent<NetworkEquipment>() : null;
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

        /// <summary>Owner of a remote body: report the sneaking state to the server.</summary>
        public void SendSneak(bool sneaking)
        {
            if (manager == null || !manager.IsListening || manager.IsServer) return;
            using (var writer = new FastBufferWriter(2, Allocator.Temp))
            {
                writer.WriteValueSafe(sneaking);
                manager.CustomMessagingManager.SendNamedMessage(MsgSneak, NetworkManager.ServerClientId, writer);
            }
        }

        private void ServerVote(ulong sender, bool yes)
        {
            if (State == null || !State.InSortie || pendingReturn) return;
            var ids = manager.ConnectedClientsIds;
            if (vote.Status != VoteStatus.Pending)
            {
                if (!yes) return;
                vote.Open(State.SortieId, Now);
            }
            if (vote.AttemptId != State.SortieId) return;
            var status = vote.Cast(sender, yes, ids);
            dirty = true;
            if (status == VoteStatus.Passed) ServerReturn(RestoreCause.VoluntaryReturn);
            else if (status == VoteStatus.Rejected) rejectedAt = Now;
        }

        // ------------------------------------------------------------------ messaging

        private void Register()
        {
            var messaging = manager != null && manager.IsListening ? manager.CustomMessagingManager : null;
            if (messaging == null || messaging == registeredFor) return;
            Unregister();
            registeredFor = messaging;
            messaging.RegisterNamedMessageHandler(MsgVote, OnVoteMessage);
            messaging.RegisterNamedMessageHandler(MsgState, OnStateMessage);
            messaging.RegisterNamedMessageHandler(MsgSneak, OnSneakMessage);
        }

        private void Unregister()
        {
            if (registeredFor == null) return;
            registeredFor.UnregisterNamedMessageHandler(MsgVote);
            registeredFor.UnregisterNamedMessageHandler(MsgState);
            registeredFor.UnregisterNamedMessageHandler(MsgSneak);
            registeredFor = null;
        }

        private void OnVoteMessage(ulong sender, FastBufferReader reader)
        {
            if (!manager.IsServer) return;
            reader.ReadValueSafe(out bool yes);
            ServerVote(sender, yes);
        }

        private void OnSneakMessage(ulong sender, FastBufferReader reader)
        {
            if (!manager.IsServer) return;
            reader.ReadValueSafe(out bool sneaking);
            var player = CastleBody.PlayerOf(manager, sender);
            var kit = player != null ? player.GetComponent<CastlePlayerKit>() : null;
            if (kit != null) kit.ApplyRemoteSneak(sneaking);
        }

        private void OnStateMessage(ulong sender, FastBufferReader reader)
        {
            if (manager.IsServer) return;
            reader.ReadValueSafe(out int sortie); reader.ReadValueSafe(out bool inSortie);
            reader.ReadValueSafe(out byte status); reader.ReadValueSafe(out int yes);
            reader.ReadValueSafe(out int total); reader.ReadValueSafe(out bool mine);
            reader.ReadValueSafe(out int falls); reader.ReadValueSafe(out int returns); reader.ReadValueSafe(out int checkpoints);
            reader.ReadValueSafe(out byte voters);
            ViewVoters.Clear();
            for (int i = 0; i < voters; i++)
            {
                reader.ReadValueSafe(out ulong id); reader.ReadValueSafe(out byte v);
                ViewVoters.Add(new KeyValuePair<ulong, bool?>(id, v == 0 ? (bool?)null : v == 1));
            }
            if (inSortie && (!ViewInSortie || sortie != ViewSortie)) ViewSortieStartedAt = Now;
            ViewSortie = sortie; ViewInSortie = inSortie; ViewVote = (VoteStatus)status;
            ViewYes = yes; ViewTotal = total; ViewVotedByMe = mine;
            ViewFalls = falls; ViewReturns = returns; ViewCheckpoints = checkpoints;
        }

        private void BroadcastState()
        {
            var ids = manager.ConnectedClientsIds;
            var stats = State.Stats;
            ViewSortie = State.SortieId; ViewInSortie = State.InSortie; ViewVote = vote.Status;
            ViewYes = vote.YesCount(ids); ViewTotal = ids.Count; ViewVotedByMe = vote.HasVoted(manager.LocalClientId);
            ViewFalls = stats.Falls; ViewReturns = stats.Returns; ViewCheckpoints = stats.CheckpointsSaved;
            ViewVoters.Clear();
            int count = Math.Min(ids.Count, 16);
            for (int i = 0; i < count; i++) ViewVoters.Add(new KeyValuePair<ulong, bool?>(ids[i], vote.VoteOf(ids[i])));
            for (int i = 0; i < ids.Count; i++)
            {
                if (ids[i] == manager.LocalClientId) continue;
                using (var writer = new FastBufferWriter(StateBufferBytes, Allocator.Temp, StateBufferBytes))
                {
                    writer.WriteValueSafe(ViewSortie); writer.WriteValueSafe(ViewInSortie);
                    writer.WriteValueSafe((byte)ViewVote); writer.WriteValueSafe(ViewYes);
                    writer.WriteValueSafe(ViewTotal); writer.WriteValueSafe(vote.HasVoted(ids[i]));
                    writer.WriteValueSafe(ViewFalls); writer.WriteValueSafe(ViewReturns); writer.WriteValueSafe(ViewCheckpoints);
                    writer.WriteValueSafe((byte)count);
                    for (int k = 0; k < count; k++)
                    {
                        writer.WriteValueSafe(ids[k]);
                        var v = vote.VoteOf(ids[k]);
                        writer.WriteValueSafe((byte)(v == null ? 0 : v.Value ? 1 : 2));
                    }
                    manager.CustomMessagingManager.SendNamedMessage(MsgState, ids[i], writer);
                }
            }
        }

        // ------------------------------------------------------------------ loop

        private void Update()
        {
            if (manager == null) return;
            if (!manager.IsListening) { Unregister(); return; }
            Register();
            InstallKits();
            ReadKeys();
            if (!manager.IsServer || State == null) return;
            ServerTick(Now);
        }

        private void InstallKits()
        {
            if (Time.unscaledTime < nextKitScan) return;
            nextKitScan = Time.unscaledTime + KitScanSeconds;
            var controller = CastleTutorialController.Instance;
            if (controller == null || !controller.IsSpawned) return;
            for (int i = 0; i < NetPlayer.All.Count; i++)
                if (NetPlayer.All[i] != null && NetPlayer.All[i].IsSpawned) CastlePlayerKit.Install(NetPlayer.All[i]);
        }

        private void ServerTick(double now)
        {
            var ids = manager.ConnectedClientsIds;
            if (vote.Status == VoteStatus.Pending)
            {
                if (vote.Evaluate(ids) == VoteStatus.Passed) ServerReturn(RestoreCause.VoluntaryReturn);
                else if (vote.TimedOut(now)) { vote.Reset(); dirty = true; }
            }
            if (vote.Status == VoteStatus.Rejected && now - rejectedAt > RejectedShowSeconds) { vote.Reset(); dirty = true; }

            if (State.InSortie && !pendingReturn) DetectWipe(now, ids);
            else { wipe.Reset(); levelRestoreDeadline = 0; }

            // A level with checkpoints is expected to restore its own world; if it never does, the castle takes over.
            if (levelRestoreDeadline > 0 && now >= levelRestoreDeadline) { levelRestoreDeadline = 0; ServerReturn(RestoreCause.TeamWipe); }
            if (pendingReturn) TryReturnToHub();
            if (dirty) { dirty = false; BroadcastState(); }
        }

        private void DetectWipe(double now, IReadOnlyList<ulong> ids)
        {
            int known = 0, dead = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                bool isDead = CastleBody.IsAshDead(CastleBody.PlayerOf(manager, ids[i]), out bool readable);
                if (!readable) continue;
                known++; if (isDead) dead++;
            }
            if (dead < ids.Count) levelRestoreDeadline = 0;            // somebody stands again: the level (or a revive) handled it
            if (!wipe.Tick(now, ids.Count, known, dead)) return;
            Debug.Log("[Castle] Every connected player is ash-dead: team wiped.");
            if (State.LevelHasCheckpoints) levelRestoreDeadline = now + LevelRestoreGrace;
            else ServerReturn(RestoreCause.TeamWipe);
        }

        private void TryReturnToHub()
        {
            bool done;
            if (ReturnHandler != null) done = ReturnHandler();
            else
            {
                var flow = PortalSessionFlow.Instance;
                // Without a hub flow, or when no expedition is running, there is nothing to return from: do not retry forever.
                if (flow == null || !flow.Departing) { pendingReturn = false; State.EndSortieReturned(); return; }
                // The scene load can be refused while another scene event runs; keep retrying.
                done = flow.ReturnToHub();
            }
            if (!done) return;
            pendingReturn = false;
            State.EndSortieReturned();
            if (LobbyState.Instance != null) LobbyState.Instance.ReopenForRetry();
            dirty = true;
        }

        private void ReadKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            // Debug stand-in for "the whole team died" (the real detection reads confirmed death).
            if (manager.IsServer && (Application.isEditor || Debug.isDebugBuild) && keyboard.f9Key.wasPressedThisFrame)
                ServerReportTeamDown();
            if (!(ViewInSortie || (manager.IsServer && State != null && State.InSortie))) return;
            if (Cursor.lockState != CursorLockMode.Locked) return;
            var local = NetPlayer.Local;
            if (local != null && PlayerActionLocks.Blocks(local)) return;
            if (keyboard[CastleControls.VoteYesKey].wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) RequestVote(true);
            if (keyboard[CastleControls.VoteNoKey].wasPressedThisFrame) RequestVote(false);
        }
    }
}
