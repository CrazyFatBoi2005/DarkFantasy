using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Hidden tutorial quests. Each value teaches or pays for exactly one thing. The numeric value is a bit
    /// position in the replicated step mask, so it has to stay below 8.
    /// </summary>
    public enum TutorialStep : byte
    {
        None = 0,
        /// <summary>Corridor obstacle 1: practice a jump, then use a running jump to cross the moat.</summary>
        Jump = 1,
        /// <summary>Corridor obstacle 2: a low passage that needs the real crouch.</summary>
        Crouch = 2,
        /// <summary>Corridor obstacle 3: pick up a stone, put it on the marked pedestal, hit the target with a throw.</summary>
        PickupThrow = 3,
        /// <summary>Corridor obstacle 4: the player's own body is taken apart and has to be put back together.</summary>
        Skeleton = 4,
        /// <summary>Corridor obstacle 5: pass a watcher that uses the real vision system.</summary>
        Stealth = 5,
        /// <summary>After the orb: inspect the bought item and put it on.</summary>
        InspectEquip = 6,
        /// <summary>Optional niche with extra currency.</summary>
        Secret = 7,
    }

    public enum PurchaseStatus : byte { Ok = 0, UnknownOffer = 1, AlreadyOwned = 2, Insufficient = 3, GrantFailed = 4, NotAllowed = 5 }

    public enum FailReason : byte { TeamDown = 0, VoluntaryReturn = 1, Debug = 2 }

    public enum VoteStatus : byte { Idle = 0, Pending = 1, Passed = 2, Rejected = 3 }

    /// <summary>Why the economy went back to a checkpoint.</summary>
    public enum RestoreCause : byte { TeamWipe = 0, VoluntaryReturn = 1, LevelCheckpoint = 2 }

    public readonly struct PurchaseResult
    {
        public readonly PurchaseStatus Status;
        public readonly ushort ItemId;
        public readonly int Price;
        public readonly int BalanceAfter;
        public PurchaseResult(PurchaseStatus status, ushort itemId, int price, int balanceAfter)
        { Status = status; ItemId = itemId; Price = price; BalanceAfter = balanceAfter; }
        public bool Ok => Status == PurchaseStatus.Ok;
    }

    /// <summary>Order and naming of the teaching space. Pure data, shared by the builder, the controller and the tests.</summary>
    public static class CastleLayout
    {
        public const int MaxCorridors = 4;
        /// <summary>The ONE radius of the meeting: the dialogue starts within it, the floor ring is drawn at it, the gathered count and the hall raven use it.</summary>
        public const float DialogueRadius = 12f;
        /// <summary>Corridor obstacles in walking order. Meeting hall, orb and equip area follow, shared by everyone.</summary>
        public static readonly TutorialStep[] CorridorOrder =
            { TutorialStep.Jump, TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton, TutorialStep.Stealth };

        public static bool IsCorridorObstacle(TutorialStep step)
        {
            for (int i = 0; i < CorridorOrder.Length; i++) if (CorridorOrder[i] == step) return true;
            return false;
        }

        public static int IndexInCorridor(TutorialStep step)
        {
            for (int i = 0; i < CorridorOrder.Length; i++) if (CorridorOrder[i] == step) return i;
            return -1;
        }

        /// <summary>Whether a body stands inside the meeting circle (same rule the dialogue uses: 3D distance to the centre, the boundary counts as inside).</summary>
        public static bool InDialogueRange(Vector3 center, Vector3 position) => Vector3.Distance(center, position) <= DialogueRadius;

        public static string CorridorName(int corridor) => "Corridor " + (corridor + 1);
        public static string ObstacleName(TutorialStep step) => "Obstacle " + step;
    }
}
