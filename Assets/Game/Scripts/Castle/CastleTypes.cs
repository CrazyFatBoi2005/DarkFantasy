namespace DarkFantasy.Castle
{
    /// <summary>Tutorial steps that pay currency. Values are replicated as bit positions, keep them under 8.</summary>
    public enum TutorialStep : byte
    {
        None = 0,
        MoveJumpCrouch = 1,
        PickupThrow = 2,
        InspectEquip = 3,
        StealthPass = 4,
        Secret = 5,
    }

    public enum PurchaseStatus : byte { Ok = 0, UnknownOffer = 1, AlreadyOwned = 2, Insufficient = 3, GrantFailed = 4, NotAllowed = 5 }

    public enum FailReason : byte { TeamDown = 0, VoluntaryReturn = 1, Debug = 2 }

    public enum VoteStatus : byte { Idle = 0, Pending = 1, Passed = 2, Rejected = 3 }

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
}
