using UHPA.Animation;
using UHPA.Baked;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Forearm-axis twist only. Does not change the hand target or either limb segment.</summary>
    public static class PalmOrientation
    {
        public static quaternion ToLowerRelative(in UHPALimbData arm, float3 elbowOffset,
            float3 handOffset, quaternion carried, float side)
            => ToLowerRelative(arm,elbowOffset,handOffset,carried,side,arm.PalmNormalLocal);

        // A host can supply a calibrated palm normal when the imported rest pose is not palm-down.
        public static quaternion ToLowerRelative(in UHPALimbData arm, float3 elbowOffset,
            float3 handOffset, quaternion carried, float side, float3 palmNormalLocal)
        {
            if (math.lengthsq(palmNormalLocal) < 1e-6f)
                return arm.EndRotationRelativeToMiddle;
            float3 axis = math.normalizesafe(math.rotate(carried,handOffset-elbowOffset),new float3(0,0,1));
            // Match the lower rotation the job solves from the carried bind pose. Returning
            // a lower-relative target keeps the twist independent of imported bone axes.
            quaternion incomingLower = math.mul(carried,arm.MiddleRotationInRoot);
            quaternion lower = math.mul(BurstTwoSegmentSolver.FromToRotation(
                math.rotate(incomingLower,arm.LowerAxisLocal),axis),incomingLower);
            quaternion hand = math.mul(lower,arm.EndRotationRelativeToMiddle);
            float3 normal = math.rotate(hand,palmNormalLocal);
            normal = math.normalizesafe(normal-axis*math.dot(normal,axis));
            float3 medial = new float3(-side,0,0);
            float3 desired = math.normalizesafe(medial-axis*math.dot(medial,axis),normal);
            float angle = math.atan2(math.dot(axis,math.cross(normal,desired)),math.dot(normal,desired));
            quaternion twisted = math.mul(quaternion.AxisAngle(axis,angle),hand);
            // The baked thumb = side * cross(palm,forearm), hence a forward forearm and
            // medial palm imply thumb-up neutral during run without a second wrist rotation.
            return math.mul(math.inverse(lower),twisted);
        }
    }
}
