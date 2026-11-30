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
        /// <summary>The player is inside the orb (the shop menu is open for them).</summary>
        bool InOrb(ulong client);
        /// <summary>Training players (those with a corridor) inside the meeting circle, how many train, and who is still awaited (cleared and filled by the call).</summary>
        void HallCount(out int gathered, out int total, List<ulong> awaited);
        /// <summary>Stage of the obstacle this player is working on: pick-up lesson 0 take, 1 put down, 2 throw; skeleton lesson 0 before the pad, 1 skull off. 0 for the others.</summary>
        int Stage(ulong client, TutorialStep step);
        /// <summary>The latest mistake of this player at this obstacle was a timeout (the skeleton lesson: the skull stayed loose too long) and not a real failure.</summary>
        bool MistakeTimedOut(ulong client, TutorialStep step);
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
        private readonly HashSet<ulong> orbSeen = new HashSet<ulong>(), pickSeen = new HashSet<ulong>(), equipSeen = new HashSet<ulong>();
        private readonly HashSet<ulong> skullSpoken = new HashSet<ulong>();
        private readonly Dictionary<string, ulong> admitted = new Dictionary<string, ulong>();
        private readonly Dictionary<(int, TutorialStep), (double At, ulong Client)> revertAt = new Dictionary<(int, TutorialStep), (double, ulong)>();
        private readonly Dictionary<(ulong, TutorialStep), int> stage = new Dictionary<(ulong, TutorialStep), int>();
        private readonly Dictionary<ulong, double> rewardAt = new Dictionary<ulong, double>();
        private readonly List<(double Due, string Id, ulong Client)> delayedRavens = new List<(double, string, ulong)>();
        private readonly List<(double At, string TextId, ulong Client)> ackHides = new List<(double, string, ulong)>();
        private readonly List<ulong> awaitedScratch = new List<ulong>();
        private readonly Func<double> clock;
        private double lastTick;
        private string lastCount, lastExit;
        private bool? lastHallOpen, lastExitOpen, lastHallSignal;

        /// <param name="clock">Seconds, the same clock as <see cref="Tick"/>. Defaults to the time of the latest tick.</param>
        public CastleHintBridge(IHintPort port, ICastleHintProgress progress, Func<double> clock = null)
        { this.port = port; this.progress = progress; this.clock = clock; }

        private double Now => clock != null ? clock() : lastTick;

        /// <summary>
        /// Every raven goes through here: right after a reward toast the raven waits a moment (the toast shows for a few seconds and a raven
        /// line over it would hide it), the world text and the signal do not wait.
        /// </summary>
        private void Raven(string id, ulong client)
        {
            if (rewardAt.TryGetValue(client, out double at) && Now - at < CastleHintLines.RavenAfterToastSeconds)
            {
                foreach (var d in delayedRavens) if (d.Id == id && d.Client == client) return;
                delayedRavens.Add((at + CastleHintLines.RavenAfterToastSeconds, id, client));
                return;
            }
            port.TriggerFor(id, client);
        }

        private int StageOf(ulong client, TutorialStep step) => stage.TryGetValue((client, step), out int s) ? s : 0;

        private static bool IsTaught(TutorialStep step) => CastleLayout.IsCorridorObstacle(step) || step == TutorialStep.InspectEquip;

        // ---------------------------------------------------------------- the three controller events

        public void OnObstacleEntered(ulong client, TutorialStep step)
        {
            int corridor = progress.CorridorOf(client);
            if (corridor < 0 || !CastleLayout.IsCorridorObstacle(step)) return;     // the secret stays unannounced; the equip lesson starts with the purchase
            if (!started.Add((client, step))) return;                                // exactly once per player and obstacle, however many ways reach here
            ShowLesson(client, corridor, step);
            Raven(CastleHintIds.Encounter(corridor, step), client);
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
            if (corridor < 0) return;
            rewardAt[client] = Now;                                  // the reward toast is on screen now: the next raven waits a moment
            if (!IsTaught(step)) return;
            port.ReportTaskDone(CastleHintIds.Encounter(corridor, step), client);
            if (step == TutorialStep.Skeleton) port.ReportTaskDone(CastleHintIds.Stage2(corridor, step), client);
            HideStations(client, corridor, step);
            port.SetSignal(CastleHintIds.Signal(corridor, step), client, false);
            revertAt.Remove((corridor, step));
            stage.Remove((client, step));
            if (CastleLayout.IsCorridorObstacle(step)) AdmitOwner(corridor, step, client);   // only this player's barrier
            else if (step == TutorialStep.InspectEquip) Raven(CastleHintIds.Done(corridor), client);   // the last lesson: the closing line
        }

        /// <summary>The player reached the next stage of a lesson (the pick-up lesson: stone taken, stone put down; the skeleton lesson: the skull came off), or the stage was reset by a mistake.</summary>
        public void OnStageChanged(ulong client, TutorialStep step, int newStage)
        {
            int corridor = progress.CorridorOf(client);
            if (corridor < 0 || !CastleLayout.IsCorridorObstacle(step)) return;
            int old = StageOf(client, step);
            stage[(client, step)] = newStage;
            if (newStage == old || !started.Contains((client, step)) || progress.StepDone(client, step)) return;
            if (step == TutorialStep.PickupThrow)
            {
                string previous = StationId(corridor, old);
                bool forward = newStage > old;
                if (forward)
                {
                    // The finished station says so for a moment and then goes: the player sees that the step was noticed.
                    port.SetText(previous, CastleHintLines.StageDone(step, old));
                    ackHides.Add((Now + CastleHintLines.StageAckSeconds, previous, client));
                }
                ShowStation(client, corridor, step, newStage, forward ? previous : null);
            }
            else if (step == TutorialStep.Skeleton && newStage >= 1)
            {
                ShowStation(client, corridor, step, newStage, null);
                if (skullSpoken.Add(client)) Raven(CastleHintIds.Stage2(corridor, step), client);
            }
            else ShowStation(client, corridor, step, newStage, null);
        }

        /// <summary>The server skipped a lesson because this body cannot do it (the hub's zombie body has no skeleton system). Nothing is announced about it but one raven line.</summary>
        public void OnStepSkipped(ulong client, TutorialStep step)
        {
            int corridor = progress.CorridorOf(client);
            if (corridor < 0 || !CastleLayout.IsCorridorObstacle(step)) return;
            started.Add((client, step));                              // this lesson never starts
            HideStations(client, corridor, step);
            port.SetSignal(CastleHintIds.Signal(corridor, step), client, false);
            revertAt.Remove((corridor, step));
            AdmitOwner(corridor, step, client);
            if (step == TutorialStep.Skeleton) Raven(CastleHintIds.Skip(corridor), client);
        }

        public void OnMistake(ulong client, TutorialStep step, double now)
        {
            int corridor = progress.CorridorOf(client);
            if (corridor < 0 || !CastleLayout.IsCorridorObstacle(step)) return;
            int current = StageOf(client, step);
            string text = step == TutorialStep.Jump && current == 0 ? CastleHintLines.Control(step, progress.Keys)
                : CastleHintLines.Mistake(step, progress.Keys, progress.MistakeTimedOut(client, step));
            if (text.Length > 0) { port.SetText(MistakeStation(corridor, step, current), text); revertAt[(corridor, step)] = (now + CastleHintLines.MistakeTextSeconds, client); }
            if (step != TutorialStep.Jump && progress.Mistakes(client, step) == 2)   // once more, then only text
            {
                // A second mistake while the skull is loose repeats the part that is still valid, not "stand on the circle".
                bool skullLoose = step == TutorialStep.Skeleton && StageOf(client, step) >= 1;
                Raven(skullLoose ? CastleHintIds.Stage2(corridor, step) : CastleHintIds.Encounter(corridor, step), client);
            }
        }

        /// <summary>Every training player is in the hall: the team raven introduces the group conversation.</summary>
        public void OnHallGathered() { if (!progress.GroupDialogueDone) port.TriggerTeam(CastleHintIds.Hall); }

        private void ShowLesson(ulong client, int corridor, TutorialStep step)
        {
            int current = progress.Stage(client, step);
            stage[(client, step)] = current;
            ShowStation(client, corridor, step, current, null);
            port.SetSignal(CastleHintIds.Signal(corridor, step), client, true);
        }

        private static string StationId(int corridor, int stageIndex) =>
            stageIndex <= 0 ? CastleHintIds.Text(corridor, TutorialStep.PickupThrow)
            : stageIndex == 1 ? CastleHintIds.Text2(corridor, TutorialStep.PickupThrow) : CastleHintIds.Text3(corridor, TutorialStep.PickupThrow);

        private static string MistakeStation(int corridor, TutorialStep step, int stageIndex) =>
            step == TutorialStep.Jump && stageIndex > 0 ? CastleHintIds.Text2(corridor, step) : CastleHintIds.Text(corridor, step);

        /// <summary>Shows the text of the current stage; <paramref name="keepVisible"/> is a station that stays up for a moment (the acknowledged one).</summary>
        private void ShowStation(ulong client, int corridor, TutorialStep step, int stageIndex, string keepVisible)
        {
            var keys = progress.Keys;
            if (step == TutorialStep.PickupThrow)
            {
                int current = Math.Min(Math.Max(stageIndex, 0), 2);
                string[] texts = { CastleHintLines.Control(step, keys), CastleHintLines.Control2(step, keys), CastleHintLines.Control3(step, keys) };
                for (int i = 0; i < 3; i++)
                {
                    string id = StationId(corridor, i);
                    if (i == current)
                    {
                        // Station 0 may carry a mistake correction right now: it is not overwritten.
                        if (i != 0 || !revertAt.ContainsKey((corridor, step))) port.SetText(id, texts[i]);
                        port.ShowText(id, client);
                    }
                    else if (id != keepVisible) port.HideText(id, client);
                }
                return;
            }
            string text = CastleHintIds.Text(corridor, step);
            if (step == TutorialStep.Jump)
            {
                string second = CastleHintIds.Text2(corridor, step);
                port.HideText(stageIndex > 0 ? text : second, client);
                string active = stageIndex > 0 ? second : text;
                if (!revertAt.ContainsKey((corridor, step)))
                    port.SetText(active, stageIndex > 0 ? CastleHintLines.Control2(step, keys) : CastleHintLines.Control(step, keys));
                port.ShowText(active, client);
                return;
            }
            port.SetText(text, CastleHintLines.ControlStage(step, keys, stageIndex));
            port.ShowText(text, client);
        }

        private void HideStations(ulong client, int corridor, TutorialStep step)
        {
            port.HideText(CastleHintIds.Text(corridor, step), client);
            if (step == TutorialStep.Jump || step == TutorialStep.PickupThrow)
                port.HideText(CastleHintIds.Text2(corridor, step), client);
            if (step == TutorialStep.PickupThrow)
                port.HideText(CastleHintIds.Text3(corridor, step), client);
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
            lastTick = now;
            foreach (var key in new List<(int, TutorialStep)>(revertAt.Keys))
            {
                var entry = revertAt[key];
                if (now < entry.At) continue;
                revertAt.Remove(key);
                int current = StageOf(entry.Client, key.Item2);
                string normal = key.Item2 == TutorialStep.Jump && current > 0 ? CastleHintLines.Control2(key.Item2, progress.Keys)
                    : CastleHintLines.ControlStage(key.Item2, progress.Keys, current);
                port.SetText(MistakeStation(key.Item1, key.Item2, current), normal);
            }
            for (int i = ackHides.Count - 1; i >= 0; i--)
            {
                if (now < ackHides[i].At) continue;
                port.HideText(ackHides[i].TextId, ackHides[i].Client);
                ackHides.RemoveAt(i);
            }
            for (int i = delayedRavens.Count - 1; i >= 0; i--)
            {
                if (now < delayedRavens[i].Due) continue;
                var d = delayedRavens[i];
                delayedRavens.RemoveAt(i);
                port.TriggerFor(d.Id, d.Client);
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
            progress.HallCount(out int gathered, out int total, awaitedScratch);
            var awaited = new List<string>();
            foreach (ulong id in awaitedScratch) awaited.Add(progress.PlayerLabel(id));
            string count = CastleHintLines.HallCount(gathered, total, awaited);
            if (count != lastCount) { lastCount = count; port.SetText(CastleHintIds.HallCount, count); port.ShowTextAll(CastleHintIds.HallCount); }
            bool signal = !progress.GroupDialogueDone;           // the beam at the table leads everyone there until the conversation is done
            if (lastHallSignal != signal) { lastHallSignal = signal; port.SetSignalAll(CastleHintIds.HallSignal, signal); }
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
                        Raven(CastleHintIds.OrbEncounter(corridor), client);
                    }
                    continue;
                }
                if (pickSeen.Add(client))
                {
                    port.HideText(CastleHintIds.OrbText, client);
                    port.SetSignal(CastleHintIds.OrbSignal, client, false);
                }
                // The equip lesson starts when the player has left the orb: while the shop menu covers the screen nobody reads a raven line.
                if (!equipSeen.Contains(client) && !progress.InOrb(client))
                {
                    equipSeen.Add(client);
                    if (!progress.StepDone(client, TutorialStep.InspectEquip))
                    {
                        ShowLesson(client, corridor, TutorialStep.InspectEquip);
                        Raven(CastleHintIds.Encounter(corridor, TutorialStep.InspectEquip), client);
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
            admitted.Clear(); revertAt.Clear(); started.Clear(); orbSeen.Clear(); pickSeen.Clear(); equipSeen.Clear(); stage.Clear(); delayedRavens.Clear(); ackHides.Clear();
            lastCount = lastExit = null; lastHallOpen = lastExitOpen = lastHallSignal = null;
            port.ApplyProgress(IsAdmitted, IsTaskDone);
            for (int corridor = 0; corridor < CastleLayout.MaxCorridors; corridor++)
            {
                foreach (var step in LinearSteps)
                {
                    port.HideTextAll(CastleHintIds.Text(corridor, step));
                    if (step == TutorialStep.Jump || step == TutorialStep.PickupThrow)
                        port.HideTextAll(CastleHintIds.Text2(corridor, step));
                    if (step == TutorialStep.PickupThrow)
                        port.HideTextAll(CastleHintIds.Text3(corridor, step));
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
                if (progress.HasFirstPick(client)) { pickSeen.Add(client); equipSeen.Add(client); }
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
            if (CastleHintIds.IsDone(encounterId, out int doneCorridor)) return progress.CorridorOf(client) == doneCorridor && progress.StepDone(client, TutorialStep.InspectEquip);
            if (CastleHintIds.IsStage2(encounterId, out int s2Corridor, out var s2Step) || CastleHintIds.IsSkip(encounterId, out s2Corridor)) { s2Step = TutorialStep.Skeleton; return progress.CorridorOf(client) == s2Corridor && (progress.StepDone(client, s2Step) || progress.PassOpen(s2Corridor, s2Step)); }
            if (!CastleHintIds.TryParse(encounterId, out int corridor, out var step, out bool gate) || gate) return false;
            return progress.CorridorOf(client) == corridor && progress.StepDone(client, step);
        }
    }
}
