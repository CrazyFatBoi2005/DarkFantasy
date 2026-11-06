using UHPA.Body;
namespace UHPA.Transitions
{
    public enum TransitionMode
    {
        Normal, Falling, WaitingRecovery, Recovering, Crawling, SafePose, Unsupported
    }
    public readonly struct HandReleaseRequest
    {
        public ulong ActionId
        {
            get;
        }
        public uint BodyRevision
        {
            get;
        }
        public HandMask Hands
        {
            get;
        }
        public HandReleaseRequest(ulong id, uint revision, HandMask hands)
        {
            ActionId = id;
            BodyRevision = revision;
            Hands = hands;
        }
    }
    public readonly struct HandReleaseAck
    {
        public ulong ActionId
        {
            get;
        }
        public uint BodyRevision
        {
            get;
        }
        public HandMask ReleasedHands
        {
            get;
        }
        public bool Success
        {
            get;
        }
        public HandReleaseAck(ulong id, uint revision, HandMask hands, bool success)
        {
            ActionId = id;
            BodyRevision = revision;
            ReleasedHands = hands;
            Success = success;
        }
    }
    public readonly struct TransitionEffects
    {
        public BodyState State
        {
            get;
        }
        public TransitionMode Mode
        {
            get;
        }
        public ulong ActionId
        {
            get;
        }
        public bool CancelIncompatibleAction
        {
            get;
        }
        public HandReleaseRequest? ReleaseHands
        {
            get;
        }
        public bool EnterPhysics
        {
            get;
        }
        public bool BeginRecovery
        {
            get;
        }
        public string Reason
        {
            get;
        }
        public TransitionEffects(BodyState state, TransitionMode mode, ulong id = 0, bool cancel = false, HandReleaseRequest? release = null, bool physics = false, bool recovery = false, string reason = null)
        {
            State = state;
            Mode = mode;
            ActionId = id;
            CancelIncompatibleAction = cancel;
            ReleaseHands = release;
            EnterPhysics = physics;
            BeginRecovery = recovery;
            Reason = reason;
        }
    }
}
