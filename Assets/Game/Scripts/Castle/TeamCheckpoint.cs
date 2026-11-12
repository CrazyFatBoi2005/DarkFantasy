using System.Collections.Generic;
using DarkFantasy.Equipment;

namespace DarkFantasy.Castle
{
    public readonly struct PlayerCheckpoint
    {
        public readonly int Balance;
        /// <summary>Owned items, equipped items and class exactly as they were when the checkpoint was saved.</summary>
        public readonly EquipmentSnapshot Equipment;
        public readonly bool FirstPick;
        public PlayerCheckpoint(int balance, EquipmentSnapshot equipment, bool firstPick)
        { Balance = balance; Equipment = equipment; FirstPick = firstPick; }
    }

    /// <summary>
    /// Economy state of the team at one checkpoint. The departure from the castle is the first checkpoint of a
    /// sortie; a level may save more. Immutable once captured.
    /// </summary>
    public sealed class TeamCheckpoint
    {
        public readonly string Id;
        /// <summary>Unique and increasing over the whole session; used to recognise duplicate restore signals.</summary>
        public readonly int Serial;
        /// <summary>0 for the departure, then 1, 2 ... for every checkpoint the level saved.</summary>
        public readonly int Segment;
        public readonly Dictionary<ulong, PlayerCheckpoint> Players = new Dictionary<ulong, PlayerCheckpoint>();
        public TeamCheckpoint(string id, int serial, int segment) { Id = id; Serial = serial; Segment = segment; }
    }

    /// <summary>Counters of one sortie. A restore never rolls them back.</summary>
    public readonly struct SortieStatistics
    {
        /// <summary>Team wipes (the whole team was out).</summary>
        public readonly int Falls;
        /// <summary>Returns to a checkpoint or to the castle (every applied restore).</summary>
        public readonly int Returns;
        public readonly int CheckpointsSaved;
        public SortieStatistics(int falls, int returns, int checkpoints) { Falls = falls; Returns = returns; CheckpointsSaved = checkpoints; }
    }

    public readonly struct RestoreReport
    {
        public readonly bool Applied;
        public readonly string CheckpointId;
        public readonly int RestoredPlayers;
        /// <summary>Players whose equipment could not be restored (for example not spawned).</summary>
        public readonly IReadOnlyList<ulong> FailedPlayers;
        public RestoreReport(bool applied, string id, int restored, IReadOnlyList<ulong> failed)
        { Applied = applied; CheckpointId = id; RestoredPlayers = restored; FailedPlayers = failed; }
        public static RestoreReport NotApplied => new RestoreReport(false, null, 0, System.Array.Empty<ulong>());
    }
}
