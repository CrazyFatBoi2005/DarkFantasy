using System;
using System.Linq;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Diagnostics;
using UHPA.Contacts;
using UHPA.Solvers;
using UnityEngine;
namespace UHPA.Locomotion
{
    public readonly struct LocomotionResult
    {
        public bool Failed { get; }
        public string Reason { get; }
        public float MaxSegmentError { get; }
        public float MaxContactError { get; }
        public float MaxSupportPenetration { get; }
        internal LocomotionResult(string reason, float segment=0, float contact=0, float penetration=0)
        { Failed=reason!=null; Reason=reason; MaxSegmentError=segment; MaxContactError=contact; MaxSupportPenetration=penetration; }
    }
    /// <summary>One healthy skeleton writer. Its host owns displacement, gravity and input; this driver owns only mapped bones.</summary>
    public sealed class HumanoidLocomotionDriver : IDisposable
    {
        private readonly RigBinding rig;
        private readonly GaitSettings settings;
        private readonly RigQualitySnapshot quality;
        private readonly FootStepPlanner planner;
        private readonly FootSupportEnvelope leftEnvelope,rightEnvelope;
        private readonly BoneDefinition[] definitions;
        private readonly Transform[] bones;
        private readonly Vector3[] originalPositions, rollbackPositions;
        private readonly Quaternion[] originalRotations, rollbackRotations;
        private Vector3 smoothVelocity;
        private float previousPelvisDrop;
        private readonly bool independentSurfaces;
        private bool hasSupportedPose;
        private Vector3 previousHip;
        private bool disposed;
        public HumanoidMeasurements Measurements { get; }
        public int TotalSteps => planner.TotalSteps;
        public FootPlantState LeftFoot => planner.Left;
        public FootPlantState RightFoot => planner.Right;
        public HumanoidLocomotionDriver(RigBinding binding, GaitSettings tuning, in HumanoidMotionInput initial, RigQualitySnapshot? limits=null,ISupportQuery supportQuery=null,SupportMotionLimits? supportLimits=null,SurfaceContactPolicy? contactPolicy=null)
        {
            rig=binding??throw new ArgumentNullException(nameof(binding)); settings=tuning;quality=limits??RigQualitySnapshot.Default;
            var surface=contactPolicy??SurfaceContactPolicy.Flat;if(!surface.IsValid)throw new ArgumentException("Capture a valid surface contact policy.");independentSurfaces=surface.AllowsIndependentPlanes;
            foreach(var skin in rig.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if(skin.sharedMesh==null)continue;
                if(!skin.sharedMesh.isReadable)throw new NotSupportedException("Healthy gait needs readable sole geometry or a cached support envelope. Mesh: "+skin.sharedMesh.name+". The source importer was not changed.");
                // Unity owns this NativeArray; the caller must not dispose it.
                var counts=skin.sharedMesh.GetBonesPerVertex();
                for(int i=0;i<counts.Length;i++)if(counts[i]>4)throw new NotSupportedException("This support-envelope version supports at most four influences per vertex. Mesh: "+skin.sharedMesh.name+". Source weights were not changed.");
            }
            if (rig.Root==rig[BoneRole.Hips]) throw new ArgumentException("The visual container must be separate from the pelvis.");
            definitions=rig.Definition.Bones.OrderBy(b=>b.Path.Count(c=>c=='/')).Select(b=>b.Copy()).ToArray();
            bones=definitions.Select(b=>rig[b.Role]).ToArray();
            originalPositions=bones.Select(b=>b.localPosition).ToArray(); originalRotations=bones.Select(b=>b.localRotation).ToArray();
            rollbackPositions=new Vector3[bones.Length]; rollbackRotations=new Quaternion[bones.Length];
            try
            {
                Reset(HandMask.None);
                Measurements=HumanoidMeasurements.Capture(new RigBinding(rig.Root,rig.Definition,rig.Bones.ToDictionary(p=>p.Key,p=>p.Value)));
                planner=new FootStepPlanner(Measurements,settings,initial,supportQuery,supportQuery==null?null:(SupportMotionLimits?)(supportLimits??new SupportMotionLimits(Measurements.Height*quality.RelativeRootJump,5,surface.MaxNormalTiltDegrees,initial.GroundNormal)),surface);
                leftEnvelope=FootSupportEnvelope.Capture(rig,Measurements.LeftLeg);rightEnvelope=FootSupportEnvelope.Capture(rig,Measurements.RightLeg);
            }
            finally { Restore(originalPositions,originalRotations); }
        }
        private static bool ArmOwned(BoneRole role, HandMask occupied)
        {
            bool left=role==BoneRole.LeftShoulder||role==BoneRole.LeftUpperArm||role==BoneRole.LeftLowerArm||role==BoneRole.LeftHand;
            bool right=role==BoneRole.RightShoulder||role==BoneRole.RightUpperArm||role==BoneRole.RightLowerArm||role==BoneRole.RightHand;
            return left&&(occupied&HandMask.Left)!=0 || right&&(occupied&HandMask.Right)!=0;
        }
        private void Reset(HandMask occupied)
        {
            for(int i=0;i<bones.Length;i++) if(!ArmOwned(definitions[i].Role,occupied))
            { bones[i].localPosition=definitions[i].RestPosition; bones[i].localRotation=definitions[i].RestRotation; }
        }
        private void Restore(Vector3[] positions,Quaternion[] rotations)
        { for(int i=0;i<bones.Length;i++) if(bones[i]!=null) { bones[i].localPosition=positions[i]; bones[i].localRotation=rotations[i]; } }
        public LocomotionResult Step(in HumanoidMotionInput input,float dt)
        {
            if(disposed) throw new ObjectDisposedException(nameof(HumanoidLocomotionDriver));
            if(!GaitMath.Finite(dt)||dt<0) throw new ArgumentOutOfRangeException(nameof(dt));
            if(dt==0) return new LocomotionResult(null);
            if(input.State.Available!=LimbAvailability.All) return new LocomotionResult("Healthy gait requires all limbs; hand off to the damage layer.");
            if(rig.Root==null || Vector3.Distance(rig.Root.lossyScale,Measurements.RootScaleAtBind)>1e-4f) return new LocomotionResult("Binding was destroyed or rescaled; recalibrate.");
            for(int i=0;i<bones.Length;i++) if(bones[i]==null) return new LocomotionResult("A bound bone was destroyed.");
            var contacts=planner.Step(input,dt);
            if(contacts.Failed) return new LocomotionResult(contacts.Reason);
            for(int i=0;i<bones.Length;i++) { rollbackPositions[i]=bones[i].localPosition; rollbackRotations[i]=bones[i].localRotation; }
            Reset(input.State.OccupiedHands);
            var hips=rig[BoneRole.Hips];
            hips.position=input.RootPose.position+input.RootPose.rotation*Measurements.HipsReference;
            hips.rotation=input.RootPose.rotation*Measurements.HipsRotationInRoot;
            float drop=Mathf.Max(Mathf.Max(settings.PelvisRestLowerFraction*Measurements.MinimumLegReach,previousPelvisDrop-Measurements.MinimumLegReach*.3f*dt),
                Mathf.Max(RequiredDrop(Measurements.LeftLeg,contacts.Left,input),RequiredDrop(Measurements.RightLeg,contacts.Right,input)));
            if(!GaitMath.Finite(drop)||drop>settings.MaxPelvisDropFraction*Measurements.MinimumLegReach)
            { Restore(rollbackPositions,rollbackRotations); return new LocomotionResult("Contacts exceed the pelvis adjustment budget."); }
            float dropCeiling=settings.MaxPelvisDropFraction*Measurements.MinimumLegReach;
            if(independentSurfaces)
            {
                // Plan for the actual landing anchors before a stopping swing loses its lift.
                // Forecast is preparatory only; current geometry remains the acceptance authority.
                float currentRequired=Mathf.Max(settings.PelvisRestLowerFraction*Measurements.MinimumLegReach,Mathf.Max(RequiredDrop(Measurements.LeftLeg,contacts.Left,input),RequiredDrop(Measurements.RightLeg,contacts.Right,input)));
                float forecast=Mathf.Max(ForecastDrop(Measurements.LeftLeg,contacts.Left,input),ForecastDrop(Measurements.RightLeg,contacts.Right,input));
                if(!GaitMath.Finite(forecast))forecast=dropCeiling;
                float desired=Mathf.Max(currentRequired,Mathf.Clamp(forecast,0,dropCeiling));
                drop=hasSupportedPose?Mathf.Max(currentRequired,Mathf.MoveTowards(previousPelvisDrop,desired,Measurements.Height*.6f*dt)):Mathf.Max(drop,desired);
                if(hasSupportedPose)
                {
                    var prior=input.Transport.Apply(new Pose(previousHip,Quaternion.identity)).position;
                    var delta=hips.position-prior;float horizontal=Vector3.ProjectOnPlane(delta,input.GroundNormal).sqrMagnitude;
                    float budget=quality.RelativeRootJump*Measurements.Height*.98f;
                    if(horizontal>budget*budget){Restore(rollbackPositions,rollbackRotations);return new LocomotionResult("Horizontal pelvis motion exceeds the frozen continuity budget.");}
                    float height=Vector3.Dot(delta,input.GroundNormal),allowance=Mathf.Sqrt(Mathf.Max(0,budget*budget-horizontal));
                    float floor=height-allowance;dropCeiling=Mathf.Min(dropCeiling,height+allowance);
                    if(currentRequired>dropCeiling||floor>dropCeiling){Restore(rollbackPositions,rollbackRotations);return new LocomotionResult("Current support requires a pelvis discontinuity; stop and replan.");}
                    drop=Mathf.Clamp(drop,Mathf.Max(0,floor),dropCeiling);
                }
            }
            hips.position-=input.GroundNormal*drop;
            smoothVelocity=Vector3.Lerp(smoothVelocity,input.PlanarVelocity,1-Mathf.Exp(-dt/settings.SpeedResponseSeconds));
            if(smoothVelocity.sqrMagnitude<1e-12f) smoothVelocity=Vector3.zero;
            var leanAxis=Vector3.Cross(input.GroundNormal,smoothVelocity.normalized);
            float lean=settings.TorsoLeanDegrees*Mathf.Clamp01(smoothVelocity.magnitude/Measurements.MinimumLegReach);
            rig[BoneRole.Spine].rotation=Quaternion.AngleAxis(lean,leanAxis)*input.RootPose.rotation*Measurements.SpineRotationInRoot;
            rig[BoneRole.Head].rotation=input.RootPose.rotation*Measurements.HeadRotationInRoot;
            SolveFoot(Measurements.LeftLeg,contacts.Left,leftEnvelope,input);
            SolveFoot(Measurements.RightLeg,contacts.Right,rightEnvelope,input);
            for(int attempt=0;attempt<12;attempt++)
            {
                float error=0,penetration=0;
                ContactError(Measurements.LeftLeg,contacts.Left,leftEnvelope,input,ref error,ref penetration);
                ContactError(Measurements.RightLeg,contacts.Right,rightEnvelope,input,ref error,ref penetration);
                if(error<=quality.RelativeContactError&&penetration<=quality.RelativePenetration)break;
                float remaining=dropCeiling-drop;
                if(remaining<=1e-6f)break;
                float extra=Mathf.Min(remaining,Mathf.Max(Measurements.MinimumLegReach*.01f,Mathf.Max(error,penetration)*Measurements.Height*.5f));
                drop+=extra;hips.position-=input.GroundNormal*extra;
                SolveFoot(Measurements.LeftLeg,contacts.Left,leftEnvelope,input);SolveFoot(Measurements.RightLeg,contacts.Right,rightEnvelope,input);
            }
            if((input.State.OccupiedHands&HandMask.Left)==0) Arm(Measurements.LeftArm,Measurements.RightLeg,contacts.Right,input,-1);
            if((input.State.OccupiedHands&HandMask.Right)==0) Arm(Measurements.RightArm,Measurements.LeftLeg,contacts.Left,input,1);
            var measured=MeasureCurrentPose(input);
            if(measured.Failed)Restore(rollbackPositions,rollbackRotations);else{previousPelvisDrop=drop;previousHip=hips.position;hasSupportedPose=true;}
            return measured;
        }
        /// <summary>Read-only diagnostics, including tangential anchor drift even when a sole still touches the plane.</summary>
        public LocomotionResult MeasureCurrentPose(in HumanoidMotionInput input)
        {
            if(disposed)throw new ObjectDisposedException(nameof(HumanoidLocomotionDriver));
            var contacts=new FootPlanResult(planner.Left,planner.Right);
            float segment=0;
            SegmentError(Measurements.LeftLeg,ref segment); SegmentError(Measurements.RightLeg,ref segment);
            SegmentError(Measurements.LeftArm,ref segment); SegmentError(Measurements.RightArm,ref segment);
            float contact=0,penetration=0;
            ContactError(Measurements.LeftLeg,contacts.Left,leftEnvelope,input,ref contact,ref penetration);
            ContactError(Measurements.RightLeg,contacts.Right,rightEnvelope,input,ref contact,ref penetration);
            string failure=segment>quality.RelativeSegmentError||contact>quality.RelativeContactError||penetration>quality.RelativePenetration?"Pose failed frozen length/contact/clearance limits.":null;
            if(failure!=null)failure+=" Left "+ContactDiagnostic(Measurements.LeftLeg,contacts.Left,leftEnvelope,input)+" Right "+ContactDiagnostic(Measurements.RightLeg,contacts.Right,rightEnvelope,input);
            return new LocomotionResult(failure,segment,contact,penetration);
        }
        private static Vector3 JointTarget(in LimbAnatomy leg,in FootPlantState foot) => foot.Position-foot.Rotation*leg.SupportOffsetMetres;
        private float RequiredDrop(in LimbAnatomy leg,in FootPlantState foot,in HumanoidMotionInput input)
        {
            return RequiredDropAt(leg,rig[leg.UpperRole].position,JointTarget(leg,foot),input.GroundNormal);
        }
        private float ForecastDrop(in LimbAnatomy leg,in FootPlantState foot,in HumanoidMotionInput input)
        {
            if(foot.Planted)return 0;
            float time=foot.SecondsUntilPlant;
            var rotation=Quaternion.AngleAxis(input.YawRate*time,input.GroundNormal)*input.RootPose.rotation;
            var root=input.RootPose.position+(input.Velocity-input.Transport.Velocity)*time;
            return RequiredDropAt(leg,root+rotation*leg.UpperReference,foot.LandingPoint-foot.LandingRotation*leg.SupportOffsetMetres,input.GroundNormal);
        }
        private static float RequiredDropAt(in LimbAnatomy leg,Vector3 upper,Vector3 target,Vector3 up)
        {
            var delta=upper-target;
            float maximum=Mathf.Sqrt(leg.UpperLength*leg.UpperLength+leg.LowerLength*leg.LowerLength+2*leg.UpperLength*leg.LowerLength*Mathf.Cos(leg.FlexionLimits.x*Mathf.Deg2Rad))*.995f;
            float horizontal=Vector3.ProjectOnPlane(delta,up).sqrMagnitude;
            if(horizontal>=maximum*maximum) return float.PositiveInfinity;
            return Mathf.Max(0,Vector3.Dot(delta,up)-Mathf.Sqrt(maximum*maximum-horizontal));
        }
        private void SolveFoot(in LimbAnatomy leg,in FootPlantState foot,FootSupportEnvelope envelope,in HumanoidMotionInput input)
        {
            var target=JointTarget(leg,foot);
            var reference=new JointFrame(input.RootPose.rotation*leg.UpperRotationInRoot,input.RootPose.rotation*leg.MiddleRotationInRoot,leg.UpperAxis,leg.LowerAxis);
            if(envelope==null){Solve(leg,target,foot.Rotation,input,false,reference);return;}
            var delta=rig[leg.UpperRole].position-target;
            float horizontal=Vector3.ProjectOnPlane(delta,input.GroundNormal).sqrMagnitude;
            float a=leg.UpperLength,b=leg.LowerLength;
            float maximum=a*a+b*b+2*a*b*Mathf.Cos(leg.FlexionLimits.x*Mathf.Deg2Rad);
            float minimum=a*a+b*b+2*a*b*Mathf.Cos(leg.FlexionLimits.y*Mathf.Deg2Rad);
            float vertical=Vector3.Dot(delta,input.GroundNormal);
            float low=Mathf.Max(-leg.Reach*.35f,vertical-Mathf.Sqrt(Mathf.Max(0,maximum-horizontal)));
            float high=Mathf.Min(leg.Reach*.35f,vertical-Mathf.Sqrt(Mathf.Max(0,minimum-horizontal)));
            if(low>high){Solve(leg,target,foot.Rotation,input,false,reference);return;}
            float tolerance=Measurements.Height*.0001f,offset=Mathf.Clamp(0,low,high),bestOffset=0,bestError=float.PositiveInfinity;
            for(int i=0;i<6;i++)
            {
                Solve(leg,target+input.GroundNormal*offset,foot.Rotation,input,false,reference);
                float error=envelope.MinimumHeight(foot.Position,foot.GroundNormal);
                if(Mathf.Abs(error)<bestError){bestError=Mathf.Abs(error);bestOffset=offset;}
                if(Mathf.Abs(error)<=tolerance)return;
                offset=Mathf.Clamp(offset-error/Mathf.Max(.001f,Vector3.Dot(input.GroundNormal,foot.GroundNormal)),low,high);
            }
            // A calf-weighted sole can have a non-unit/locally negative derivative near a folded knee.
            // Bound the scalar contact search rather than repeatedly assuming height error == ankle correction.
                        Solve(leg,target+input.GroundNormal*low,foot.Rotation,input,false,reference);
            float lowError=envelope.MinimumHeight(foot.Position,foot.GroundNormal);
            Solve(leg,target+input.GroundNormal*high,foot.Rotation,input,false,reference);
            float highError=envelope.MinimumHeight(foot.Position,foot.GroundNormal);
            if(lowError*highError<=0)
            {
                for(int i=0;i<18;i++)
                {
                    float middle=(low+high)*.5f;
                    Solve(leg,target+input.GroundNormal*middle,foot.Rotation,input,false,reference);
                    float error=envelope.MinimumHeight(foot.Position,foot.GroundNormal);
                    if(Mathf.Abs(error)<bestError){bestError=Mathf.Abs(error);bestOffset=middle;}
                    if(Mathf.Abs(error)<=tolerance)return;
                    if(lowError*error<=0){high=middle;highError=error;}else{low=middle;lowError=error;}
                }
            }
            Solve(leg,target+input.GroundNormal*bestOffset,foot.Rotation,input,false,reference);
        }
        private void Solve(in LimbAnatomy limb,Vector3 target,Quaternion rotation,in HumanoidMotionInput input,bool inheritEnd,JointFrame? reference=null)
        {
            var upper=rig[limb.UpperRole];var middle=rig[limb.MiddleRole];var end=rig[limb.EndRole];
            var geometry=new LimbGeometry(upper.position,limb.UpperLength,limb.LowerLength,reference??new JointFrame(upper.rotation,middle.rotation,limb.UpperAxis,limb.LowerAxis),limb.FlexionLimits);
            var solution=TwoSegmentSolver.Solve(geometry,new LimbTarget(target,input.RootPose.rotation*limb.BendDirection,rotation));
            upper.rotation=solution.UpperRotation;middle.rotation=solution.LowerRotation;
            end.rotation=inheritEnd?solution.LowerRotation*limb.EndRotationRelativeToMiddle:solution.EndRotation;
        }
        private void Arm(in LimbAnatomy arm,in LimbAnatomy oppositeLeg,in FootPlantState oppositeFoot,in HumanoidMotionInput input,float side)
        {
            var natural=input.RootPose.position+input.RootPose.rotation*oppositeLeg.ContactReference;
            var offset=Vector3.ProjectOnPlane(oppositeFoot.Position-natural,input.GroundNormal);
            var target=rig[arm.UpperRole].position-input.GroundNormal*(arm.Reach*.94f)
                +input.RootPose.rotation*Vector3.right*(side*arm.Reach*.035f)+offset*settings.ArmSwingFraction;
            Solve(arm,target,Quaternion.identity,input,true);
        }
        private void SegmentError(in LimbAnatomy limb,ref float maximum)
        {
            maximum=Mathf.Max(maximum,Mathf.Abs(Vector3.Distance(rig[limb.UpperRole].position,rig[limb.MiddleRole].position)/limb.UpperLength-1));
            maximum=Mathf.Max(maximum,Mathf.Abs(Vector3.Distance(rig[limb.MiddleRole].position,rig[limb.EndRole].position)/limb.LowerLength-1));
        }
        private string ContactDiagnostic(in LimbAnatomy limb,in FootPlantState foot,FootSupportEnvelope envelope,in HumanoidMotionInput input)
        {
            var point=rig[limb.EndRole].position+rig[limb.EndRole].rotation*limb.SupportOffsetMetres;
            float height=envelope==null?Vector3.Dot(point-foot.SurfacePoint,foot.GroundNormal):envelope.MinimumHeight(foot.SurfacePoint,foot.GroundNormal);
            return "height="+(height/Measurements.Height).ToString("F5")+", anchor="+(Vector3.ProjectOnPlane(point-foot.Position,foot.GroundNormal).magnitude/Measurements.Height).ToString("F5")+", planted="+foot.Planted;
        }
        private void ContactError(in LimbAnatomy limb,in FootPlantState foot,FootSupportEnvelope envelope,in HumanoidMotionInput input,ref float contact,ref float penetration)
        {
            var point=rig[limb.EndRole].position+rig[limb.EndRole].rotation*limb.SupportOffsetMetres;
            if(envelope!=null)
            {float height=envelope.MinimumHeight(foot.SurfacePoint,foot.GroundNormal);if(foot.Planted)contact=Mathf.Max(contact,Mathf.Max(Mathf.Abs(height),Vector3.ProjectOnPlane(point-foot.Position,foot.GroundNormal).magnitude)/Measurements.Height);penetration=Mathf.Max(penetration,Mathf.Max(0,-height)/Measurements.Height);return;}
            if(foot.Planted) contact=Mathf.Max(contact,Vector3.Distance(point,foot.Position)/Measurements.Height);
            penetration=Mathf.Max(penetration,Mathf.Max(0,-Vector3.Dot(point-foot.SurfacePoint,foot.GroundNormal))/Measurements.Height);
        }
        public void Dispose() { if(disposed)return;disposed=true;Restore(originalPositions,originalRotations); }
    }
}
