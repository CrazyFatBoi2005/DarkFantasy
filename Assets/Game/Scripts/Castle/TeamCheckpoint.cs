using System.Collections.Generic;
using DarkFantasy.Equipment;

namespace DarkFantasy.Castle
{
    public readonly struct PlayerCheckpoint
    {
        public readonly int Balance;
        /// <summary>Owned items, equipped items and class exactly as they were at departure.</summary>
        public readonly EquipmentSnapshot Equipment;
        public readonly bool FirstPick;
        public PlayerCheckpoint(int balance, EquipmentSnapshot equipment, bool firstPick)
        { Balance = balance; Equipment = equipment; FirstPick = firstPick; }
    }

    /// <summary>The state a new attempt starts from. Replaced, never merged, at every departure.</summary>
    public sealed class TeamCheckpoint
    {
        public readonly int AttemptId;
        public readonly bool TutorialComplete;
        public readonly Dictionary<ulong, PlayerCheckpoint> Players = new Dictionary<ulong, PlayerCheckpoint>();
        public TeamCheckpoint(int attemptId, bool tutorialComplete) { AttemptId = attemptId; TutorialComplete = tutorialComplete; }
    }

    public readonly struct FailureReport
    {
        public readonly bool Applied;
        public readonly int AttemptId;
        public readonly int RestoredPlayers;
        /// <summary>Players in the checkpoint whose equipment could not be restored (e.g. disconnected).</summary>
        public readonly IReadOnlyList<ulong> FailedPlayers;
        public FailureReport(bool applied, int attemptId, int restored, IReadOnlyList<ulong> failed)
        { Applied = applied; AttemptId = attemptId; RestoredPlayers = restored; FailedPlayers = failed; }
        public static FailureReport NotApplied => new FailureReport(false, 0, 0, System.Array.Empty<ulong>());
    }
}
