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

    /// <summary>Per-player tutorial steps and first-pick flags. First pick is per player and survives sorties.</summary>
    public sealed class TutorialProgress
    {
        private readonly Dictionary<ulong, byte> steps = new Dictionary<ulong, byte>();
        private readonly HashSet<ulong> firstPick = new HashSet<ulong>();

        private readonly HashSet<ulong> inspected = new HashSet<ulong>();

        public bool GroupDialogueDone { get; set; }

        /// <summary>The player opened the real inspection of the item they bought (the owner reported it, the server validated it).</summary>
        public bool HasInspected(ulong player) => inspected.Contains(player);
        public bool MarkInspected(ulong player) => inspected.Add(player);

        public byte StepMask(ulong player) => steps.TryGetValue(player, out byte mask) ? mask : (byte)0;
        public bool HasStep(ulong player, TutorialStep step) => step != TutorialStep.None && (StepMask(player) & (1 << (int)step)) != 0;
        public bool MarkStep(ulong player, TutorialStep step)
        {
            if (step == TutorialStep.None || HasStep(player, step)) return false;
            steps[player] = (byte)(StepMask(player) | (1 << (int)step));
            return true;
        }

        public bool HasFirstPick(ulong player) => firstPick.Contains(player);
        public void MarkFirstPick(ulong player) => firstPick.Add(player);
        public void SetFirstPick(ulong player, bool value) { if (value) firstPick.Add(player); else firstPick.Remove(player); }

        /// <summary>
        /// Everyone present must have received an item. The rule is per player and permanent, so a newcomer who joins
        /// a trained group is waited for while the others stay free.
        /// </summary>
        public DepartureCheck Check(IReadOnlyCollection<ulong> players)
        {
            var missing = new List<ulong>();
            if (players == null || players.Count == 0) return new DepartureCheck(false, missing);
            foreach (ulong p in players) if (!firstPick.Contains(p)) missing.Add(p);
            return new DepartureCheck(missing.Count == 0, missing);
        }

        public void RemovePlayer(ulong player) { steps.Remove(player); firstPick.Remove(player); inspected.Remove(player); }
    }
}
