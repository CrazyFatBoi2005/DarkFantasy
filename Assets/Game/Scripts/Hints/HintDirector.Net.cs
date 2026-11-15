using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Hints
{
    public sealed partial class HintDirector
    {
        private NetworkList<HintStateEntry> stateList;
        private NetworkList<HintTextEntry> textList;
        private readonly List<HintStateEntry> desiredEntries = new List<HintStateEntry>();
        private readonly List<HintStateEntry> currentEntries = new List<HintStateEntry>();
        private readonly List<HintStateEntry> removeEntries = new List<HintStateEntry>();
        private readonly List<HintStateEntry> addEntries = new List<HintStateEntry>();
        private bool replicatedDirty;
        private int lastReplicatedCount = -1;
        /// <summary>Number of replicated entries on this machine (diagnostics).</summary>
        public int ReplicatedEntryCount => stateList != null && IsSpawned ? stateList.Count : 0;

        // ------------------------------------------------------------------ state replication

        /// <summary>
        /// Server: writes the model into the replicated lists with the smallest change. A NetworkList is delivered to late joiners with the
        /// full content at spawn, so a client that connects later sees the current barriers, texts and signals without any history.
        /// </summary>
        private void FlushReplication()
        {
            if (!IsServerActive || stateList == null) return;
            HintReplication.Encode(Model, desiredEntries);
            currentEntries.Clear();
            for (int i = 0; i < stateList.Count; i++) currentEntries.Add(stateList[i]);
            HintReplication.Diff(currentEntries, desiredEntries, removeEntries, addEntries);
            foreach (var e in removeEntries) stateList.Remove(e);
            foreach (var e in addEntries) stateList.Add(e);

            var wantText = new List<HintTextEntry>();
            foreach (var kv in Model.TextOverrides)
                wantText.Add(new HintTextEntry { Id = kv.Key, Text = Clip512(kv.Value) });
            for (int i = textList.Count - 1; i >= 0; i--)
                if (!wantText.Contains(textList[i])) textList.RemoveAt(i);
            foreach (var e in wantText) { bool has = false; for (int i = 0; i < textList.Count; i++) if (textList[i].Equals(e)) { has = true; break; } if (!has) textList.Add(e); }
        }

        private static FixedString512Bytes Clip512(string text)
        {
            if (string.IsNullOrEmpty(text)) return default;
            // Longest prefix that fits the buffer in UTF-8 (the buffer holds 509 bytes plus its length).
            while (System.Text.Encoding.UTF8.GetByteCount(text) > 500) text = text.Substring(0, text.Length - 1);
            return new FixedString512Bytes(text);
        }

        private void OnStateListChanged(NetworkListEvent<HintStateEntry> change) { replicatedDirty = true; }
        private void OnTextListChanged(NetworkListEvent<HintTextEntry> change) { replicatedDirty = true; }

        /// <summary>Client: rebuilds the local model from the replicated lists.</summary>
        private void ApplyReplicated()
        {
            replicatedDirty = false;
            if (IsServer || stateList == null) return;
            currentEntries.Clear();
            for (int i = 0; i < stateList.Count; i++) currentEntries.Add(stateList[i]);
            HintReplication.Decode(currentEntries, Model);
            var texts = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < textList.Count; i++) texts.Add(new KeyValuePair<string, string>(textList[i].Id.ToString(), textList[i].Text.ToString()));
            Model.ReplaceTextOverrides(texts);
            lastReplicatedCount = stateList.Count;
        }

        // ------------------------------------------------------------------ server -> listeners

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void RunStartRpc(HintRunStartMsg message, RpcParams rpc) { ClientOnRunStart(message); }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void PhaseRpc(uint runId, byte phase, byte reason, RpcParams rpc) { ClientOnPhase(runId, (HintRunState)phase, reason == 255 ? (HintEndReason?)null : (HintEndReason)reason); }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void VotesRpc(uint runId, int votes, int total, RpcParams rpc) { ClientOnVotes(runId, votes, total); }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void ShieldRpc(uint runId, Vector3 point, Vector3 normal, RpcParams rpc) { ClientOnShield(runId, point, normal); }

        // ------------------------------------------------------------------ client -> server

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SkipVoteRpc(uint runId, RpcParams rpc = default) { ServerAcceptSkipVote(runId, rpc.Receive.SenderClientId); }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ReportHitRpc(uint runId, Vector3 point, Vector3 normal, RpcParams rpc = default) { ServerAcceptHit(runId, point, normal, rpc.Receive.SenderClientId); }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ReportBarrierContactRpc(FixedString64Bytes barrierId, RpcParams rpc = default) { ServerAcceptContact(barrierId.ToString(), rpc.Receive.SenderClientId); }

        // ------------------------------------------------------------------ presentation acknowledgement (no silent failures)

        internal const byte PresentationOk = 0, PresentationDegraded = 1, PresentationFailed = 2;
        private const double AckSeconds = 3.0;
        private readonly Dictionary<(uint run, ulong client), double> pendingAcks = new Dictionary<(uint, ulong), double>();
        private readonly HashSet<(uint run, ulong client)> confirmed = new HashSet<(uint, ulong)>();
        private readonly List<(uint run, ulong client)> ackScratch = new List<(uint, ulong)>();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void PresentationRpc(uint runId, byte status, FixedString128Bytes reason, RpcParams rpc = default) { ServerAcceptPresentation(runId, status, reason.ToString(), rpc.Receive.SenderClientId); }

        private void ReportPresentation(uint runId, byte status, string reason)
        {
            if (!IsSpawned) return;
            if (reason == null) reason = string.Empty;
            if (reason.Length > 40) reason = reason.Substring(0, 40);
            if (IsServer) ServerAcceptPresentation(runId, status, reason, LocalClientId); else PresentationRpc(runId, status, reason);
        }

        private void ServerAcceptPresentation(uint runId, byte status, string reason, ulong sender)
        {
            if (!IsServerActive) return;
            pendingAcks.Remove((runId, sender));
            if (status == PresentationOk) confirmed.Add((runId, sender));
        }

        /// <summary>True once the client confirmed that it shows the raven of the run properly. Server only.</summary>
        public bool ServerPresentationConfirmed(uint runId, ulong clientId) => confirmed.Contains((runId, clientId));

        private void ServerExpectPresentation(HintRun run)
        {
            double deadline = Time.unscaledTimeAsDouble + AckSeconds;
            foreach (var c in run.Listeners) pendingAcks[(run.RunId, c)] = deadline;
        }

        private void ServerForgetPresentation(uint runId)
        {
            ackScratch.Clear();
            foreach (var k in pendingAcks.Keys) if (k.run == runId) ackScratch.Add(k);
            foreach (var k in confirmed) if (k.run == runId) ackScratch.Add(k);
            foreach (var k in ackScratch) { pendingAcks.Remove(k); confirmed.Remove(k); }
        }

        private void ServerCheckPresentation()
        {
            if (pendingAcks.Count == 0) return;
            double now = Time.unscaledTimeAsDouble;
            ackScratch.Clear();
            foreach (var kv in pendingAcks) if (now > kv.Value) ackScratch.Add(kv.Key);
            foreach (var k in ackScratch)
            {
                pendingAcks.Remove(k);
                var run = Runs.Find(k.run);
                Debug.LogWarning("[Hints] Run " + k.run + " of encounter '" + (run != null ? run.EncounterId : "?") + "': client " + k.client
                    + " did not confirm within " + AckSeconds + " s that it shows the raven. The start message did not arrive or the client failed without an error. Nothing is shown to that player.", this);
            }
        }

        /// <summary>Votes to skip the speech of the run. The server decides: personal - this vote alone; team - all listeners.</summary>
        public void RequestSkip(uint runId)
        {
            if (!IsSpawned) return;
            if (IsServer) ServerAcceptSkipVote(runId, LocalClientId); else SkipVoteRpc(runId);
        }

        internal void ReportBarrierContact(string barrierId)
        {
            if (!IsSpawned || !HintIds.IsValid(barrierId)) return;
            if (IsServer) ServerAcceptContact(barrierId, LocalClientId); else ReportBarrierContactRpc(barrierId);
        }

        // ------------------------------------------------------------------ server validation of what clients report

        private readonly Dictionary<ulong, (double window, int count)> hitRate = new Dictionary<ulong, (double, int)>();

        private void ServerAcceptSkipVote(uint runId, ulong sender)
        {
            if (!IsServerActive) return;
            // Old or foreign votes are refused by the scheduler (unknown run, wrong state, not a listener, duplicate).
            Runs.Vote(runId, sender);
        }

        private void ServerAcceptHit(uint runId, Vector3 point, Vector3 normal, ulong sender)
        {
            if (!IsServerActive) return;
            var run = Runs.Find(runId);
            if (run == null || !run.IsActive || !run.HasListener(sender)) return;
            if (!IsFinite(point) || !IsFinite(normal)) return;
            double now = Time.unscaledTimeAsDouble;
            hitRate.TryGetValue(sender, out var rate);
            if (now - rate.window > 1.0) rate = (now, 0);
            if (++rate.count > 8) { hitRate[sender] = rate; return; }
            hitRate[sender] = rate;
            var route = HintRavenRoute.Find(run.Def.RouteId);
            if (route != null && (point - route.PerchPosition(run.Def.Arrival)).sqrMagnitude > 80f * 80f) return;
            var others = new List<ulong>();
            foreach (var c in run.Listeners) if (c != sender) others.Add(c);
            if (others.Count > 0) ShieldRpc(runId, point, normal, RpcTarget.Group(others, RpcTargetUse.Temp));
            try { RavenHit?.Invoke(runId, sender, point); } catch (Exception e) { Debug.LogException(e, this); }
        }

        private void ServerAcceptContact(string barrierId, ulong sender)
        {
            if (!IsServerActive) return;
            var barrier = HintBarrier.Find(barrierId);
            if (barrier == null) return;
            // Only a held player can "try to pass", and only near the barrier as the server sees them.
            if (Model.Barrier(barrierId).Has(sender)) return;
            if (!TryGetPlayerPosition(sender, out var pos)) return;
            if (!HintBarrierMath.Contains(barrier.BoxCenter, barrier.BoxRotation, barrier.HalfExtents, pos + Vector3.up * .9f, 3f)) return;
            barrier.RaiseServerContact(sender);
        }

        private static bool IsFinite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
    }
}
