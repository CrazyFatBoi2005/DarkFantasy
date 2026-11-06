using UHPA.Baked;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Four-point sole envelope in world metres; callable inside Burst jobs.</summary>
    public static class FootClearance
    {
        public static float3 SoleOffset(in UHPALimbData limb, float fallbackLength, int point)
        {
            if (limb.SolePointsPresent != 0)
            {
                switch (point)
                {
                    case 0: return limb.SoleHeelOffsetInRoot;
                    case 1: return limb.SoleToeOffsetInRoot;
                    case 2: return limb.SoleInnerOffsetInRoot;
                    default: return limb.SoleOuterOffsetInRoot;
                }
            }
            // The same metric fallback as UHPABoneData, including the contact-to-ankle offset.
            float3 offset = point == 0 ? new float3(0,0,-.5f*fallbackLength)
                : point == 1 ? new float3(0,0,.5f*fallbackLength)
                : new float3((point == 2 ? 1 : -1)*.25f*fallbackLength,0,0);
            return limb.ContactReference - limb.EndReference + offset;
        }

        public static float MinimumHeight(float3 ankle, quaternion rotation, in UHPALimbData limb,
            float fallbackLength, float3 planePoint, float3 normal)
        {
            quaternion surface = math.mul(rotation, math.inverse(limb.EndRotationInRoot));
            float minimum = float.MaxValue;
            for (int point=0;point<4;point++)
                minimum = math.min(minimum, math.dot(ankle + math.mul(surface,
                    SoleOffset(limb,fallbackLength,point)) - planePoint, normal));
            return minimum;
        }

        public static float3 Lift(float3 ankle, quaternion rotation, in UHPALimbData limb,
            float fallbackLength, float3 planePoint, float3 normal, float clearance)
        {
            float depth = clearance - MinimumHeight(ankle,rotation,limb,fallbackLength,planePoint,normal);
            return ankle + normal * math.max(0f,depth);
        }
    }
}
