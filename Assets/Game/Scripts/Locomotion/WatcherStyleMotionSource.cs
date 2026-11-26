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
        private bool pelvisSeeded, kneesSeeded;
        private float leftFlexion,rightFlexion,kneeHistorySeconds;
        private UHPAGaitInput input;
        public WatcherGroundProbe GroundProbe { get; set; }
        public float Phase => gait.State.Phase;
        public UHPAGaitOutput GaitOutput => gait.Output;
        public ref readonly UHPAGaitState GaitState => ref gait.State;
        /// <summary>The plan of the current or last mantle; the host passes it back to the terrain probes.</summary>
        public ref readonly UHPAMantlePlan MantlePlan => ref gait.MantlePlan;
        public UHPAGaitSettings Settings => settings;
        public UHPABodyData Body => body;
        // Last standing pose (styled) and the plain gait pose of the same frame: while the crawl blends in, the
        // difference is faded out instead of the style layer switching off in one frame.
        private UHPAPoseInput standingStyled, standingPlain;
        private bool hasStanding;
        // Mantle, vault and jump pose the whole body; the standing style (support raise, foot conform, arm swing) would
        // fight them. Its contribution is faded out and back in, the way the crawl does it.
        private float traversalHold;
        private PoseClock poseClock;
        private int sampledFps;
        private float poseTime;
        private UHPAPoseInput sampledPose;
        private bool sampleNow;
        public int PoseFps { get; set; }
        public bool CrouchRequested { get; set; }
        public float CrouchWeight { get; private set; }
        internal const float CrouchLowering = .54f;
        internal const float CrouchTorsoPitch = 36f;
        private const float CrouchHipSetback = .10f;
        internal const float CrouchBlendSeconds = .24f;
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
            var carried = value.HasSupportTransport != 0 ? value.SupportDeltaPosition : float3.zero;
            if(pelvisSeeded) pelvisHeight += carried.y;
            if(pelvisSeeded && math.distance(value.RootPosition,input.RootPosition+carried)>1f)
            {pelvisSeeded=false;kneesSeeded=false;kneeHistorySeconds=0;}
            sampleNow |= math.distancesq(value.RootPosition,input.RootPosition+carried)>1f
                || value.LeftHandHeld!=input.LeftHandHeld || value.RightHandHeld!=input.RightHandHeld
                || value.LeftLegMissing!=input.LeftLegMissing || value.RightLegMissing!=input.RightLegMissing;
            input=value;
            if (value.HasSupportTransport != 0) GroundProbe?.TranslateCache(carried);
            // A terrain batch already supplied every contact (feet, soles, palms, knees); only a host without one
            // falls back to the two per-foot rays.
            if(GroundProbe!=null && input.HasTerrainProbeSample==0)
            {
                var state=gait.State;
                float3 left=gait.Output.LeftFoot.Weight>0
                    ? (state.LeftFoot.Planted!=0?state.LeftFoot.ContactPosition:state.LeftFoot.LandingTarget)+carried
                    : input.RootPosition+math.rotate(input.RootRotation,body.LeftLeg.ContactReference);
                float3 right=gait.Output.RightFoot.Weight>0
                    ? (state.RightFoot.Planted!=0?state.RightFoot.ContactPosition:state.RightFoot.LandingTarget)+carried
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
            Solve(ref pose,dt);
            if(PoseFps<=0) { poseClock=null; return; }
            if(poseClock==null || sampledFps!=PoseFps)
            {
                sampledFps=PoseFps;
                poseClock=new PoseClock(sampledFps);
                sampleNow=true;
            }
            poseTime+=math.max(0,dt);
            if(poseClock.Tick(poseTime,sampleNow)) sampledPose=pose;
            sampleNow=false;
            // Only the local pose is held: the capsule, camera and model root keep moving every frame.
            sampledPose.RootPosition=pose.RootPosition;
            sampledPose.RootRotation=pose.RootRotation;
            pose=sampledPose;
        }

        private void Solve(ref UHPAPoseInput pose,float dt)
        {
            gait.Fill(ref pose,dt);
            float crawl=gait.Output.CrawlBlend;
            bool traversing=gait.Output.Mantle.Blend>0f||gait.Output.Vault.Blend>0f||gait.State.Jump.Phase!=UHPAJumpPhase.None;
            traversalHold=Mathf.MoveTowards(traversalHold,traversing?1f:0f,Mathf.Max(0,dt)/(traversing?.1f:.3f));
            crawl=Mathf.Max(crawl,traversalHold);
            CrouchWeight = Mathf.MoveTowards(CrouchWeight, CrouchRequested && crawl <= 0f ? 1f : 0f,
                Mathf.Max(0f, dt) / CrouchBlendSeconds);
            if(crawl>0f)
            {
                // Crawl belongs to the package: its pelvis, legs and palms come from UHPA contacts. The standing
                // style (support raise, foot conform, arm swing) would fight them, so it is only faded out.
                pelvisSeeded=false;kneesSeeded=false;kneeHistorySeconds=0;
                FadeStandingStyle(ref pose,crawl);
                return;
            }
            var plain=pose;
            motionWeight=Mathf.Lerp(motionWeight,math.saturate(math.length(input.ActualVelocity)/.8f),1-Mathf.Exp(-Mathf.Max(0,dt)/.15f));
            GroundProbe?.Conform(ref pose.LeftLeg,body.LeftLeg,input,gait.Output.LeftFoot.Planted!=0,dt);
            GroundProbe?.Conform(ref pose.RightLeg,body.RightLeg,input,gait.Output.RightFoot.Planted!=0,dt);
            RaiseOntoSupport(ref pose,dt);
            if (CrouchWeight > 0f) ApplyCrouch(ref pose);
            if(kneesSeeded && dt>0)
            {
                SoftenSwing(ref pose.LeftLeg,body.LeftLeg,pose,gait.State.LeftFoot,leftFlexion,kneeHistorySeconds+dt);
                SoftenSwing(ref pose.RightLeg,body.RightLeg,pose,gait.State.RightFoot,rightFlexion,kneeHistorySeconds+dt);
            }
            RememberKnees(pose,dt);
            pose.ChestRotation=math.mul(pose.ChestRotation,quaternion.RotateZ(math.radians(style.shoulderTilt)));

            var inverse=math.inverse(input.RootRotation);
            float left=math.mul(inverse,gait.Output.LeftFoot.ContactPosition-input.RootPosition).z;
            float right=math.mul(inverse,gait.Output.RightFoot.ContactPosition-input.RootPosition).z;
            float wave=CounterSwing(left,right,gait.State.Stride*gait.State.DutyFactor);
            float amplitude=math.radians(gait.State.Mode==UHPAGaitMode.Run?settings.RunArmDegrees:settings.WalkArmDegrees)*motionWeight;
            float elbow=math.radians(gait.State.Mode==UHPAGaitMode.Run?settings.RunElbowDegrees:settings.WalkElbowDegrees);
            amplitude = math.lerp(amplitude, math.radians(35f) * motionWeight, CrouchWeight);
            elbow = math.lerp(elbow, math.radians(54f), CrouchWeight);
            // Both hands follow the same actual foot separation. Asymmetry changes amplitude only.
            var carried=math.mul(math.mul(pose.SpineRotation,pose.ChestRotation),pose.PelvisRotation);
            pose.LeftArm=Hand(body.LeftArm,body.LeftLeg,body.LeftArmClearance,-1,
                amplitude*wave*(1+style.asymmetry),elbow,carried);
            pose.RightArm=Hand(body.RightArm,body.RightLeg,body.RightArmClearance,1,
                -amplitude*wave*(1-style.asymmetry),elbow,carried);
            // Preserve UHPA hand ownership masks: later carry/throw layers solve the actual grip.
            if(input.LeftHandHeld!=0)pose.LeftArm.Weight=0;
            if(input.RightHandHeld!=0)pose.RightArm.Weight=0;
            standingPlain=plain;standingStyled=pose;hasStanding=true;
        }

        private void ApplyCrouch(ref UHPAPoseInput pose)
        {
            float weight = math.smoothstep(0f, 1f, CrouchWeight);
            float reach = body.MinimumLegReach;
            // Keep the gait's planted ankle targets. Moving the pelvis before IK makes the knees take the weight.
            float ankle = math.max(pose.LeftLeg.Position.y, pose.RightLeg.Position.y);
            float lowest = ankle + .16f * reach - body.HipsReference.y;
            float lowered = math.min(pose.PelvisOffset.y, math.max(lowest, pose.PelvisOffset.y - CrouchLowering * reach));
            pose.PelvisOffset.y = math.lerp(pose.PelvisOffset.y, lowered, weight);
            pose.PelvisOffset.z -= weight * CrouchHipSetback * reach;

            float halfPitch = .5f * math.radians(CrouchTorsoPitch) * weight;
            pose.SpineRotation = math.mul(quaternion.RotateX(halfPitch), pose.SpineRotation);
            pose.ChestRotation = math.mul(quaternion.RotateX(halfPitch), pose.ChestRotation);
            pose.HeadRotation = math.mul(quaternion.RotateX(-2f * halfPitch), pose.HeadRotation);
        }

        private void FadeStandingStyle(ref UHPAPoseInput pose,float crawl)
        {
            if(hasStanding)
            {
                float keep=1-crawl;
                pose.PelvisOffset+=(standingStyled.PelvisOffset-standingPlain.PelvisOffset)*keep;
                pose.LeftLeg.Position+=(standingStyled.LeftLeg.Position-standingPlain.LeftLeg.Position)*keep;
                pose.RightLeg.Position+=(standingStyled.RightLeg.Position-standingPlain.RightLeg.Position)*keep;
                // The walking arm target is relative to the shoulder in both poses; the crawl palm blends from it.
                pose.LeftArm.Position+=(standingStyled.LeftArm.Position-standingPlain.LeftArm.Position)*keep;
                pose.RightArm.Position+=(standingStyled.RightArm.Position-standingPlain.RightArm.Position)*keep;
            }
            // A held hand stays with the carry layer, as while walking.
            if(input.LeftHandHeld!=0)pose.LeftArm.Weight=0;
            if(input.RightHandHeld!=0)pose.RightArm.Weight=0;
        }

        public static float KneeFlexion(in UHPALimbData leg,float distance)
        {
            float a=math.distance(leg.UpperReference,leg.MiddleReference);
            float b=math.distance(leg.MiddleReference,leg.EndReference);
            return math.degrees(math.acos(math.clamp((distance*distance-a*a-b*b)/(2*a*b),-1,1)));
        }

        private float3 Hip(in UHPALimbData leg,in UHPAPoseInput pose)
            => body.HipsReference+math.rotate(pose.PelvisRotation,leg.UpperReference-body.HipsReference);

        private void SoftenSwing(ref UHPALimbTarget foot,in UHPALimbData leg,in UHPAPoseInput pose,
            in UHPAFootGaitState state,float previousFlexion,float dt)
        {
            if(state.Planted!=0)return;
            float3 hip=Hip(leg,pose)+pose.PelvisOffset;
            float3 delta=foot.Position-hip;float distance=math.length(delta);
            float minimum=KneeFlexion(leg,leg.Reach*.99f);
            float angle=ExtensionFloor(previousFlexion,minimum,style.kneeExtensionSpeed,dt);
            float reach=math.sqrt(math.max(0,leg.UpperLength*leg.UpperLength+leg.LowerLength*leg.LowerLength
                +2*leg.UpperLength*leg.LowerLength*math.cos(math.radians(angle))));
            // Correct only the airborne leg. Release smoothly into the planned landing;
            // two knee rate constraints must never push the shared pelvis down cumulatively.
            float release=1-math.smoothstep(.7f,1f,state.SwingProgress);
            float correction=math.min(.08f*leg.Reach,math.max(0,distance-reach))*release;
            foot.Position-=math.normalizesafe(delta)*correction;
        }

        private void RememberKnees(in UHPAPoseInput pose,float dt)
        {
            kneeHistorySeconds+=math.max(0,dt);
            // Re-solving acos every tiny render frame ratchets its rounding error into hip height.
            if(kneesSeeded && kneeHistorySeconds<1f/120)return;
            kneeHistorySeconds=0;
            leftFlexion=KneeFlexion(body.LeftLeg,math.distance(Hip(body.LeftLeg,pose)+pose.PelvisOffset,pose.LeftLeg.Position));
            rightFlexion=KneeFlexion(body.RightLeg,math.distance(Hip(body.RightLeg,pose)+pose.PelvisOffset,pose.RightLeg.Position));
            kneesSeeded=true;
        }

        public static float ExtensionFloor(float previous,float minimum,float speed,float dt)
        {
            float eased=minimum+math.max(0,previous-minimum)*math.exp(-math.max(0,dt)/.06f);
            return math.max(eased,previous-speed*math.max(0,dt));
        }

        public static float SmoothSupportCeiling(float left,float right,float distance)
        {
            float width=math.max(.0001f,distance);
            return math.min(left,right)-width*math.log(1+math.exp(-math.abs(left-right)/width));
        }

        private void RaiseOntoSupport(ref UHPAPoseInput pose,float dt)
        {
            float left=SupportCeiling(body.LeftLeg,pose.LeftLeg.Position,pose);
            float right=SupportCeiling(body.RightLeg,pose.RightLeg.Position,pose);
            if(!math.isfinite(math.min(left,right))) {pelvisSeeded=false;return;}
            // A foot too far behind can miss its reach budget altogether. Let IK limit that
            // leg instead of lowering the entire upright body to reach a stale target.
            float lowest=-body.MinimumLegReach*.22f;
            left=math.max(left,lowest);
            right=math.max(right,lowest);
            float ceiling=math.min(left,right);
            // Keep a small extension reserve. The old base could only LOWER the pelvis
            // from an already crouched reference, so the support knee never straightened.
            float amplitude=(gait.State.Mode==UHPAGaitMode.Run?settings.RunBobFraction:settings.WalkBobFraction)*body.MinimumLegReach*motionWeight;
            // Keep the authored bob continuous across touchdown; no single/double-support jump.
            float bob=amplitude*.075f*(1+math.cos(4*math.PI*gait.State.Phase));
            float relative=math.max(lowest,SmoothSupportCeiling(left,right,.015f)-bob);
            // Smooth world-space stair motion, then keep the standing pose within reach of the live root.
            float desired=relative+input.RootPosition.y;
            if(!pelvisSeeded) {pelvisHeight=desired;pelvisVelocity=0;pelvisSeeded=true;}
            else if(dt>0) pelvisHeight=Mathf.SmoothDamp(pelvisHeight,desired,ref pelvisVelocity,.12f,Mathf.Infinity,dt);
            pelvisHeight=math.clamp(pelvisHeight,input.RootPosition.y+lowest,input.RootPosition.y+ceiling);
            pose.PelvisOffset.y=pelvisHeight-input.RootPosition.y;
        }

        private float SupportCeiling(in UHPALimbData leg,float3 ankle,in UHPAPoseInput pose)
        {
            float3 hip=body.HipsReference+math.rotate(pose.PelvisRotation,leg.UpperReference-body.HipsReference);
            float3 delta=hip+new float3(pose.PelvisOffset.x,0,pose.PelvisOffset.z)-ankle;
            float reach=leg.Reach*.99f;
            return ankle.y+math.sqrt(math.max(0,reach*reach-math.lengthsq(delta.xz)))-hip.y;
        }

        private UHPALimbTarget Hand(in UHPALimbData arm,in UHPALimbData leg,
            in UHPArmClearanceData clearance,float side,float angle,float elbow,quaternion carried)
        {
            float midline=(body.LeftArm.UpperReference.x+body.RightArm.UpperReference.x)*.5f;
            float lateral=side*(side*math.max(math.abs(arm.UpperReference.x),math.abs(leg.UpperReference.x))-midline)+.06f*arm.Reach;
            ArmClearanceTargets.Resolve(arm,clearance,side,midline,lateral,angle,elbow,out var hand,out var bend);
            // Watcher binds with palms facing medially; the generic palm-down inference is wrong for this model.
            return new UHPALimbTarget {
                Position=math.rotate(carried,hand-arm.UpperReference),PositionRelativeToUpper=1,
                BendHint=math.rotate(carried,bend-arm.UpperReference),
                Rotation=PalmOrientation.ToLowerRelative(arm,bend-arm.UpperReference,hand-arm.UpperReference,carried,side,
                    math.rotate(math.inverse(arm.EndRotationInRoot),new float3(-side,0,0))),
                RotationRelativeToLower=1,Weight=1 };
        }
    }
}
