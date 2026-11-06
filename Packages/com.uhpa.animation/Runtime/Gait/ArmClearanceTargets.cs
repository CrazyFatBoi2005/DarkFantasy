using UHPA.Baked;
using Unity.Mathematics;

namespace UHPA.Gait
{
    public static class ArmClearanceTargets
    {
        // A 0.98 cap forced >= 23 deg of elbow flexion even at rest (cosine law); 0.995 keeps ~11 deg and the IK unclamped.
        public const float MaximumReachFraction = .995f;

        public const float ClearanceFraction = .07f;
        // Leave a small margin under 35 degrees for the evaluated IK/transform result.
        public const float MaxUpperArmDegrees = 34.5f;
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

        // Construct both anatomical segments before solving IK: shortening a shoulder-hand
        // ray loses the forward forearm direction, especially at the running elbow angle.
        public static void Resolve(in UHPALimbData arm, in UHPArmClearanceData profile,
            float side, float midline, float skeletonLateral, float swing, float elbowRadians,
            out float3 hand, out float3 elbow)
        {
            float pitch = math.radians(5f) + swing;
            float lateral = math.max(0f, skeletonLateral - side*(arm.UpperReference.x-midline));
            float initial = math.asin(math.clamp(lateral/arm.Reach, 0f, math.sin(math.radians(MaxUpperArmDegrees))));
            Candidate(arm,side,pitch,initial,elbowRadians,out hand,out elbow);
            if (!profile.IsCalibrated || Fits(arm,profile,side,midline,skeletonLateral,hand,elbow)) return;
            float cosine = math.cos(pitch);
            float maximum = cosine > 1e-7f
                ? math.acos(math.clamp(math.cos(math.radians(MaxUpperArmDegrees))/cosine,0f,1f)) : 0f;
            // A natural sagittal swing can exceed the idle limit; the silhouette then adds no abduction.
            float lo=initial, hi=math.max(initial,maximum);
            for(int i=0;i<18;i++)
            {
                float angle=(lo+hi)*.5f;
                Candidate(arm,side,pitch,angle,elbowRadians,out hand,out elbow);
                if(Fits(arm,profile,side,midline,skeletonLateral,hand,elbow)) hi=angle; else lo=angle;
            }
            Candidate(arm,side,pitch,hi,elbowRadians,out hand,out elbow);
        }

        private static void Candidate(in UHPALimbData arm, float side, float pitch,
            float abduction, float requestedElbow, out float3 hand, out float3 elbow)
        {
            float x=math.sin(abduction), sagittal=math.cos(abduction);
            float3 upper=new float3(side*x,-sagittal*math.cos(pitch),sagittal*math.sin(pitch));
            float a=arm.UpperLength,b=arm.LowerLength;
            float maximumDistance=MaximumReachFraction*arm.Reach;
            float maximumDot=(maximumDistance*maximumDistance-a*a-b*b)/(2f*a*b);
            // Rotation about root-right preserves lateral direction. Increase sagittal flexion
            // only when necessary for the reach reserve; never shorten either segment or clamp IK.
            float reserveElbow=math.acos(math.clamp((maximumDot-x*x)/math.max(1e-6f,sagittal*sagittal),-1f,1f));
            float flexion=math.max(requestedElbow,reserveElbow);
            float3 lower=math.mul(quaternion.RotateX(-flexion),upper);
            elbow=arm.UpperReference+a*upper;
            hand=elbow+b*lower;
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
