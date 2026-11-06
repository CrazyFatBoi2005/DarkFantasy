using System;
using NUnit.Framework;
using UHPA.Body;
using UHPA.Contacts;
using UHPA.Locomotion;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class PlatformFootPlannerTests
    {
        private sealed class Plane:ISupportQuery
        {
            public SupportFrame Frame;public bool RejectCandidates;
            public bool TryGetFrame(ulong id,out SupportFrame frame){frame=Frame;return Frame.Available&&Frame.Id==id;}
            public SupportProbeResult Probe(in SupportProbeRequest request)
            {
                if(RejectCandidates)return SupportProbeResult.Rejected(SupportProbeFailure.NoSurface);
                var normal=Frame.Pose.rotation*Vector3.up;float denominator=Vector3.Dot(normal,request.RayDirection);
                if(Mathf.Abs(denominator)<1e-6f)return SupportProbeResult.Rejected(SupportProbeFailure.NoSurface);
                float t=Vector3.Dot(normal,Frame.Pose.position-request.RayOrigin)/denominator;
                return SupportProbeValidator.Evaluate(request,new SupportHit(Frame,request.RayOrigin+request.RayDirection*t,normal));
            }
        }
        private static SupportMotionLimits Limits(HumanoidMeasurements measurements)=>new SupportMotionLimits(measurements.Height*.025f,5,0,Vector3.up);
        private static HumanoidMotionInput Input(Pose root,Vector3 velocity,Pose ground,float yaw=0,SupportTransport transport=default)=>new HumanoidMotionInput(root,velocity,yaw,ground,Vector3.up,new BodyState(LimbAvailability.All,HandMask.None,0),false,transport);
        private static Vector3 Local(Pose frame,Vector3 point)=>Quaternion.Inverse(frame.rotation)*(point-frame.position);
        private static SupportTransport Move(Pose before,Pose after,float dt)
        {
            var rotation=after.rotation*Quaternion.Inverse(before.rotation);var mapping=new Pose(after.position-rotation*before.position,rotation);
            return new SupportTransport(mapping,Vector3.zero,Mathf.DeltaAngle(0,rotation.eulerAngles.y)/dt);
        }
        [TestCase(1f/30)] [TestCase(1f/60)] [TestCase(1f/120)]
        public void StandingPassengerMovesWithTheSurfaceWithoutMarchingOrAdvancingTravelPhase(float dt)
        {
            using(var rig=new HumanoidTestRig(100))
            {
                var m=HumanoidMeasurements.Capture(rig.Binding);var origin=rig.Root.transform.position;var root=new Pose(origin,rig.Root.transform.rotation);var frame=new Pose(origin,Quaternion.identity);
                var plane=new Plane{Frame=new SupportFrame(7,1,frame)};var planner=new FootStepPlanner(m,GaitSettings.Neutral,Input(root,Vector3.zero,frame),plane,Limits(m));
                var left=Local(frame,planner.Left.Position);var right=Local(frame,planner.Right.Position);
                for(int i=1;i<=Mathf.CeilToInt(6/dt);i++)
                {
                    float t=i*dt;var next=new Pose(origin+Vector3.right*(m.Height*.1f*Mathf.Sin(t)),Quaternion.Euler(0,15*Mathf.Sin(t*.5f),0));var motion=Move(frame,next,dt);var carried=motion.Apply(root);
                    var velocity=(carried.position-root.position)/dt;motion=new SupportTransport(motion.Delta,velocity,motion.YawRate);plane.Frame=new SupportFrame(7,1,next);
                    var result=planner.Step(Input(carried,velocity+Vector3.down*.3f,next,motion.YawRate,motion),dt);Assert.That(result.Failed,Is.False,result.Reason);
                    Assert.That(Vector3.Distance(Local(next,planner.Left.Position),left),Is.LessThan(1e-5f));Assert.That(Vector3.Distance(Local(next,planner.Right.Position),right),Is.LessThan(1e-5f));
                    root=carried;frame=next;
                }
                Assert.That(planner.TotalSteps,Is.Zero);Assert.That(planner.TravelPhase,Is.EqualTo(0).Within(1e-4f));Assert.That(planner.Left.SupportId,Is.EqualTo(7));Assert.That(rig.Root.transform.position,Is.EqualTo(origin),"The planner only receives poses; it cannot move the bound visual root.");
            }
        }
        [Test]
        public void WalkingAndStoppingKeepEachPlantedMaterialCoordinate()
        {
            using(var rig=new HumanoidTestRig())
            {
                const float dt=.02f;var m=HumanoidMeasurements.Capture(rig.Binding);var origin=rig.Root.transform.position;var root=new Pose(origin,rig.Root.transform.rotation);var frame=new Pose(origin,Quaternion.identity);
                var plane=new Plane{Frame=new SupportFrame(7,1,frame)};var planner=new FootStepPlanner(m,GaitSettings.Neutral,Input(root,Vector3.zero,frame),plane,Limits(m));
                var previousLeft=planner.Left;var previousRight=planner.Right;var leftPin=Local(frame,previousLeft.Position);var rightPin=Local(frame,previousRight.Position);
                for(int i=1;i<=300;i++)
                {
                    float t=i*dt;var next=new Pose(origin+Vector3.right*(.1f*Mathf.Sin(t)),Quaternion.Euler(0,10*Mathf.Sin(t*.5f),0));var motion=Move(frame,next,dt);var carried=motion.Apply(root);
                    var relative=t<3?carried.rotation*Vector3.forward*m.MinimumLegReach*.6f:Vector3.zero;var current=new Pose(carried.position+relative*dt,carried.rotation);
                    motion=new SupportTransport(motion.Delta,(carried.position-root.position)/dt,motion.YawRate);plane.Frame=new SupportFrame(7,1,next);
                    Assert.That(planner.Step(Input(current,(current.position-root.position)/dt,next,motion.YawRate,motion),dt).Failed,Is.False);
                    var left=planner.Left;var right=planner.Right;var currentLeft=Local(next,left.Position);var currentRight=Local(next,right.Position);
                    if(left.Planted&&previousLeft.Planted&&left.StepSerial==previousLeft.StepSerial)Assert.That(Vector3.Distance(currentLeft,leftPin),Is.LessThan(1e-5f));
                    if(right.Planted&&previousRight.Planted&&right.StepSerial==previousRight.StepSerial)Assert.That(Vector3.Distance(currentRight,rightPin),Is.LessThan(1e-5f));
                    previousLeft=left;previousRight=right;leftPin=currentLeft;rightPin=currentRight;root=current;frame=next;
                }
                Assert.That(planner.TotalSteps,Is.GreaterThan(2));Assert.That(planner.Left.Planted&&planner.Right.Planted,Is.True);
            }
        }
        [Test]
        public void SwingTrajectoryIsTheSameInTheMovingMaterialFrame()
        {
            using(var rig=new HumanoidTestRig())
            {
                const float dt=.02f;var m=HumanoidMeasurements.Capture(rig.Binding);var origin=rig.Root.transform.position;var start=new Pose(origin,rig.Root.transform.rotation);var frame=new Pose(origin,Quaternion.identity);
                var staticPlane=new Plane{Frame=new SupportFrame(7,1,frame)};var movingPlane=new Plane{Frame=new SupportFrame(8,1,frame)};
                var a=new FootStepPlanner(m,GaitSettings.Neutral,Input(start,Vector3.zero,frame),staticPlane,Limits(m));var b=new FootStepPlanner(m,GaitSettings.Neutral,Input(start,Vector3.zero,frame),movingPlane,Limits(m));
                var previousA=start;var previousB=start;
                for(int i=1;i<=200;i++)
                {
                    float t=i*dt;var currentA=new Pose(origin+start.rotation*Vector3.forward*(m.MinimumLegReach*.6f*t),start.rotation);
                    var nextFrame=new Pose(origin+Vector3.right*(.15f*Mathf.Sin(t)),Quaternion.Euler(0,15*Mathf.Sin(t*.5f),0));var motion=Move(frame,nextFrame,dt);var carried=motion.Apply(previousB);
                    var currentB=new Pose(nextFrame.position+nextFrame.rotation*(currentA.position-origin),nextFrame.rotation*currentA.rotation);
                    motion=new SupportTransport(motion.Delta,(carried.position-previousB.position)/dt,motion.YawRate);movingPlane.Frame=new SupportFrame(8,1,nextFrame);
                    Assert.That(a.Step(Input(currentA,(currentA.position-previousA.position)/dt,staticPlane.Frame.Pose),dt).Failed,Is.False);
                    Assert.That(b.Step(Input(currentB,(currentB.position-previousB.position)/dt,nextFrame,motion.YawRate,motion),dt).Failed,Is.False);
                    Assert.That(Vector3.Distance(Local(nextFrame,b.Left.Position),a.Left.Position-origin),Is.LessThan(m.MinimumLegReach*.002f));
                    Assert.That(Vector3.Distance(Local(nextFrame,b.Right.Position),a.Right.Position-origin),Is.LessThan(m.MinimumLegReach*.002f));
                    previousA=currentA;previousB=currentB;frame=nextFrame;
                }
            }
        }
        [Test]
        public void WalkingPlannerReusesItsContactObjectsOnTheWarmPath()
        {
            using(var rig=new HumanoidTestRig())
            {
                const float dt=.02f;var m=HumanoidMeasurements.Capture(rig.Binding);var start=new Pose(rig.Root.transform.position,rig.Root.transform.rotation);var plane=new Plane{Frame=new SupportFrame(7,1,new Pose(start.position,Quaternion.identity))};
                var planner=new FootStepPlanner(m,GaitSettings.Neutral,Input(start,Vector3.zero,plane.Frame.Pose),plane,Limits(m));int index=0;bool success=true;
                Action step=()=>{index++;var velocity=start.rotation*Vector3.forward*m.MinimumLegReach*.6f;success&=!planner.Step(Input(new Pose(start.position+velocity*(index*dt),start.rotation),velocity,plane.Frame.Pose),dt).Failed;};
                for(int i=0;i<30;i++)step();Assert.That(Events(()=>{}),Is.Zero);Assert.That(Events(()=>{var data=new byte[1024];GC.KeepAlive(data);}),Is.GreaterThan(0));
                long allocated=Events(()=>{for(int i=0;i<100;i++)step();});Assert.That(success,Is.True);Assert.That(planner.TotalSteps,Is.GreaterThan(2));Assert.That(allocated,Is.Zero);
            }
        }
        private static long Events(Action action)
        {
            using(var recorder=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal,"GC.Alloc",1,Unity.Profiling.ProfilerRecorderOptions.SumAllSamplesInFrame|Unity.Profiling.ProfilerRecorderOptions.CollectOnlyOnCurrentThread))
            {if(!recorder.Valid)throw new InvalidOperationException("GC recorder unavailable");action();recorder.Stop();return recorder.Count==0?0:recorder.GetSample(0).Count;}
        }
        [Test]
        public void MissingNextSurfaceDoesNotReplaceTheHeldContacts()
        {
            using(var rig=new HumanoidTestRig())
            {
                var m=HumanoidMeasurements.Capture(rig.Binding);var root=new Pose(rig.Root.transform.position,rig.Root.transform.rotation);var plane=new Plane{Frame=new SupportFrame(7,1,new Pose(root.position,Quaternion.identity))};
                var planner=new FootStepPlanner(m,GaitSettings.Neutral,Input(root,Vector3.zero,plane.Frame.Pose),plane,Limits(m));var left=planner.Left.Position;var right=planner.Right.Position;plane.RejectCandidates=true;
                var moving=new Pose(root.position+root.rotation*Vector3.forward*m.MinimumLegReach*.18f,root.rotation);
                var result=planner.Step(Input(moving,root.rotation*Vector3.forward*m.MinimumLegReach*.6f,plane.Frame.Pose),.02f);Assert.That(result.Failed,Is.True);Assert.That(planner.TotalSteps,Is.Zero);Assert.That(planner.Left.Planted&&planner.Right.Planted,Is.True);Assert.That(planner.Left.Position,Is.EqualTo(left));Assert.That(planner.Right.Position,Is.EqualTo(right));
            }
        }
        [TestCase(false)] [TestCase(true)]
        public void UnavailableOrTeleportedPlantedSurfaceFailsWithoutMovingTheFeet(bool teleport)
        {
            using(var rig=new HumanoidTestRig())
            {
                var m=HumanoidMeasurements.Capture(rig.Binding);var root=new Pose(rig.Root.transform.position,rig.Root.transform.rotation);var frame=new Pose(root.position,Quaternion.identity);var plane=new Plane{Frame=new SupportFrame(7,1,frame)};
                var planner=new FootStepPlanner(m,GaitSettings.Neutral,Input(root,Vector3.zero,frame),plane,Limits(m));var before=planner.Left.Position;
                plane.Frame=teleport?new SupportFrame(7,1,new Pose(root.position+Vector3.right*m.Height,Quaternion.identity)):new SupportFrame(7,1,frame,false);
                var result=planner.Step(Input(root,Vector3.zero,frame),.02f);Assert.That(result.Failed,Is.True);Assert.That(planner.Left.Position,Is.EqualTo(before));
            }
        }
        [Test]
        public void ThisFlatIntegrationExplicitlyRejectsAnInclinedInitialSurface()
        {
            using(var rig=new HumanoidTestRig())
            {
                var m=HumanoidMeasurements.Capture(rig.Binding);var root=new Pose(rig.Root.transform.position,rig.Root.transform.rotation);var plane=new Plane{Frame=new SupportFrame(7,1,new Pose(root.position,Quaternion.Euler(20,0,0)))};
                Assert.Throws<InvalidOperationException>(()=>new FootStepPlanner(m,GaitSettings.Neutral,Input(root,Vector3.zero,new Pose(root.position,Quaternion.identity)),plane,Limits(m)));
            }
        }
        [Test]
        public void OccupiedArmPoseIsPreservedWhileTheRootIsCarried()
        {
            using(var rig=new HumanoidTestRig())
            {
                var m=HumanoidMeasurements.Capture(rig.Binding);var root=new Pose(rig.Root.transform.position,rig.Root.transform.rotation);var frame=new Pose(root.position,Quaternion.identity);var plane=new Plane{Frame=new SupportFrame(7,1,frame)};
                using(var driver=new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,Input(root,Vector3.zero,frame),null,plane,Limits(m)))
                {
                    var arm=rig.Binding[UHPA.Anatomy.BoneRole.LeftLowerArm];arm.localRotation*=Quaternion.AngleAxis(27,Vector3.up);var held=arm.localRotation;
                    var next=new Pose(frame.position+Vector3.right*m.Height*.001f,Quaternion.Euler(0,.1f,0));var motion=Move(frame,next,.02f);var carried=motion.Apply(root);var velocity=(carried.position-root.position)/.02f;motion=new SupportTransport(motion.Delta,velocity,motion.YawRate);plane.Frame=new SupportFrame(7,1,next);rig.Root.transform.SetPositionAndRotation(carried.position,carried.rotation);
                    var input=new HumanoidMotionInput(carried,velocity,motion.YawRate,next,Vector3.up,new BodyState(LimbAvailability.All,HandMask.Both,0),false,motion);
                    var result=driver.Step(input,.02f);Assert.That(result.Failed,Is.False,result.Reason);Assert.That(Quaternion.Angle(held,arm.localRotation),Is.LessThan(.001f));Assert.That(driver.TotalSteps,Is.Zero);
                }
            }
        }
        [Test]
        public void CompleteDriverCanStandOnACarriedRootWithoutChangingSegmentLengths()
        {
            using(var rig=new HumanoidTestRig(100))
            {
                const float dt=.02f;var m=HumanoidMeasurements.Capture(rig.Binding);var origin=rig.Root.transform.position;var root=new Pose(origin,rig.Root.transform.rotation);var frame=new Pose(origin,Quaternion.identity);var plane=new Plane{Frame=new SupportFrame(7,1,frame)};
                using(var driver=new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,Input(root,Vector3.zero,frame),null,plane,Limits(m)))
                {
                    for(int i=1;i<=300;i++)
                    {
                        float t=i*dt;var next=new Pose(origin+Vector3.right*(.1f*Mathf.Sin(t)),Quaternion.Euler(0,15*Mathf.Sin(t*.5f),0));var motion=Move(frame,next,dt);var carried=motion.Apply(root);var velocity=(carried.position-root.position)/dt;motion=new SupportTransport(motion.Delta,velocity,motion.YawRate);plane.Frame=new SupportFrame(7,1,next);
                        rig.Root.transform.SetPositionAndRotation(carried.position,carried.rotation);var before=rig.Root.transform.position;
                        var result=driver.Step(Input(carried,velocity,next,motion.YawRate,motion),dt);Assert.That(result.Failed,Is.False,result.Reason);Assert.That(result.MaxSegmentError,Is.LessThanOrEqualTo(.001f));Assert.That(result.MaxContactError,Is.LessThanOrEqualTo(.015f));Assert.That(result.MaxSupportPenetration,Is.LessThanOrEqualTo(.01f));Assert.That(rig.Root.transform.position,Is.EqualTo(before));root=carried;frame=next;
                    }
                    Assert.That(driver.TotalSteps,Is.Zero);Assert.That(driver.LeftFoot.SupportId,Is.EqualTo(7));
                }
            }
        }
    }
}
