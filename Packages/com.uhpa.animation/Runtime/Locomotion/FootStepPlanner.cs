using System;
using UHPA.Body;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Locomotion
{
    public readonly struct FootPlantState
    {
        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
        public bool Planted { get; }
        public float Progress { get; }
        public int StepSerial { get; }
        public ulong SupportId { get; }
        public uint SupportRevision { get; }
        public Vector3 GroundNormal { get; }
        /// <summary>Underlying support plane point; unlike Position, this excludes swing lift. An interpolated plane is not an obstacle-clearance test.</summary>
        public Vector3 SurfacePoint {get;}
        public Vector3 LandingPoint {get;}
        public Quaternion LandingRotation {get;}
        public float SecondsUntilPlant {get;}
        internal FootPlantState(Vector3 p, Quaternion q, bool planted, float progress, int serial,Vector3 surfacePoint,Vector3 landingPoint,Quaternion landingRotation,float secondsUntilPlant,Vector3 normal,ulong supportId=0,uint supportRevision=0) { Position=p; Rotation=q; Planted=planted; Progress=progress; StepSerial=serial;SurfacePoint=surfacePoint;LandingPoint=landingPoint;LandingRotation=landingRotation;SecondsUntilPlant=secondsUntilPlant;GroundNormal=normal;SupportId=supportId;SupportRevision=supportRevision; }
    }
    public readonly struct FootPlanResult
    {
        public bool Failed { get; }
        public string Reason { get; }
        public FootPlantState Left { get; }
        public FootPlantState Right { get; }
        public bool Settled => Left.Planted && Right.Planted;
        internal FootPlanResult(FootPlantState left, FootPlantState right, string failure = null) { Left=left; Right=right; Failed=failure!=null; Reason=failure; }
    }
    /// <summary>Per-foot contact planner with an explicit immutable surface envelope. It never writes a skeleton, controller root or input device.</summary>
    public sealed class FootStepPlanner
    {
        private sealed class Foot
        {
            public readonly LimbAnatomy Anatomy;
            public Vector3 Position, Start, Target, Normal,StartNormal,TargetNormal,LiftDirection;
            public Quaternion Rotation, StartRotation, TargetRotation;
            public bool Planted = true, WasPlanted;
            public float ElapsedBefore;
            public float Elapsed, Duration, Lift, Progress;
            public int Serial;
            public SupportAnchor PlantAnchor,SpareAnchor;
            public Foot(LimbAnatomy anatomy, Vector3 point, Quaternion rotation,Vector3 normal) { Anatomy=anatomy; Position=point; Rotation=rotation;Normal=StartNormal=TargetNormal=LiftDirection=normal; }
            public FootPlantState State => new FootPlantState(Position, Rotation, Planted, Planted?0:Progress, Serial,Planted?Position:Vector3.Lerp(Start,Target,Progress*Progress*(3-2*Progress)),Planted?Position:Target,Planted?Rotation:TargetRotation,Planted?0:Mathf.Max(0,Duration-Elapsed),Normal,(Planted?PlantAnchor:SpareAnchor)?.SupportId??0,(Planted?PlantAnchor:SpareAnchor)?.SupportRevision??0);
            public void Advance(float dt)
            {
                WasPlanted=Planted;ElapsedBefore=Elapsed;
                if (Planted) return;
                Elapsed = Mathf.Min(Duration, Elapsed+dt);
                Progress = Mathf.Clamp01(Elapsed/Duration);
                float smooth = Progress*Progress*(3-2*Progress);
                float sine = Mathf.Sin(Mathf.PI*Progress);
                Normal=Vector3.Slerp(StartNormal,TargetNormal,smooth).normalized;
                Position = Vector3.Lerp(Start, Target, smooth)+LiftDirection*(Lift*sine*sine);
                Rotation = Quaternion.Slerp(StartRotation,TargetRotation,smooth);
                if (Progress >= 1) { Position=Target; Rotation=TargetRotation; Planted=true;if(PlantAnchor!=null){var old=PlantAnchor;PlantAnchor=SpareAnchor;SpareAnchor=old;} }
            }
        }
        private readonly HumanoidMeasurements measurements;
        private readonly GaitSettings settings;
        private readonly ISupportQuery supportQuery;
        private readonly SupportMotionLimits supportLimits;
        private readonly SurfaceContactPolicy surfacePolicy;
        private readonly Foot left, right;
        private Pose previousRoot;
        private bool nextLeft = true;
        public FootPlantState Left => left.State;
        public FootPlantState Right => right.State;
        public int TotalSteps { get; private set; }
        public float TravelPhase { get; private set; }
        public FootStepPlanner(HumanoidMeasurements anatomy, GaitSettings tuning, in HumanoidMotionInput initial,ISupportQuery query=null,SupportMotionLimits? motionLimits=null,SurfaceContactPolicy? contactPolicy=null)
        {
            measurements=anatomy??throw new ArgumentNullException(nameof(anatomy));
            if (tuning.WalkSwingSeconds<=0 || tuning.RunSwingSeconds<=0) throw new ArgumentException("Capture validated gait settings or use GaitSettings.Neutral.");
            if (initial.State.Available!=LimbAvailability.All) throw new ArgumentException("The healthy planner requires all four limbs.");
            if(query!=null&&(!motionLimits.HasValue||!motionLimits.Value.IsValid))throw new ArgumentException("A support query requires explicit immutable motion limits.");
            surfacePolicy=contactPolicy??SurfaceContactPolicy.Flat;
            if(!surfacePolicy.IsValid)throw new ArgumentException("Capture a valid surface contact policy.");
            if(query==null&&surfacePolicy.AllowsIndependentPlanes)throw new ArgumentException("Independent surfaces require an explicit support query.");
            supportQuery=query;supportLimits=motionLimits??default;
            settings=tuning; previousRoot=initial.RootPose;
            left=new Foot(anatomy.LeftLeg, Natural(anatomy.LeftLeg, initial), Orientation(anatomy.LeftLeg,initial),initial.GroundNormal);
            right=new Foot(anatomy.RightLeg, Natural(anatomy.RightLeg, initial), Orientation(anatomy.RightLeg,initial),initial.GroundNormal);
            if(supportQuery!=null){InitializeSupport(left,initial);InitializeSupport(right,initial);}
        }
        private static Vector3 Natural(in LimbAnatomy leg, in HumanoidMotionInput input) => GaitMath.ProjectPoint(input.RootPose.position+input.RootPose.rotation*leg.ContactReference,input);
        private static Quaternion Orientation(in LimbAnatomy leg,in HumanoidMotionInput input) => Quaternion.FromToRotation(input.RootPose.rotation*Vector3.up,input.GroundNormal)*input.RootPose.rotation*leg.EndRotationInRoot;
        public FootPlanResult Step(in HumanoidMotionInput input, float dt)
        {
            if (!GaitMath.Finite(dt) || dt<0) throw new ArgumentOutOfRangeException(nameof(dt));
            if (dt==0) return Result();
            if (input.State.Available!=LimbAvailability.All) return Result("Healthy gait cannot use a damaged limb; select a compatible motion layer.");
            var rootBefore=input.Transport.HasData?input.Transport.Apply(previousRoot):previousRoot;
            var movement=input.RootPose.position-rootBefore.position;
            if (movement.magnitude>measurements.MinimumLegReach*.5f) return Result("Root discontinuity exceeds the reachable step budget; reset contacts at the new pose.");
            if(supportQuery!=null)
            {
                string failure=UpdateSupport(left,input,dt)??UpdateSupport(right,input,dt);
                if(failure!=null)return Result(failure);
            }
            left.Advance(dt); right.Advance(dt);
            float distance=Vector3.ProjectOnPlane(movement,input.GroundNormal).magnitude;
            float turn=Quaternion.Angle(rootBefore.rotation,input.RootPose.rotation)*Mathf.Deg2Rad;
            float hipSpan=Vector3.Distance(measurements.LeftLeg.UpperReference,measurements.RightLeg.UpperReference);
            TravelPhase=Mathf.Repeat(TravelPhase+(distance+turn*hipSpan)/(measurements.MinimumLegReach*.8f),1);
            previousRoot=input.RootPose;
            Foot first=nextLeft?left:right, second=nextLeft?right:left;
            if (CanBegin(first, second,input) && NeedsStep(first,input)) return Begin(first,input,Carry(first,second,rootBefore,input,dt));
            if (CanBegin(second, first,input) && NeedsStep(second,input)) return Begin(second,input,Carry(second,first,rootBefore,input,dt));
            return Result();
        }
        private bool AllowedSurface(Vector3 point,Vector3 normal,in HumanoidMotionInput input)=>Vector3.Angle(normal,input.GroundNormal)<=surfacePolicy.MaxNormalTiltDegrees+.01f&&Mathf.Abs(Vector3.Dot(point-input.GroundPose.position,input.GroundNormal))<=surfacePolicy.MaxHeightFraction*measurements.MinimumLegReach+measurements.Height*.0001f;
        private SupportProbeResult Probe(in LimbAnatomy limb,Pose futureRoot,Vector3 point,Quaternion contactRotation,in HumanoidMotionInput input)
        {
            float a=limb.UpperLength,b=limb.LowerLength;
            float minimum=Mathf.Sqrt(Mathf.Max(0,a*a+b*b+2*a*b*Mathf.Cos(limb.FlexionLimits.y*Mathf.Deg2Rad)));
            float maximum=Mathf.Sqrt(Mathf.Max(0,a*a+b*b+2*a*b*Mathf.Cos(limb.FlexionLimits.x*Mathf.Deg2Rad)));
            var joint=futureRoot.position+futureRoot.rotation*limb.UpperReference-input.GroundNormal*(settings.PelvisRestLowerFraction*measurements.MinimumLegReach);
            // A candidate can require pelvis adaptation. This is a conservative query envelope;
            // final anatomy/weighted sole checks still decide whether a complete pose exists.
            if(surfacePolicy.AllowsIndependentPlanes){minimum=0;maximum+=settings.MaxPelvisDropFraction*measurements.MinimumLegReach;}
            var request=new SupportProbeRequest(joint,point,contactRotation,limb.SupportOffsetMetres,input.GroundNormal,limb.Reach*.5f,limb.Reach*.6f,minimum,maximum,surfacePolicy.MaxNormalTiltDegrees);
            return supportQuery.Probe(request);
        }
        private void InitializeSupport(Foot foot,in HumanoidMotionInput input)
        {
            var hit=Probe(foot.Anatomy,input.RootPose,foot.Position,foot.Rotation,input);
            if(!hit.Succeeded||!AllowedSurface(hit.Hit.Point,hit.Hit.Normal,input))throw new InvalidOperationException("Initial support outside the captured surface envelope or unavailable for "+foot.Anatomy.EndRole+": "+hit.Failure);
            SupportFailure failure;
            if(!SupportAnchor.TryCapture(hit.Hit.Frame,hit.ContactPose,hit.Hit.Normal,supportLimits,out foot.PlantAnchor,out failure)||!SupportAnchor.TryCapture(hit.Hit.Frame,hit.ContactPose,hit.Hit.Normal,supportLimits,out foot.SpareAnchor,out failure))throw new InvalidOperationException("Initial support binding failed: "+failure);
            foot.Position=hit.ContactPose.position;foot.Rotation=hit.ContactPose.rotation;foot.Normal=hit.Hit.Normal;
        }
        private string UpdateSupport(Foot foot,in HumanoidMotionInput input,float dt)
        {
            var plant=foot.PlantAnchor.Resolve(supportQuery,dt);
            if(!plant.Succeeded)return "Held support failed for "+foot.Anatomy.EndRole+": "+plant.Failure;
            if(!AllowedSurface(plant.Pose.position,plant.Normal,input))return "Support left the captured surface envelope.";
            if(foot.Planted){foot.Position=plant.Pose.position;foot.Rotation=plant.Pose.rotation;foot.Normal=foot.StartNormal=foot.TargetNormal=plant.Normal;return null;}
            var target=foot.SpareAnchor.Resolve(supportQuery,dt);
            if(!target.Succeeded)return "Swing target support failed for "+foot.Anatomy.EndRole+": "+target.Failure;
            if(!AllowedSurface(target.Pose.position,target.Normal,input))return "Support left the captured surface envelope.";
            foot.Start=plant.Pose.position;foot.StartRotation=plant.Pose.rotation;foot.StartNormal=plant.Normal;foot.Target=target.Pose.position;foot.TargetRotation=target.Pose.rotation;foot.TargetNormal=target.Normal;return null;
        }
        private bool CanBegin(Foot foot, Foot other,in HumanoidMotionInput input) => foot.Planted && (other.Planted || input.Running && other.Progress>=settings.RunFlightStartPhase);
        private bool NeedsStep(Foot foot,in HumanoidMotionInput input)
        {
            float threshold=foot.Anatomy.Reach*(input.PlanarVelocity.sqrMagnitude>1e-8f?settings.StepTriggerFraction:settings.SettleFraction);
            var expected=Quaternion.FromToRotation(input.GroundNormal,foot.Normal)*Orientation(foot.Anatomy,input);
            return Vector3.ProjectOnPlane(Natural(foot.Anatomy,input)-foot.Position,input.GroundNormal).magnitude>threshold || Quaternion.Angle(expected,foot.Rotation)>settings.TurnStepDegrees;
        }
        private float Carry(Foot foot,Foot other,Pose before,in HumanoidMotionInput input,float dt)
        {
            float ready=foot.WasPlanted?0:Mathf.Max(0,foot.Duration-foot.ElapsedBefore);
            if(!other.WasPlanted)ready=Mathf.Max(ready,Mathf.Max(0,other.Duration*(input.Running?settings.RunFlightStartPhase:1)-other.ElapsedBefore));
            var oldNatural=GaitMath.ProjectPoint(before.position+before.rotation*foot.Anatomy.ContactReference,input);
            float threshold=foot.Anatomy.Reach*(input.PlanarVelocity.sqrMagnitude>1e-8f?settings.StepTriggerFraction:settings.SettleFraction);
            float previousDistance=Vector3.ProjectOnPlane(oldNatural-foot.Position,input.GroundNormal).magnitude,distance=Vector3.ProjectOnPlane(Natural(foot.Anatomy,input)-foot.Position,input.GroundNormal).magnitude;
            float trigger=float.PositiveInfinity;
            if(distance>threshold)trigger=previousDistance>=threshold?0:dt*Mathf.Clamp01((threshold-previousDistance)/Mathf.Max(1e-8f,distance-previousDistance));
            var oldRotation=Quaternion.FromToRotation(before.rotation*Vector3.up,input.GroundNormal)*before.rotation*foot.Anatomy.EndRotationInRoot;
            var align=Quaternion.FromToRotation(input.GroundNormal,foot.Normal);
            float previousAngle=Quaternion.Angle(align*oldRotation,foot.Rotation),angle=Quaternion.Angle(align*Orientation(foot.Anatomy,input),foot.Rotation);
            if(angle>settings.TurnStepDegrees)trigger=Mathf.Min(trigger,previousAngle>=settings.TurnStepDegrees?0:dt*Mathf.Clamp01((settings.TurnStepDegrees-previousAngle)/Mathf.Max(1e-8f,angle-previousAngle)));
            return Mathf.Clamp(dt-Mathf.Max(ready,trigger),0,dt);
        }
        private FootPlanResult Begin(Foot foot,in HumanoidMotionInput input,float carry)
        {
            float duration=input.Running?settings.RunSwingSeconds:settings.WalkSwingSeconds;
            var futureRootRotation=Quaternion.AngleAxis(input.YawRate*Mathf.Max(0,duration-carry),input.GroundNormal)*input.RootPose.rotation;
            var advance=input.PlanarVelocity*Mathf.Max(0,duration-carry);
            float ahead=Mathf.Min(foot.Anatomy.Reach*settings.StepLeadFraction, advance.magnitude*.8f);
            var target=GaitMath.ProjectPoint(input.RootPose.position+advance+futureRootRotation*foot.Anatomy.ContactReference+input.PlanarVelocity.normalized*ahead,input);
            if (Vector3.Distance(foot.Position,target)>foot.Anatomy.Reach*.9f) return Result("Requested velocity/turn exceeds this anatomy's step reach at the configured swing duration.");
            var targetRotation=Quaternion.FromToRotation(futureRootRotation*Vector3.up,input.GroundNormal)*futureRootRotation*foot.Anatomy.EndRotationInRoot;
            var targetNormal=input.GroundNormal;
            if(supportQuery!=null)
            {
                var hit=Probe(foot.Anatomy,new Pose(input.RootPose.position+advance,futureRootRotation),target,targetRotation,input);
                if(!hit.Succeeded)return Result("Next support rejected: "+hit.Failure);
                if(!AllowedSurface(hit.Hit.Point,hit.Hit.Normal,input))return Result("Support left the captured surface envelope.");
                SupportFailure failure;if(!foot.SpareAnchor.TryRebind(hit.Hit.Frame,hit.ContactPose,hit.Hit.Normal,out failure))return Result("Next support binding rejected: "+failure);
                target=hit.ContactPose.position;targetRotation=hit.ContactPose.rotation;targetNormal=hit.Hit.Normal;
            }
            foot.Start=foot.Position; foot.Target=target; foot.StartRotation=foot.Rotation;
            foot.TargetRotation=targetRotation;
            foot.StartNormal=foot.Normal;foot.TargetNormal=targetNormal;foot.LiftDirection=input.GroundNormal; foot.Duration=duration;
            foot.Lift=foot.Anatomy.Reach*settings.FootLiftFraction*(input.Running?1.35f:1);
            foot.Elapsed=foot.Progress=0; foot.Planted=false; foot.Serial=++TotalSteps;
            nextLeft=foot!=left;
            if(carry>0)foot.Advance(carry);
            return Result();
        }
        private FootPlanResult Result(string error=null) => new FootPlanResult(left.State,right.State,error);
    }
}
