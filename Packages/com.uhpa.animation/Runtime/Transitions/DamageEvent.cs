using UHPA.Body;
namespace UHPA.Transitions
{
    public readonly struct DamageEvent
    {
        public ulong EventId
        {
            get;
        }
        public uint Revision
        {
            get;
        }
        public LimbAvailability LostLimbs
        {
            get;
        }
        public DamageEvent(ulong id, uint revision, LimbAvailability lost)
        {
            EventId = id;
            Revision = revision;
            LostLimbs = lost;
        }
    }
}
