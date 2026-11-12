using System.Collections.Generic;

namespace DarkFantasy.Castle
{
    public readonly struct DepartureCheck
    {
        public readonly bool Ready;
        /// <summary>Players who still have to actually receive an item (opening the menu does not count).</summary>
        public readonly IReadOnlyList<ulong> MissingPick;
        public DepartureCheck(bool ready, IReadOnlyList<ulong> missing) { Ready = ready; MissingPick = missing; }
    }

    /// <summary>Per-player tutorial steps, first-pick flags and the team "tutorial finished" flag.</summary>
    public sealed class TutorialProgress
    {
        private readonly Dictionary<ulong, byte> steps = new Dictionary<ulong, byte>();
        private readonly HashSet<ulong> firstPick = new HashSet<ulong>();

        public bool TeamComplete { get; private set; }
        public bool GroupDialogueDone { get; set; }

        public byte StepMask(ulong player) => steps.TryGetValue(player, out byte mask) ? mask : (byte)0;
        public bool HasStep(ulong player, TutorialStep step) => (StepMask(player) & (1 << (int)step)) != 0;
        public bool MarkStep(ulong player, TutorialStep step)
        {
            if (step == TutorialStep.None || HasStep(player, step)) return false;
            steps[player] = (byte)(StepMask(player) | (1 << (int)step));
            return true;
        }

        public bool HasFirstPick(ulong player) => firstPick.Contains(player);
        public void MarkFirstPick(ulong player) => firstPick.Add(player);
        public void SetFirstPick(ulong player, bool value) { if (value) firstPick.Add(player); else firstPick.Remove(player); }

        public void CompleteTeam() => TeamComplete = true;

        public DepartureCheck Check(IReadOnlyCollection<ulong> players)
        {
            var missing = new List<ulong>();
            if (players == null || players.Count == 0) return new DepartureCheck(false, missing);
            if (TeamComplete) return new DepartureCheck(true, missing);
            foreach (ulong p in players) if (!firstPick.Contains(p)) missing.Add(p);
            return new DepartureCheck(missing.Count == 0, missing);
        }

        public void RemovePlayer(ulong player) { steps.Remove(player); firstPick.Remove(player); }
    }
}
