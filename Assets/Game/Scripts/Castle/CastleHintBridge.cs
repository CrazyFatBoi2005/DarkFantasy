using System;
using System.Collections.Generic;

namespace DarkFantasy.Castle
{
    /// <summary>What the bridge needs from the hints system (implemented by the director; faked in tests).</summary>
    public interface IHintPort
    {
        bool TriggerFor(string encounterId, ulong client);
        bool TriggerTeam(string encounterId);
        void ReportTaskDone(string encounterId, ulong client);
        void ShowText(string textId, ulong client);
        void HideText(string textId, ulong client);
        void HideTextAll(string textId);
        void ShowTextAll(string textId);
        void SetText(string textId, string text);
        void SetSignal(string signalId, ulong client, bool active);
        void SetSignalAll(string signalId, bool active);
        void Admit(string barrierId, ulong client);
        void Revoke(string barrierId, ulong client);
        void AdmitTeam(string barrierId);
        void ResetBarrier(string barrierId);
        void ApplyProgress(Func<string, ulong, bool> isAdmitted, Func<string, ulong, bool> isTaskDone);
    }

    /// <summary>What the bridge needs to know about real tutorial progress.</summary>
    public interface ICastleHintProgress
    {
        IReadOnlyList<ulong> Players { get; }
        int CorridorOf(ulong client);
        bool TryOwner(int corridor, out ulong client);
        bool StepDone(ulong client, TutorialStep step);
        bool PassOpen(int corridor, TutorialStep step);
        bool HasEntered(ulong client, TutorialStep step);
        bool HasFirstPick(ulong client);
        int Mistakes(ulong client, TutorialStep step);
        bool GroupDialogueDone { get; }
        bool HallGateOpen { get; }
        bool GateOpen { get; }
        bool InOrbRoom(ulong client);
        /// <summary>Training players (those with a corridor) inside the meeting hall, and how many train.</summary>
        void HallCount(out int gathered, out int total);
        string PlayerLabel(ulong client);
        CastleKeyNames Keys { get; }
    }

    /// <summary>
    /// The teaching logic as a pure object: which tutorial event drives which hint object for which player. The runtime glue
    /// (<see cref="CastleTutorialHints"/>) only connects it to the controller's events, the hint director and the clock, so the tutorial runs
    /// without it and this logic is tested without a scene.
    ///
    /// Policy: the raven speaks once per obstacle, on the first arrival at its start. A mistake never calls the raven again by itself: it
    /// swaps the control text for a short correction for a few seconds, and only the SECOND mistake at the same obstacle lets the raven
    /// repeat the lesson once. There is no automatic "stuck" detection: only the scripted events below drive hints.
    /// </summary>
    public sealed class CastleHintBridge
    {
        public static readonly TutorialStep[] LinearSteps = CastleLayout.CorridorOrder;

        private readonly IHintPort port;
        private readonly ICastleHintProgress progress;
        private readonly HashSet<(ulong, TutorialStep)> started = new HashSet<(ulong, TutorialStep)>();
        private readonly HashSet<ulong> orbSeen = new HashSet<ulong>(), pickSeen = new HashSet<ulong>();
        private readonly Dictionary<string, ulong> admitted = new Dictionary<string, ulong>();
        private readonly Dictionary<(int, TutorialStep), double> revertAt = new Dictionary<(int, TutorialStep), double>();
        private string lastCount, lastExit;
        private bool? lastHallOpen, lastExitOpen;

        public CastleHintBridge(IHintPort port, ICastleHintProgress progress) { this.port = port; this.progress = progress; }

        private static bool IsTaught(TutorialStep step) => CastleLayout.IsCorridorObstacle(step) || step == TutorialStep.InspectEquip;

        // ---------------------------------------------------------------- the three controller events

        public void OnObstacleEntered(ulong client, TutorialStep step)
        {
            int corridor = progress.CorridorOf(client);
            if (corridor < 0 || !CastleLayout.IsCorridorObstacle(step)) return;     // the secret stays unannounced; the equip lesson starts with the purchase
            if (!started.Add((client, step))) return;                                // exactly once per player and obstacle, however many ways reach here
            ShowLesson(client, corridor, step);
            port.TriggerFor(CastleHintIds.Encounter(corridor, step), client);
        }

        /// <summary>
        /// Starts the lesson of the obstacle each player is at, if its "entered" event happened before this bridge existed (the controller places a
        /// new player at once, the director or this glue may spawn a moment later). Call it after the first resync; it never repeats a lesson.
        /// </summary>
        public void CatchUp()
        {
            foreach (ulong client in progress.Players)
            {
                int corridor = progress.CorridorOf(client);
                if (corridor < 0) continue;
                foreach (var step in LinearSteps)
                {
                    if (progress.StepDone(client, step) || progress.PassOpen(corridor, step)) continue;
                    if (progress.HasEntered(client, step)) OnObstacleEntered(client, step);
                    break;
                }
            }
        }

        public void OnStepCompleted(ulong client, TutorialStep step)
        {
            int corridor = progress.CorridorOf(client);
            if (corridor < 0 || !IsTaught(step)) return;
            port.ReportTaskDone(CastleHintIds.Encounter(corridor, step), client);
            port.HideText(CastleHintIds.Text(corridor, step), client);
            if (CastleHintLines.Control2(step, progress.Keys).Length > 0) port.HideText(CastleHintIds.Text2(corridor, step), client);
            port.SetSignal(CastleHintIds.Signal(corridor, step), client, false);
            revertAt.Remove((corridor, step));
            if (CastleLayout.IsCorridorObstacle(step)) AdmitOwner(corridor, step, client);   // only this player's barrier
        }

        public void OnMistake(ulong client, TutorialStep step, double now)
        {
            int corridor = progress.CorridorOf(client);
            if (corridor < 0 || !CastleLayout.IsCorridorObstacle(step)) return;
            string text = CastleHintLines.Mistake(step, progress.Keys);
            if (text.Length > 0) { port.SetText(CastleHintIds.Text(corridor, step), text); revertAt[(corridor, step)] = now + CastleHintLines.MistakeTextSeconds; }
            if (progress.Mistakes(client, step) == 2) port.TriggerFor(CastleHintIds.Encounter(corridor, step), client);   // once more, then only text
        }

        /// <summary>Every training player is in the hall: the team raven introduces the group conversation.</summary>
        public void OnHallGathered() { if (!progress.GroupDialogueDone) port.TriggerTeam(CastleHintIds.Hall); }

        private void ShowLesson(ulong client, int corridor, TutorialStep step)
        {
            string text = CastleHintIds.Text(corridor, step);
            port.SetText(text, CastleHintLines.Control(step, progress.Keys));
            port.ShowText(text, client);
            string second = CastleHintLines.Control2(step, progress.Keys);
            if (second.Length > 0)
            {
                port.SetText(CastleHintIds.Text2(corridor, step), second);
                port.ShowText(CastleHintIds.Text2(corridor, step), client);
            }
            port.SetSignal(CastleHintIds.Signal(corridor, step), client, true);
        }

        private void AdmitOwner(int corridor, TutorialStep step, ulong client)
        {
            string gate = CastleHintIds.Gate(corridor, step);
            if (admitted.TryGetValue(gate, out var who) && who == client) return;
            port.Admit(gate, client);
            admitted[gate] = client;
        }

        // ---------------------------------------------------------------- per tick

        public void Tick(double now)
        {
            foreach (var key in new List<(int, TutorialStep)>(revertAt.Keys))
            {
                if (now < revertAt[key]) continue;
                revertAt.Remove(key);
                port.SetText(CastleHintIds.Text(key.Item1, key.Item2), CastleHintLines.Control(key.Item2, progress.Keys));
            }
            TickBarriers();
            TickTeamTexts();
            TickPlayers();
        }

        private void TickBarriers()
        {
            for (int corridor = 0; corridor < CastleLayout.MaxCorridors; corridor++)
            {
                bool hasOwner = progress.TryOwner(corridor, out ulong owner);
                foreach (var step in LinearSteps)
                {
                    string gate = CastleHintIds.Gate(corridor, step);
                    if (admitted.TryGetValue(gate, out var who) && (!hasOwner || who != owner)) { port.Revoke(gate, who); admitted.Remove(gate); }
                    // Covers a step that was skipped (a real system missing) and progress restored from outside.
                    if (hasOwner && progress.PassOpen(corridor, step)) AdmitOwner(corridor, step, owner);
                }
            }
            bool hall = progress.HallGateOpen, exit = progress.GateOpen;
            if (lastHallOpen != hall) { lastHallOpen = hall; if (hall) port.AdmitTeam(CastleHintIds.HallGate); else port.ResetBarrier(CastleHintIds.HallGate); }
            if (lastExitOpen != exit) { lastExitOpen = exit; if (exit) port.AdmitTeam(CastleHintIds.ExitGate); else port.ResetBarrier(CastleHintIds.ExitGate); }
        }

        private void TickTeamTexts()
        {
            progress.HallCount(out int gathered, out int total);
            string count = CastleHintLines.HallCount(gathered, total);
            if (count != lastCount) { lastCount = count; port.SetText(CastleHintIds.HallCount, count); port.ShowTextAll(CastleHintIds.HallCount); }
            var missing = new List<string>();
            foreach (ulong c in progress.Players) if (!progress.HasFirstPick(c)) missing.Add(progress.PlayerLabel(c));
            string exit = CastleHintLines.ExitText(missing, progress.GateOpen ? false : !progress.HallGateOpen);
            if (exit != lastExit) { lastExit = exit; port.SetText(CastleHintIds.ExitText, exit); port.ShowTextAll(CastleHintIds.ExitText); }
        }

        private void TickPlayers()
        {
            foreach (ulong client in progress.Players)
            {
                int corridor = progress.CorridorOf(client);
                if (corridor < 0) continue;                       // trained players are free; they are never taught again
                if (!progress.HasFirstPick(client))
                {
                    if (!orbSeen.Contains(client) && progress.InOrbRoom(client))
                    {
                        orbSeen.Add(client);
                        port.SetText(CastleHintIds.OrbText, CastleHintLines.OrbControl(progress.Keys));
                        port.ShowText(CastleHintIds.OrbText, client);
                        port.SetSignal(CastleHintIds.OrbSignal, client, true);
                        port.TriggerFor(CastleHintIds.OrbEncounter(corridor), client);
                    }
                }
                else if (pickSeen.Add(client))
                {
                    port.HideText(CastleHintIds.OrbText, client);
                    port.SetSignal(CastleHintIds.OrbSignal, client, false);
                    if (!progress.StepDone(client, TutorialStep.InspectEquip))
                    {
                        ShowLesson(client, corridor, TutorialStep.InspectEquip);
                        port.TriggerFor(CastleHintIds.Encounter(corridor, TutorialStep.InspectEquip), client);
                    }
                }
            }
        }

        // ---------------------------------------------------------------- restored progress

        /// <summary>
        /// After a checkpoint restore or a return to the castle: barriers, tasks and signals are set from real progress, never replayed.
        /// Texts and signals of the obstacle each player is standing at are shown again; everything else is cleared.
        /// </summary>
        public void Resync()
        {
            admitted.Clear(); revertAt.Clear(); started.Clear(); orbSeen.Clear(); pickSeen.Clear(); lastCount = lastExit = null; lastHallOpen = lastExitOpen = null;
            port.ApplyProgress(IsAdmitted, IsTaskDone);
            for (int corridor = 0; corridor < CastleLayout.MaxCorridors; corridor++)
            {
                foreach (var step in LinearSteps)
                {
                    port.HideTextAll(CastleHintIds.Text(corridor, step));
                    if (step == TutorialStep.PickupThrow) port.HideTextAll(CastleHintIds.Text2(corridor, step));
                    port.SetSignalAll(CastleHintIds.Signal(corridor, step), false);
                    if (progress.TryOwner(corridor, out ulong owner) && progress.PassOpen(corridor, step)) admitted[CastleHintIds.Gate(corridor, step)] = owner;
                }
                port.HideTextAll(CastleHintIds.Text(corridor, TutorialStep.InspectEquip));
                port.SetSignalAll(CastleHintIds.Signal(corridor, TutorialStep.InspectEquip), false);
            }
            port.HideTextAll(CastleHintIds.OrbText); port.SetSignalAll(CastleHintIds.OrbSignal, false);
            foreach (ulong client in progress.Players)
            {
                int corridor = progress.CorridorOf(client);
                if (corridor < 0) continue;
                if (progress.HasFirstPick(client)) pickSeen.Add(client);
                foreach (var done in LinearSteps) if (progress.StepDone(client, done)) started.Add((client, done));   // finished lessons are never replayed
                foreach (var step in LinearSteps)
                {
                    if (progress.StepDone(client, step) || progress.PassOpen(corridor, step)) continue;
                    if (progress.HasEntered(client, step)) ShowLesson(client, corridor, step);
                    break;                                          // only the current obstacle
                }
            }
        }

        private bool IsAdmitted(string barrierId, ulong client)
        {
            if (barrierId == CastleHintIds.HallGate) return progress.HallGateOpen;
            if (barrierId == CastleHintIds.ExitGate) return progress.GateOpen;
            if (!CastleHintIds.TryParse(barrierId, out int corridor, out var step, out bool gate) || !gate) return false;
            return progress.TryOwner(corridor, out ulong owner) && owner == client && (progress.StepDone(client, step) || progress.PassOpen(corridor, step));
        }

        private bool IsTaskDone(string encounterId, ulong client)
        {
            if (encounterId == CastleHintIds.Hall) return progress.GroupDialogueDone;
            if (CastleHintIds.IsOrbEncounter(encounterId, out int orbCorridor)) return progress.CorridorOf(client) == orbCorridor && progress.HasFirstPick(client);
            if (!CastleHintIds.TryParse(encounterId, out int corridor, out var step, out bool gate) || gate) return false;
            return progress.CorridorOf(client) == corridor && progress.StepDone(client, step);
        }
    }
}
