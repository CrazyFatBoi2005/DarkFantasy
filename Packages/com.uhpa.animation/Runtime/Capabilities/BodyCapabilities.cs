using UHPA.Body;
namespace UHPA.Capabilities
{
    public enum BodyMotion
    {
        Walk, Crawl, SafePose, Unsupported
    }
    public readonly struct BodyCapabilities
    {
        public BodyMotion Motion
        {
            get;
        }
        public HandMask RequiredHands
        {
            get;
        }
        public bool SupportBlocked
        {
            get;
        }
        public string Reason
        {
            get;
        }
        public BodyCapabilities(BodyMotion motion, HandMask required, bool blocked, string reason)
        {
            Motion = motion;
            RequiredHands = required;
            SupportBlocked = blocked;
            Reason = reason;
        }
    }
}
