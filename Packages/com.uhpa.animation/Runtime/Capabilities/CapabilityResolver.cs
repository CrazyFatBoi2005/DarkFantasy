using UHPA.Anatomy;
using UHPA.Body;
namespace UHPA.Capabilities
{
    public static class CapabilityResolver
    {
        public static BodyCapabilities Evaluate(RigBinding rig, in BodyState state)
        {
            if (rig == null)
                return new BodyCapabilities(BodyMotion.Unsupported, HandMask.None, true, "A calibrated rig binding is required.");
            return Evaluate(state);
        }
        public static BodyCapabilities Evaluate(in BodyState state)
        {
            var limbs = state.Available;
            bool leftLeg = (limbs & LimbAvailability.LeftLeg) != 0, rightLeg = (limbs & LimbAvailability.RightLeg) != 0;
            HandMask hands = HandMask.None;
            if ((limbs & LimbAvailability.LeftArm) != 0)
                hands |= HandMask.Left;
            if ((limbs & LimbAvailability.RightArm) != 0)
                hands |= HandMask.Right;
            if (limbs == LimbAvailability.None)
                return new BodyCapabilities(BodyMotion.Unsupported, HandMask.None, true, "No limbs is outside the supported game body states.");
            if (leftLeg && rightLeg)
                return new BodyCapabilities(BodyMotion.Walk, HandMask.None, false, "Both legs available; arm damage does not require a crawl support.");
            if (hands != HandMask.None && (leftLeg || rightLeg || hands == HandMask.Both))
                return new BodyCapabilities(BodyMotion.Crawl, hands, (hands & state.OccupiedHands) != 0, "Low locomotion requires available hands; actual support and recovery must be validated.");
            return new BodyCapabilities(BodyMotion.SafePose, hands, true, "Locomotion for this combination has not been validated; remain in a supported low pose.");
        }
    }
}
