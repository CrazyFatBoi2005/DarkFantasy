using UHPA.Animation;
using UHPA.Baked;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Forearm-axis twist only (medial palm while walking). Does not change the hand target or either
    /// limb segment. <see cref="PalmDownInRoot"/> is the palm-down option for a hand on a surface.</summary>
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
            quaternion twisted = MedialInRoot(arm, elbowOffset, handOffset, carried, side, palmNormalLocal, out quaternion lower);
            // Digit geometry fixes the volar sign at bake time. Twist only around the
            // forearm here, preserving the imported wrist flexion and hand target.
            return math.mul(math.inverse(lower), twisted);
        }

        /// <summary>The same medial-palm hand orientation as <see cref="ToLowerRelative"/>, in the root frame.</summary>
        public static quaternion MedialInRoot(in UHPALimbData arm, float3 elbowOffset, float3 handOffset,
            quaternion carried, float side) => MedialInRoot(arm, elbowOffset, handOffset, carried, side, arm.PalmNormalLocal, out _);

        /// <summary>Palm-down option: the root-frame hand rotation whose palm faces against the surface normal
        /// (wrist bent as needed, as for a palm planted on a ledge or the floor).</summary>
        public static quaternion PalmDownInRoot(in UHPALimbData arm, float3 surfaceNormalInRoot)
        {
            float3 bindPalm = math.rotate(arm.EndRotationInRoot, arm.PalmNormalLocal);
            return math.mul(BurstTwoSegmentSolver.FromToRotation(bindPalm, -math.normalizesafe(surfaceNormalInRoot, new float3(0, 1, 0))),
                arm.EndRotationInRoot);
        }

        private static quaternion MedialInRoot(in UHPALimbData arm, float3 elbowOffset, float3 handOffset,
            quaternion carried, float side, float3 palmNormalLocal, out quaternion lower)
        {
            float3 axis = math.normalizesafe(math.rotate(carried,handOffset-elbowOffset),new float3(0,0,1));
            // Match the lower rotation the job solves from the carried bind pose. Returning
            // a lower-relative target keeps the twist independent of imported bone axes.
            quaternion incomingLower = math.mul(carried,arm.MiddleRotationInRoot);
            lower = math.mul(BurstTwoSegmentSolver.FromToRotation(
                math.rotate(incomingLower,arm.LowerAxisLocal),axis),incomingLower);
            quaternion hand = math.mul(lower,arm.EndRotationRelativeToMiddle);
            if (math.lengthsq(palmNormalLocal) < 1e-6f) return hand;
            float3 normal = math.rotate(hand,palmNormalLocal);
            normal = math.normalizesafe(normal-axis*math.dot(normal,axis));
            float3 medial = new float3(-side,0,0);
            float3 desired = math.normalizesafe(medial-axis*math.dot(medial,axis),normal);
            float angle = math.atan2(math.dot(axis,math.cross(normal,desired)),math.dot(normal,desired));
            return math.mul(quaternion.AxisAngle(axis,angle),hand);
        }
    }
}
