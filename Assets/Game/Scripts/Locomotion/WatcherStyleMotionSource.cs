using UHPA.Animation;
using UHPA.Baked;
using UHPA.Gait;
using Unity.Mathematics;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    public sealed class WatcherStyleMotionSource : IUHPAMotionSource
    {
        private readonly UHPAGaitMotionSource gait;
        private readonly UHPABodyData body;
        private WatcherGaitStyle style;
        private UHPAGaitSettings settings;
        private float motionWeight, pelvisHeight, pelvisVelocity;
        private bool pelvisSeeded;
        private UHPAGaitInput input;
        public WatcherGroundProbe GroundProbe { get; set; }
        public float Phase => gait.State.Phase;
        public UHPAGaitOutput GaitOutput => gait.Output;
        public WatcherStyleMotionSource(UHPARigData rig, WatcherGaitStyle value)
        {
            body=rig.Body;
            style=WatcherGaitStyle.Sanitize(value);
            settings=style.ToSettings();
            gait=new UHPAGaitMotionSource(rig,settings);
        }
        public void SetStyle(WatcherGaitStyle value)
        {
            style=WatcherGaitStyle.Sanitize(value);
            settings=style.ToSettings();
            gait.SetSettings(settings);
        }
        public void SetInput(in UHPAGaitInput value)
        {
            input=value;
            if(GroundProbe!=null)
            {
                var state=gait.State;
                float3 left=gait.Output.LeftFoot.Weight>0
                    ? (state.LeftFoot.Planted!=0?state.LeftFoot.ContactPosition:state.LeftFoot.LandingTarget)
                    : input.RootPosition+math.rotate(input.RootRotation,body.LeftLeg.ContactReference);
                float3 right=gait.Output.RightFoot.Weight>0
                    ? (state.RightFoot.Planted!=0?state.RightFoot.ContactPosition:state.RightFoot.LandingTarget)
                    : input.RootPosition+math.rotate(input.RootRotation,body.RightLeg.ContactReference);
                input.LeftGroundHit=GroundProbe.Sample((Vector3)left);
                input.RightGroundHit=GroundProbe.Sample((Vector3)right);
            }
            gait.SetInput(input);
        }

        // Positive means right foot leads: the left arm must swing forward with it.
        public static float CounterSwing(float leftForward,float rightForward,float stanceSpan)
            => math.clamp((rightForward-leftForward)/math.max(.025f,stanceSpan),-1f,1f);

        public void Fill(ref UHPAPoseInput pose,float dt)
        {
            gait.Fill(ref pose,dt);
            motionWeight=Mathf.Lerp(motionWeight,math.saturate(math.length(input.ActualVelocity)/.8f),1-Mathf.Exp(-Mathf.Max(0,dt)/.15f));
            GroundProbe?.Conform(ref pose.LeftLeg,body.LeftLeg,input,gait.Output.LeftFoot.Planted!=0);
            GroundProbe?.Conform(ref pose.RightLeg,body.RightLeg,input,gait.Output.RightFoot.Planted!=0);
            RaiseOntoSupport(ref pose,dt);
            pose.ChestRotation=math.mul(pose.ChestRotation,quaternion.RotateZ(math.radians(style.shoulderTilt)));

            var inverse=math.inverse(input.RootRotation);
            float left=math.mul(inverse,gait.Output.LeftFoot.ContactPosition-input.RootPosition).z;
            float right=math.mul(inverse,gait.Output.RightFoot.ContactPosition-input.RootPosition).z;
            float wave=CounterSwing(left,right,gait.State.Stride*gait.State.DutyFactor);
            float amplitude=math.radians(gait.State.Mode==UHPAGaitMode.Run?settings.RunArmDegrees:settings.WalkArmDegrees)*motionWeight;
            float elbow=math.radians(gait.State.Mode==UHPAGaitMode.Run?settings.RunElbowDegrees:settings.WalkElbowDegrees);
            // Both hands follow the same actual foot separation. Asymmetry changes amplitude only.
            var carried=math.mul(math.mul(pose.SpineRotation,pose.ChestRotation),pose.PelvisRotation);
            pose.LeftArm=Hand(body.LeftArm,body.LeftLeg,body.LeftArmClearance,-1,
                amplitude*wave*(1+style.asymmetry),elbow,carried);
            pose.RightArm=Hand(body.RightArm,body.RightLeg,body.RightArmClearance,1,
                -amplitude*wave*(1-style.asymmetry),elbow,carried);
        }

        private void RaiseOntoSupport(ref UHPAPoseInput pose,float dt)
        {
            float ceiling=math.min(SupportCeiling(body.LeftLeg,pose.LeftLeg.Position,pose),
                SupportCeiling(body.RightLeg,pose.RightLeg.Position,pose));
            if(!math.isfinite(ceiling)) {pelvisSeeded=false;return;}
            // Keep a small extension reserve. The old base could only LOWER the pelvis
            // from an already crouched reference, so the support knee never straightened.
            float amplitude=(gait.State.Mode==UHPAGaitMode.Run?settings.RunBobFraction:settings.WalkBobFraction)*body.MinimumLegReach*motionWeight;
            // Keep the authored bob continuous across touchdown; no single/double-support jump.
            float bob=amplitude*.075f*(1+math.cos(4*math.PI*gait.State.Phase));
            float desired=ceiling-bob;
            if(!pelvisSeeded) {pelvisHeight=desired;pelvisVelocity=0;pelvisSeeded=true;}
            else if(dt>0) pelvisHeight=Mathf.SmoothDamp(pelvisHeight,desired,ref pelvisVelocity,.12f,Mathf.Infinity,dt);
            // Never smooth above the reachable support ceiling.
            pelvisHeight=math.min(pelvisHeight,ceiling);
            pose.PelvisOffset.y=pelvisHeight;
        }

        private float SupportCeiling(in UHPALimbData leg,float3 ankle,in UHPAPoseInput pose)
        {
            float3 hip=body.HipsReference+math.rotate(pose.PelvisRotation,leg.UpperReference-body.HipsReference);
            float3 delta=hip+new float3(pose.PelvisOffset.x,0,pose.PelvisOffset.z)-ankle;
            float reach=leg.Reach*.997f;
            return ankle.y+math.sqrt(math.max(0,reach*reach-math.lengthsq(delta.xz)))-hip.y;
        }

        private UHPALimbTarget Hand(in UHPALimbData arm,in UHPALimbData leg,
            in UHPArmClearanceData clearance,float side,float angle,float elbow,quaternion carried)
        {
            float midline=(body.LeftArm.UpperReference.x+body.RightArm.UpperReference.x)*.5f;
            float lateral=side*(side*math.max(math.abs(arm.UpperReference.x),math.abs(leg.UpperReference.x))-midline)+.06f*arm.Reach;
            ArmClearanceTargets.Resolve(arm,clearance,side,midline,lateral,angle,elbow,out var hand,out var bend);
            return new UHPALimbTarget {
                Position=math.rotate(carried,hand-arm.UpperReference),PositionRelativeToUpper=1,
                BendHint=math.rotate(carried,bend-arm.UpperReference),
                Rotation=PalmOrientation.ToLowerRelative(arm,bend-arm.UpperReference,hand-arm.UpperReference,carried,side),
                RotationRelativeToLower=1,Weight=1 };
        }
    }
}
