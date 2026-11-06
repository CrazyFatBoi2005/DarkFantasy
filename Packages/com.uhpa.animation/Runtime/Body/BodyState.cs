namespace UHPA.Body
{
    public readonly struct BodyState
    {
        public LimbAvailability Available
        {
            get;
        }
        public HandMask OccupiedHands
        {
            get;
        }
        public uint Revision
        {
            get;
        }
        public BodyState(LimbAvailability limbs, HandMask occupied, uint revision)
        {
            Available = limbs & LimbAvailability.All;
            OccupiedHands = occupied & HandMask.Both;
            Revision = revision;
        }
    }
}
