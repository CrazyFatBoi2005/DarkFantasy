using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Dialogue
{
    // Solo half of the director: one player drives the conversation exactly like the local prototype, the server
    // only validates and relays what is already being spoken to everybody else (R3).
    public sealed partial class DialogueDirector
    {
        [Header("Solo")]
        [SerializeField, Min(0f), Tooltip("A Solo participant that walks this far beyond the start radius ends the conversation.")] private float soloLeaveMargin = 2f;

        private sealed class SoloRun
        {
            public int Id;
            public DialogueSource Source;
            public string SourceId, SpeakerName, PlayerName;
            public ulong Player;
            public DialogueSession Session;
            public bool Waiting, Fallback;
            public double Deadline, LineEnd;
            public IDisposable Lease;
            public SoloLineMsg Line;
            public SoloNodeMsg LastNode;
            // A Group graph running as the one-player fallback keeps its effects: applied once, after the answer was spoken.
            public bool Terminal; // the current node is a closing line: it ends the run after its reading time
            public bool HasPendingEffect;
            public DialogueEffect PendingEffect;
        }

        private readonly Dictionary<int, SoloRun> solos = new Dictionary<int, SoloRun>();
        private readonly List<SoloRun> soloScratch = new List<SoloRun>();

        public bool TryGetSoloParticipant(string sourceId, out ulong clientId)
        {
            foreach (var run in solos.Values)
                if (run.SourceId == sourceId) { clientId = run.Player; return true; }
            clientId = default;
            return false;
        }

        private bool StartSolo(ulong initiator, DialogueSource source, DialogueGraph graph)
        {
            if (!registry.TryReserve(source.SourceId, new[] { initiator }, out int id)) return false;
            // Flags persist per player so repeat-visit entry rules behave like the local prototype.
            string key = playthroughId + "|" + source.DialogueId + "|solo|" + initiator;
            if (!flagSets.TryGetValue(key, out var flags)) flagSets[key] = flags = new HashSet<string>();
            var session = new DialogueSession(graph, flags);
            // A Group graph that runs as Solo opens with the reserved phase "solo", so its entry rules can pick a Solo start node.
            if (!session.Open(graph.Mode == DialogueMode.Group ? DialogueSource.SoloFallbackPhase : source.EntryPhase)) { registry.Release(id); return false; }
            var run = new SoloRun
            {
                Id = id, Source = source, SourceId = source.SourceId, SpeakerName = source.SpeakerName, Player = initiator,
                PlayerName = DialogueNames.Of(initiator), Session = session, Fallback = graph.Mode == DialogueMode.Group, Lease = AcquireLease(initiator)
            };
            solos[id] = run;
            PublishNode(run, NetworkManager.ServerTime.Time);
            return true;
        }

        private void PublishNode(SoloRun run, double now)
        {
            var node = run.Session.Current; run.Waiting = false; run.Terminal = node.IsTerminal;
            string text = node.TextVariant(node.TextVariantCount > 1 ? UnityEngine.Random.Range(0, node.TextVariantCount) : 0);
            string speaker = string.IsNullOrEmpty(node.Speaker) ? run.SpeakerName : node.Speaker;
            float seconds = SpokenReading(text, speaker, node.VoiceTempo, run.Source.VoiceFor(speaker));
            var choices = new ChoiceMsg[node.Choices.Count];
            for (int i = 0; i < choices.Length; i++) choices[i] = new ChoiceMsg { Id = node.Choices[i].Id, Text = node.Choices[i].Text, VoiceTempo = node.Choices[i].VoiceTempo };
            SendSoloNode(run, new SoloNodeMsg
            {
                RunId = run.Id, Revision = run.Session.Revision, SourceId = run.SourceId,
                Speaker = speaker, Text = text, Choices = choices, VoiceTempo = node.VoiceTempo, LineSeconds = seconds,
                Waiting = run.Terminal, Closing = run.Terminal
            });
            SetLine(run, false, speaker, text, now, seconds);
            if (run.Terminal) { run.Waiting = true; run.Deadline = now + seconds; } // spoken, then the run completes by itself
        }

        // Observers get the spoken line only; the participant has its own panel, so it is excluded to avoid a duplicate.
        private void SetLine(SoloRun run, bool playerSpeaks, string speaker, string text, double now, float seconds)
        {
            run.Line = new SoloLineMsg
            {
                RunId = run.Id, SourceId = run.SourceId, SpeakerName = speaker, Text = text, PlayerSpeaker = playerSpeaks,
                PlayerClientId = run.Player, RemainingSeconds = seconds, TotalSeconds = seconds
            };
            run.LineEnd = now + seconds;
            SendToObservers(run, run.Line);
        }

        private void SendToObservers(SoloRun run, SoloLineMsg message)
        {
            if (!IsSpawned) return;
            try { SoloLineRpc(message, RpcTarget.Not(run.Player, RpcTargetUse.Temp)); }
            catch (Exception e) { Debug.LogWarning("[DarkFantasy] Solo line not delivered: " + e.Message, this); }
        }

        private void SendSoloNode(SoloRun run, SoloNodeMsg message)
        {
            if (message.Choices == null) message.Choices = Array.Empty<ChoiceMsg>(); // never null, even without serialization
            run.LastNode = message;
            if (!IsSpawned || !NetworkManager.ConnectedClients.ContainsKey(run.Player)) return;
            try { SoloNodeRpc(message, RpcTarget.Single(run.Player, RpcTargetUse.Temp)); }
            catch (Exception e) { Debug.LogWarning("[DarkFantasy] Solo node not delivered: " + e.Message, this); }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SoloChoiceRpc(int runId, int revision, string choiceId, RpcParams rpc = default)
        {
            if (!solos.TryGetValue(runId, out var run) || run.Player != rpc.Receive.SenderClientId || run.Waiting || !run.Session.Active) return;
            string text = null, effectId = null, nodeId = run.Session.Current.Id;
            float tempo = 0f;
            foreach (var c in run.Session.Current.Choices)
                if (c.Id == choiceId) { text = c.Text; effectId = c.Effect; tempo = c.VoiceTempo; break; }
            if (text == null || !run.Session.Choose(choiceId, revision)) return;
            if (run.Fallback && !string.IsNullOrEmpty(effectId) && run.Source != null)
            { run.HasPendingEffect = true; run.PendingEffect = new DialogueEffect(run.Source.DialogueId, nodeId, choiceId, effectId); }
            double now = NetworkManager.ServerTime.Time;
            float seconds = AnswerReading(text, tempo);
            run.Waiting = true; run.Deadline = now + seconds;
            SendSoloNode(run, new SoloNodeMsg
            {
                RunId = run.Id, Revision = run.Session.Revision, SourceId = run.SourceId,
                Speaker = run.PlayerName, Text = text, Waiting = true, VoiceTempo = tempo, LineSeconds = seconds
            });
            SetLine(run, true, run.PlayerName, text, now, seconds);
        }

        public void RequestSoloLineSkip(int runId, int revision, bool closing)
        {
            if (IsSpawned) SoloLineSkipRpc(runId, revision, closing);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SoloLineSkipRpc(int runId, int revision, bool closing, RpcParams rpc = default)
        {
            // The chosen answer and the next NPC line may share a graph revision.
            if (solos.TryGetValue(runId, out var run) && run.Player == rpc.Receive.SenderClientId
                && run.Waiting && run.Session.Revision == revision && run.Terminal == closing)
                run.Deadline = NetworkManager.ServerTime.Time;
        }

        private void TickSolos(double now)
        {
            soloScratch.Clear(); foreach (var run in solos.Values) soloScratch.Add(run);
            foreach (var run in soloScratch)
            {
                string problem = SoloProblem(run);
                if (problem != null) { EndSolo(run, DialogueEndReason.Cancelled, problem); continue; }
                if (!run.Waiting || now < run.Deadline) continue;
                if (run.HasPendingEffect)
                {
                    run.HasPendingEffect = false; // marked before the call: a throwing listener cannot make it fire twice
                    RaiseEffect(run.Source, run.SourceId, run.PendingEffect);
                }
                if (run.Session.Active && !run.Terminal) PublishNode(run, now); else EndSolo(run, DialogueEndReason.Completed, null);
            }
        }

        private string SoloProblem(SoloRun run)
        {
            if (run.Source == null || !run.Source.isActiveAndEnabled) return DialogueTexts.SourceLost;
            if (!NetworkManager.ConnectedClients.TryGetValue(run.Player, out var client)) return DialogueTexts.RosterChanged;
            var body = client.PlayerObject;
            if (body == null || !body.IsSpawned) return DialogueTexts.ParticipantLost;
            if (!IsAlive(run.Player, body)) return DialogueTexts.DiedMidTalk(run.PlayerName);
            if (Vector3.Distance(run.Source.CenterPosition, body.transform.position) > run.Source.StartRadius + soloLeaveMargin) return DialogueTexts.Cancelled;
            return null;
        }

        private void CancelSolo(SoloRun run, string notice) => EndSolo(run, DialogueEndReason.Cancelled, notice);

        private void EndSolo(SoloRun run, DialogueEndReason reason, string notice)
        {
            if (!solos.Remove(run.Id)) return; // exactly one end per run
            SendSoloNode(run, new SoloNodeMsg { RunId = run.Id, SourceId = run.SourceId, Text = notice ?? "", Ended = true });
            SendToObservers(run, new SoloLineMsg { RunId = run.Id, SourceId = run.SourceId, PlayerClientId = run.Player, Clear = true });
            run.Lease?.Dispose(); run.Lease = null; // only the lease this run acquired
            run.Session.Close();
            registry.Release(run.Id);
            if (run.Source == null) return;
            var completion = new DialogueCompletion
            {
                SourceId = run.SourceId, DialogueId = run.Source.DialogueId, Reason = reason, Notice = notice ?? "",
                Mode = run.Fallback ? DialogueMode.Group : DialogueMode.Solo, RanAsSoloFallback = run.Fallback, Participants = new List<ulong> { run.Player }
            };
            try { run.Source.RaiseCompleted(completion); }
            catch (Exception e) { Debug.LogException(e, this); }
        }

        private void DropSoloOf(ulong clientId)
        {
            soloScratch.Clear(); foreach (var run in solos.Values) soloScratch.Add(run);
            foreach (var run in soloScratch) if (run.Player == clientId) EndSolo(run, DialogueEndReason.Cancelled, DialogueTexts.RosterChanged);
        }

        private void CancelAllSolos()
        {
            soloScratch.Clear(); foreach (var run in solos.Values) soloScratch.Add(run);
            foreach (var run in soloScratch) EndSolo(run, DialogueEndReason.Cancelled, DialogueTexts.SourceLost);
        }

        // A client that connects or reloads mid-line gets only the remaining time of what is being said now.
        private void SendSoloCatchUp(ulong clientId)
        {
            double now = NetworkManager.ServerTime.Time;
            foreach (var run in solos.Values)
            {
                if (run.Player == clientId) { SoloNodeRpc(run.LastNode, RpcTarget.Single(clientId, RpcTargetUse.Temp)); continue; }
                if (run.LineEnd <= now) continue;
                var line = run.Line; line.RemainingSeconds = (float)(run.LineEnd - now);
                SoloLineRpc(line, RpcTarget.Single(clientId, RpcTargetUse.Temp));
            }
        }
    }
}
