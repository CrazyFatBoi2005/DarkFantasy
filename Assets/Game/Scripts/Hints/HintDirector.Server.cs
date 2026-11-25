using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Hints
{
    public sealed partial class HintDirector
    {
        // ------------------------------------------------------------------ scheduler wiring

        private void WireServer()
        {
            Runs.RunStarted += ServerOnRunStarted;
            Runs.PhaseChanged += ServerOnPhaseChanged;
            Runs.VotesChanged += ServerOnVotesChanged;
            Runs.RunEnded += ServerOnRunEnded;
            Runs.RunFinished += ServerOnRunFinished;
            Runs.TaskDone += ServerOnTaskDone;
            Runs.ListenerRemoved += ServerOnListenerRemoved;
        }

        private void UnwireServer()
        {
            Runs.RunStarted -= ServerOnRunStarted;
            Runs.PhaseChanged -= ServerOnPhaseChanged;
            Runs.VotesChanged -= ServerOnVotesChanged;
            Runs.RunEnded -= ServerOnRunEnded;
            Runs.RunFinished -= ServerOnRunFinished;
            Runs.TaskDone -= ServerOnTaskDone;
            Runs.ListenerRemoved -= ServerOnListenerRemoved;
        }

        private static ulong[] Targets(IReadOnlyList<ulong> list)
        {
            var array = new ulong[list.Count];
            for (int i = 0; i < array.Length; i++) array[i] = list[i];
            return array;
        }

        private ulong[] ConnectedOnly(IReadOnlyList<ulong> list)
        {
            var result = new List<ulong>(list.Count);
            foreach (var c in list) if (NetworkManager != null && NetworkManager.ConnectedClients.ContainsKey(c)) result.Add(c);
            return result.ToArray();
        }

        private void ServerOnRunStarted(HintRun run)
        {
            var def = run.Def;
            var texts = new string[def.Lines.Length]; var keys = new string[def.Lines.Length]; var seconds = new float[def.Lines.Length];
            var tempos = new float[def.Lines.Length];
            for (int i = 0; i < texts.Length; i++)
            {
                var line = def.Lines[i];
                texts[i] = line.Text ?? string.Empty; keys[i] = line.AudioKey ?? string.Empty;
                seconds[i] = HintAudio.LineSeconds(line, def.Speaker);
                tempos[i] = line.VoiceTempo;
            }
            var message = new HintRunStartMsg
            {
                RunId = run.RunId, EncounterId = def.Id, RouteId = def.RouteId ?? string.Empty, Speaker = def.Speaker ?? string.Empty,
                Audience = (byte)run.Audience, Focus = (byte)def.Focus, Arrival = (byte)def.Arrival,
                Arrive = run.Timings.Arrive, Perch = run.Timings.Perch, Speak = run.Timings.Speak, Leave = run.Timings.Leave,
                Listeners = run.ListenerCount,
                Texts = string.Join(HintRunStartMsg.Separator.ToString(), texts), AudioKeys = string.Join(HintRunStartMsg.Separator.ToString(), keys), LineSeconds = seconds, LineVoiceTempos = tempos,
            };
            if (HintRavenRoute.Find(def.RouteId) == null)
                Debug.LogWarning("[Hints] Encounter '" + def.Id + "' has no raven route on the server (route id '" + def.RouteId + "'): timings are guessed and no raven path exists.", this);
            ServerExpectPresentation(run); // before sending: a host's reply arrives synchronously
            // Only listeners get the message: a personal hint is never even sent to anybody else.
            RunStartRpc(message, RpcTarget.Group(Targets(run.Listeners), RpcTargetUse.Temp));
            var enc = HintEncounter.Find(def.Id);
            if (enc != null)
            {
                ApplyLinks(enc, run, HintTextShowWhen.RunStart, HintSignalWhen.RunStart);
                enc.FireRunStarted();
            }
            FlushReplication();
        }

        private void ServerOnPhaseChanged(HintRun run)
        {
            PhaseRpc(run.RunId, (byte)run.State, run.HasEnded ? (byte)run.EndReason : (byte)255, RpcTarget.Group(Targets(run.Listeners), RpcTargetUse.Temp));
            if (run.State != HintRunState.Speaking) return;
            var enc = HintEncounter.Find(run.EncounterId);
            if (enc == null) return;
            ApplyLinks(enc, run, HintTextShowWhen.SpeechStart, HintSignalWhen.SpeechStart);
            enc.FireSpeechStarted();
            FlushReplication();
        }

        private void ServerOnVotesChanged(HintRun run)
        {
            VotesRpc(run.RunId, run.VoteCount, run.ListenerCount, RpcTarget.Group(Targets(run.Listeners), RpcTargetUse.Temp));
        }

        private void ServerOnRunEnded(HintRun run)
        {
            // Speech, subtitles and focus are over. Skipping or hearing the speech completes nothing: no barrier opens, no text hides.
            if (run.EndReason == HintEndReason.Completed || run.EndReason == HintEndReason.Skipped)
            {
                var enc = HintEncounter.Find(run.EncounterId);
                if (enc != null) { ApplyLinks(enc, run, HintTextShowWhen.SpeechEnd, null); FlushReplication(); }
            }
            HintEncounter.Find(run.EncounterId)?.FireRunEnded();
            var ended = new HintRunEnded(run.EncounterId, run.RunId, run.InitialRecipients, run.EndReason, run.TaskDoneList());
            try { RunEnded?.Invoke(ended); } catch (Exception e) { Debug.LogException(e, this); }
        }

        private void ServerOnRunFinished(HintRun run)
        {
            ServerForgetPresentation(run.RunId);
            var targets = ConnectedOnly(run.InitialRecipients);
            if (targets.Length > 0 && IsSpawned)
                PhaseRpc(run.RunId, (byte)HintRunState.Done, run.HasEnded ? (byte)run.EndReason : (byte)HintEndReason.Cancelled, RpcTarget.Group(targets, RpcTargetUse.Temp));
        }

        private void ServerOnListenerRemoved(HintRun run, ulong clientId)
        {
            if (IsSpawned && NetworkManager.ConnectedClients.ContainsKey(clientId))
                PhaseRpc(run.RunId, (byte)HintRunState.Done, (byte)HintEndReason.Cancelled, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        private void ApplyLinks(HintEncounter enc, HintRun run, HintTextShowWhen showWhen, HintSignalWhen? signalWhen)
        {
            foreach (var link in enc.WorldTexts)
            {
                if (link.text == null || link.show != showWhen) continue;
                foreach (var c in run.Listeners) ServerShowText(link.text.Id, c);
            }
            if (signalWhen.HasValue)
                foreach (var link in enc.Signals)
                {
                    if (link.signal == null || link.activate != signalWhen.Value) continue;
                    foreach (var c in run.Listeners) ServerSetSignalActive(link.signal.Id, c, true);
                }
        }

        private void ServerOnTaskDone(string encounterId, ulong clientId)
        {
            var enc = HintEncounter.Find(encounterId);
            if (enc != null)
            {
                foreach (var barrier in enc.BarriersOpenedOnTaskDone)
                {
                    if (barrier == null) continue;
                    if (barrier.AdmissionMode == HintAdmissionMode.Team) ServerAdmitBarrierTeam(barrier.Id);
                    else ServerAdmitBarrier(barrier.Id, clientId);
                }
                foreach (var link in enc.WorldTexts)
                    if (link.text != null && link.hide == HintTextHideWhen.TaskDone) ServerHideText(link.text.Id, clientId);
            }
            // Signals whose completion condition is this task complete for this player.
            Model.Signals.NotifyTaskDone(encounterId, clientId);
            FlushReplication();
            enc?.FireTaskDone();
            try { TaskDone?.Invoke(encounterId, clientId); } catch (Exception e) { Debug.LogException(e, this); }
        }

        private void OnClientGone(ulong clientId)
        {
            Runs?.ClientDisconnected(clientId);
            tracks.Remove(clientId);
            lastCorrection.Remove(clientId);
            heldPairs.RemoveWhere(p => p.client == clientId);
            exempt.RemoveWhere(p => p.client == clientId);
            bool changed = false;
            foreach (var id in new List<string>(Model.BarrierIds)) changed |= Model.Barrier(id).Forget(clientId);
            foreach (var id in new List<string>(Model.TextIds)) changed |= Model.Text(id).Forget(clientId);
            if (changed) FlushReplication();
        }

        // ------------------------------------------------------------------ barrier, text and signal state (server mutations)

        private bool Dirty(bool changed) { if (changed) { Model.Touch(); FlushReplication(); } return changed; }

        /// <summary>Server only. Lets one player through. Idempotent (false when already admitted).</summary>
        public bool ServerAdmitBarrier(string barrierId, ulong clientId)
        {
            if (!IsServerActive || !HintIds.IsValid(barrierId)) return false;
            bool changed = Model.Barrier(barrierId).Add(clientId);
            if (changed) Model.Signals.NotifyBarrierAdmitted(barrierId, clientId);
            return Dirty(changed);
        }

        /// <summary>Server only. Opens the barrier for the whole team, now and for players who join later. False when it already was open for everyone.</summary>
        public bool ServerAdmitBarrierTeam(string barrierId)
        {
            if (!IsServerActive || !HintIds.IsValid(barrierId)) return false;
            bool changed = Model.Barrier(barrierId).AddAll();
            if (changed)
            {
                var players = new List<ulong>(); GetServerPlayers(players);
                foreach (var c in players) Model.Signals.NotifyBarrierAdmitted(barrierId, c);
            }
            return Dirty(changed);
        }

        public bool ServerRevokeBarrier(string barrierId, ulong clientId)
        {
            if (!IsServerActive || !HintIds.IsValid(barrierId)) return false;
            bool changed = Model.Barrier(barrierId).Remove(clientId);
            if (changed) ReopenBarrierSignals(barrierId, clientId);
            return Dirty(changed);
        }

        public void ServerResetBarrier(string barrierId)
        {
            if (!IsServerActive || !HintIds.IsValid(barrierId)) return;
            var players = new List<ulong>(); GetServerPlayers(players);
            bool changed = Model.Barrier(barrierId).Clear();
            if (changed) foreach (var c in players) ReopenBarrierSignals(barrierId, c);
            Dirty(changed);
        }

        private void ReopenBarrierSignals(string barrierId, ulong clientId)
        {
            foreach (var id in new List<string>(Model.Signals.Ids))
            {
                var data = Model.Signals.GetData(id);
                if (data.Completion.Kind == HintSignalConditionKind.BarrierAdmitted && data.Completion.RefId == barrierId) Model.Signals.Reopen(id, clientId);
            }
        }

        public bool ServerShowText(string textId, ulong clientId) => IsServerActive && HintIds.IsValid(textId) && Dirty(Model.Text(textId).Add(clientId));
        public bool ServerShowTextAll(string textId) => IsServerActive && HintIds.IsValid(textId) && Dirty(Model.Text(textId).AddAll());
        public bool ServerHideText(string textId, ulong clientId) => IsServerActive && HintIds.IsValid(textId) && Dirty(Model.Text(textId).Remove(clientId));
        public bool ServerHideTextAll(string textId) => IsServerActive && HintIds.IsValid(textId) && Dirty(Model.Text(textId).Clear());

        public bool ServerSetTextOverride(string textId, string text)
        {
            if (!IsServerActive || !HintIds.IsValid(textId)) return false;
            return Dirty(Model.SetTextOverride(textId, text ?? string.Empty));
        }

        public bool ServerSetSignalActive(string signalId, ulong clientId, bool active) => IsServerActive && Dirty(Model.Signals.SetActive(signalId, clientId, active));
        public bool ServerSetSignalActiveAll(string signalId, bool active) => IsServerActive && Dirty(Model.Signals.SetActiveAll(signalId, active));
        public bool ServerSetSignalIntensity(string signalId, float intensity) => IsServerActive && Dirty(Model.Signals.SetIntensity(signalId, intensity));
        public bool ServerCompleteSignal(string signalId, ulong clientId) => IsServerActive && Dirty(Model.Signals.Complete(signalId, clientId));

        // ------------------------------------------------------------------ restored progress (time return)

        /// <summary>
        /// Brings barriers, tasks and signals in line with progress restored from outside (a checkpoint, time return). Local audio history is never consulted.
        /// Every queued or running hint is cancelled: nothing stale plays after the restore. <paramref name="isAdmitted"/> answers, per barrier id and
        /// client, whether that client should be admitted. Convenience overload: tasks and signal completion follow the same function.
        /// </summary>
        public void ServerApplyProgress(Func<string, ulong, bool> isAdmitted) => ServerApplyProgress(isAdmitted, null);

        /// <summary>
        /// As above, plus <paramref name="isTaskDone"/> (encounter id, client): whether the taught action counts as done. It restores the suppression state
        /// ("done lessons are not repeated after a failed expedition") and the completion of signals whose condition is a task.
        /// </summary>
        public void ServerApplyProgress(Func<string, ulong, bool> isAdmitted, Func<string, ulong, bool> isTaskDone)
        {
            if (!IsServerActive) return;
            Runs.CancelAll();
            var players = new List<ulong>(); GetServerPlayers(players);
            var barrierIds = new HashSet<string>(Model.BarrierIds);
            foreach (var b in HintBarrier.All) if (b != null) barrierIds.Add(b.Id);
            foreach (var id in barrierIds)
            {
                var set = Model.Barrier(id); set.Clear();
                if (isAdmitted != null) foreach (var c in players) if (isAdmitted(id, c)) set.Add(c);
            }
            if (isTaskDone != null)
            {
                var encounterIds = new HashSet<string>(Runs.EncounterIds);
                foreach (var id in HintEncounter.Ids) encounterIds.Add(id);
                foreach (var id in codeDefs.Keys) encounterIds.Add(id);
                foreach (var id in encounterIds) foreach (var c in players) Runs.SetTaskDone(id, c, isTaskDone(id, c));
            }
            foreach (var id in new List<string>(Model.Signals.Ids))
            {
                var cond = Model.Signals.GetData(id).Completion;
                foreach (var c in players)
                {
                    bool met = cond.Kind == HintSignalConditionKind.BarrierAdmitted ? Model.Barrier(cond.RefId).Has(c)
                        : cond.Kind == HintSignalConditionKind.TaskDone && Runs.IsTaskDone(cond.RefId, c);
                    if (cond.Kind == HintSignalConditionKind.Manual) continue;
                    if (met) Model.Signals.Complete(id, c); else Model.Signals.Reopen(id, c);
                }
            }
            Model.Touch();
            FlushReplication();
        }

        // ------------------------------------------------------------------ per frame (server)

        private struct Track { public Vector3 lastSafe; public bool hasSafe; }
        private readonly Dictionary<ulong, Track> tracks = new Dictionary<ulong, Track>();
        private readonly Dictionary<ulong, double> lastCorrection = new Dictionary<ulong, double>();
        private readonly HashSet<(HintBarrier barrier, ulong client)> heldPairs = new HashSet<(HintBarrier, ulong)>();
        private readonly HashSet<(HintBarrier barrier, ulong client)> exempt = new HashSet<(HintBarrier, ulong)>();
        private readonly List<ulong> serverPlayers = new List<ulong>();
        /// <summary>How many times the server put a held player back. For tests and profiling.</summary>
        public int CorrectionCount { get; private set; }

        private void ServerUpdate()
        {
            Runs.Tick(Mathf.Min(Time.unscaledDeltaTime, .25f));
            ServerCheckPresentation();
            if (enforceBarriers) ServerEnforce();
        }

        private void ServerEnforce()
        {
            if (HintBarrier.All.Count == 0) return;
            GetServerPlayers(serverPlayers);
            for (int p = 0; p < serverPlayers.Count; p++)
            {
                ulong client = serverPlayers[p];
                if (!TryGetPlayerPosition(client, out var pos)) continue;
                tracks.TryGetValue(client, out var track);
                HintBarrier violated = null; bool insideAnyHeld = false;
                for (int i = 0; i < HintBarrier.All.Count; i++)
                {
                    var barrier = HintBarrier.All[i];
                    if (barrier == null || !barrier.isActiveAndEnabled || !barrier.ServerEnforce) continue;
                    var pair = (barrier, client);
                    bool held = !Model.Barrier(barrier.Id).Has(client);
                    if (!held) { heldPairs.Remove(pair); exempt.Remove(pair); continue; }
                    var center = barrier.BoxCenter; var rotation = barrier.BoxRotation; var half = barrier.HalfExtents; float margin = barrier.ServerMargin;
                    bool inside = HintBarrierMath.Contains(center, rotation, half, pos, margin);
                    // A barrier raised around a player, or a player first seen inside it, is not pushed: they may leave, then it holds.
                    if (heldPairs.Add(pair) && inside) exempt.Add(pair);
                    if (exempt.Contains(pair)) { if (!inside) exempt.Remove(pair); else insideAnyHeld = true; continue; }
                    if (inside) insideAnyHeld = true;
                    if (track.hasSafe && violated == null && HintBarrierMath.MustCorrect(center, rotation, half, track.lastSafe, true, pos, margin)) violated = barrier;
                }
                if (violated != null)
                {
                    double now = Time.unscaledTimeAsDouble;
                    if (!lastCorrection.TryGetValue(client, out var at) || now - at > .15)
                    {
                        lastCorrection[client] = now;
                        CorrectPlayer(client, track.lastSafe);
                        CorrectionCount++;
                        try { BarrierCorrected?.Invoke(violated.Id, client); } catch (Exception e) { Debug.LogException(e, this); }
                        violated.RaiseServerContact(client);
                    }
                    continue;
                }
                if (!insideAnyHeld) { track.lastSafe = pos; track.hasSafe = true; tracks[client] = track; }
            }
        }

        private void CorrectPlayer(ulong client, Vector3 position)
        {
            var body = NetworkManager.ConnectedClients[client].PlayerObject;
            if (body == null) return;
            var net = body.GetComponent<DarkFantasy.Net.NetPlayer>();
            // NetPlayer.Teleport moves the body on the server AND tells the owner, whose own copy is the movement authority.
            if (net != null) net.Teleport(position, body.transform.rotation);
            else body.transform.position = position;
        }
    }
}
