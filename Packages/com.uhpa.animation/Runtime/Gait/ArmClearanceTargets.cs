using UHPA.Baked;
using Unity.Mathematics;

namespace UHPA.Gait
{
    public static class ArmClearanceTargets
    {
        public const float ClearanceFraction = .07f;
        public static float RequiredLateral(in UHPArmClearanceData profile, float3 point,
            float reach, float skeletonLateral)
        {
            float3 band = profile.Sample(point.y);
            float outside = math.max(0f, math.max(point.z - band.y, band.z - point.z));
            float relax = math.smoothstep(0f, .15f * reach, outside);
            float clearance = ClearanceFraction * reach;
            float blended = math.lerp(math.max(skeletonLateral, band.x + clearance), skeletonLateral, relax);
            // Round the silhouette's front/back corner without spending the physical clearance radius.
            if (outside < clearance)
                blended = math.max(blended, band.x + math.sqrt(math.max(0f, clearance*clearance-outside*outside)));
            return blended;
        }

        // Rotate an anatomical hanging reach outward; never lengthen it or clamp the IK result.
        public static void Resolve(in UHPALimbData arm, in UHPArmClearanceData profile,
            float side, float midline, float3 original, out float3 hand, out float3 elbow)
        {
            float3 delta = original - arm.UpperReference;
            float distance = math.min(math.length(delta), .98f * arm.Reach);
            float initial = math.asin(math.clamp(side * delta.x / distance, 0f, 1f));
            float3 sagittal = math.normalizesafe(new float3(0, delta.y, delta.z), new float3(0,-1,0));
            float skeleton = side * (original.x - midline);
            Candidate(arm, side, distance, sagittal, initial, out hand, out elbow);
            if (Fits(arm, profile, side, midline, skeleton, hand, elbow)) return;
            float projection = (distance*distance + arm.UpperLength*arm.UpperLength
                - arm.LowerLength*arm.LowerLength)/(2f*distance);
            float altitude = math.sqrt(math.max(0f, arm.UpperLength*arm.UpperLength-projection*projection));
            // Stop at maximum elbow abduction; beyond it the elbow would move inward again.
            float lo = initial, hi = math.max(initial, math.atan2(projection, altitude));
            // Fixed iteration count bounds the cost in jobs. The bracket changes continuously with swing.
            for (int i=0;i<18;i++)
            {
                float angle = (lo+hi)*.5f;
                Candidate(arm,side,distance,sagittal,angle,out hand,out elbow);
                if (Fits(arm,profile,side,midline,skeleton,hand,elbow)) hi=angle; else lo=angle;
            }
            Candidate(arm,side,distance,sagittal,hi,out hand,out elbow);
        }
        private static void Candidate(in UHPALimbData arm, float side, float distance,
            float3 sagittal, float angle, out float3 hand, out float3 elbow)
        {
            float3 direction = new float3(side * math.sin(angle),0,0) + sagittal * math.cos(angle);
            hand = arm.UpperReference + direction * distance;
            float3 hint = new float3(side,0,0);
            float3 bend = math.normalizesafe(hint - direction * math.dot(hint,direction), new float3(0,0,-1));
            float a=arm.UpperLength, b=arm.LowerLength;
            float projection=(distance*distance+a*a-b*b)/(2f*distance);
            elbow=arm.UpperReference+direction*projection+bend*math.sqrt(math.max(0,a*a-projection*projection));
        }
        private static bool Fits(in UHPALimbData arm, in UHPArmClearanceData profile,
            float side, float midline, float skeleton, float3 hand, float3 elbow)
        {
            // Checking the forearm interior also catches a wide band between its endpoints.
            for(int i=0;i<=8;i++)
            {
                float3 p=math.lerp(elbow,hand,i/8f);
                if(side*(p.x-midline) < RequiredLateral(profile,p,arm.Reach,skeleton)) return false;
            }
            return true;
        }
    }
}
