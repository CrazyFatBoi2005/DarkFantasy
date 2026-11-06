using System.Collections.Generic;
using System.Linq;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Capabilities;
using UHPA.Contacts;
using UHPA.Poses;
using UHPA.Diagnostics;
namespace UHPA.Recovery
{
    public static class RecoveryPlanner
    {
        public static bool TryPlan(RigBinding rig, in BodyState state, BodyPose physicalPose, in RecoveryContext context, out RecoveryPlan plan)
        {
            plan = null;
            if (rig == null || physicalPose == null || context == null || !context.SpaceClear || !context.GameAllowed || context.Supports == null)
                return false;
            var capabilities = CapabilityResolver.Evaluate(rig, state);
            if (capabilities.Motion != BodyMotion.Crawl || capabilities.SupportBlocked)
                return false;
            var required = new List<BoneRole>();
            if ((capabilities.RequiredHands & HandMask.Left) != 0)
                required.Add(BoneRole.LeftHand);
            if ((capabilities.RequiredHands & HandMask.Right) != 0)
                required.Add(BoneRole.RightHand);
            if ((state.Available & LimbAvailability.LeftLeg) != 0)
                required.Add(BoneRole.LeftFoot);
            if ((state.Available & LimbAvailability.RightLeg) != 0)
                required.Add(BoneRole.RightFoot);
            var supports = new List<SupportContact>();
            foreach (var role in required)
            {
                var contact = context.Supports.FirstOrDefault(c => c != null && c.Role == role && c.Valid);
                if (contact == null)
                    return false;
                supports.Add(contact);
            }
            var target = LowPoseSolver.BuildTarget(rig, state, supports, context.GroundPose, out float error);
            var quality = context.FrozenQuality ?? (context.Limits != null ? context.Limits.Capture() : RigQualitySnapshot.Default);
            if (error > quality.RelativeContactError)
                return false;
            plan = new RecoveryPlan(state, physicalPose, target, supports, context.Duration, rig.Height, error, quality);
            return true;
        }
    }
}
