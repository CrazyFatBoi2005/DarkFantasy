using System;
using NUnit.Framework;
using UHPA.Body;
using UHPA.Contacts;
using UHPA.Locomotion;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class IndependentFootSurfaceTests
    {
        private sealed class TwoPlanes:ISupportQuery
        {
            public SupportFrame Left,Right;
            public bool TryGetFrame(ulong id,out SupportFrame frame){frame=id==Left.Id?Left:Right;return frame.Id==id&&frame.Available;}
            public SupportProbeResult Probe(in SupportProbeRequest request)
            {
                var dl=Vector3.ProjectOnPlane(request.Candidate-Left.Pose.position,request.Up).sqrMagnitude;var dr=Vector3.ProjectOnPlane(request.Candidate-Right.Pose.position,request.Up).sqrMagnitude;var frame=dl<=dr?Left:Right;
                var normal=frame.Pose.rotation*Vector3.up;float denominator=Vector3.Dot(normal,request.RayDirection);
                if(Mathf.Abs(denominator)<1e-6f)return SupportProbeResult.Rejected(SupportProbeFailure.NoSurface);
                float distance=Vector3.Dot(normal,frame.Pose.position-request.RayOrigin)/denominator;
                return SupportProbeValidator.Evaluate(request,new SupportHit(frame,request.RayOrigin+request.RayDirection*distance,normal));
            }
        }
        private static HumanoidMotionInput Input(HumanoidTestRig rig,Vector3 velocity=default)=>new HumanoidMotionInput(new Pose(rig.Root.transform.position,rig.Root.transform.rotation),velocity,0,new Pose(rig.Root.transform.position,Quaternion.identity),Vector3.up,new BodyState(LimbAvailability.All,HandMask.None,0));
        private static TwoPlanes Surfaces(HumanoidTestRig rig,HumanoidMeasurements m,float difference,float angle)
        {
            var q=rig.Root.transform.rotation;var origin=rig.Root.transform.position;
            var left=origin+q*m.LeftLeg.ContactReference+Vector3.up*difference*m.MinimumLegReach;
            var right=origin+q*m.RightLeg.ContactReference;
            return new TwoPlanes{Left=new SupportFrame(7,1,new Pose(left,Quaternion.AngleAxis(angle,q*Vector3.forward))),Right=new SupportFrame(8,1,new Pose(right,Quaternion.AngleAxis(-angle,q*Vector3.forward)))};
        }
        [Test]
        public void SurfacePolicyIsExplicitImmutableAndFlatByDefault()
        {
            Assert.That(SurfaceContactPolicy.Flat.IsValid,Is.True);Assert.That(SurfaceContactPolicy.Flat.AllowsIndependentPlanes,Is.False);Assert.That(default(SurfaceContactPolicy).IsValid,Is.False);
            var value=new SurfaceContactPolicy(15,.2f);Assert.That(value.MaxNormalTiltDegrees,Is.EqualTo(15));Assert.That(value.MaxHeightFraction,Is.EqualTo(.2f));Assert.That(value.AllowsIndependentPlanes,Is.True);
            Assert.Throws<ArgumentOutOfRangeException>(()=>new SurfaceContactPolicy(float.NaN,.1f));Assert.Throws<ArgumentOutOfRangeException>(()=>new SurfaceContactPolicy(90,.1f));Assert.Throws<ArgumentOutOfRangeException>(()=>new SurfaceContactPolicy(15,-.1f));
            using(var rig=new HumanoidTestRig())Assert.Throws<ArgumentException>(()=>new FootStepPlanner(HumanoidMeasurements.Capture(rig.Binding),GaitSettings.Neutral,Input(rig),null,null,default(SurfaceContactPolicy)));
        }
        [TestCase(-.05f,1f/30)] [TestCase(-.05f,1f/60)] [TestCase(-.05f,1f/120)]
        [TestCase(.05f,1f/30)] [TestCase(.05f,1f/60)] [TestCase(.05f,1f/120)]
        public void DifferentHeightsAndNormalsDoNotCauseMarchingOrStretchTheSkeleton(float difference,float dt)
        {
            using(var rig=new HumanoidTestRig(100))
            {
                var m=HumanoidMeasurements.Capture(rig.Binding);var surfaces=Surfaces(rig,m,difference,8);var initial=Input(rig);var root=rig.Root.transform.position;
                var policy=new SurfaceContactPolicy(15,.15f);var limits=new SupportMotionLimits(m.Height*.025f,5,15,Vector3.up);
                using(var driver=new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,initial,null,surfaces,limits,policy))
                {
                    for(int i=0;i<Mathf.CeilToInt(2/dt);i++)
                    {
                        var result=driver.Step(initial,dt);Assert.That(result.Failed,Is.False,result.Reason);Assert.That(result.MaxSegmentError,Is.LessThanOrEqualTo(.001f));Assert.That(result.MaxContactError,Is.LessThanOrEqualTo(.015f));Assert.That(result.MaxSupportPenetration,Is.LessThanOrEqualTo(.01f));
                    }
                    Assert.That(driver.TotalSteps,Is.Zero);Assert.That(driver.LeftFoot.SupportId,Is.EqualTo(7));Assert.That(driver.RightFoot.SupportId,Is.EqualTo(8));
                    Assert.That(Vector3.Angle(driver.LeftFoot.GroundNormal,surfaces.Left.Pose.rotation*Vector3.up),Is.LessThan(.01f));Assert.That(Vector3.Angle(driver.RightFoot.GroundNormal,surfaces.Right.Pose.rotation*Vector3.up),Is.LessThan(.01f));
                    Assert.That(Vector3.Distance(driver.LeftFoot.Position,driver.LeftFoot.SurfacePoint),Is.LessThan(1e-6f));Assert.That(rig.Root.transform.position,Is.EqualTo(root));
                }
            }
        }
        [Test]
        public void HeightAndTiltBeyondTheCapturedPolicyAreRejectedAndBorrowedPoseIsRestored()
        {
            using(var rig=new HumanoidTestRig())
            {
                var m=HumanoidMeasurements.Capture(rig.Binding);var bones=rig.Binding.Bones;var hip=rig.Binding[UHPA.Anatomy.BoneRole.Hips];hip.localRotation*=Quaternion.Euler(1,2,3);var before=hip.localRotation;
                var limits=new SupportMotionLimits(m.Height*.025f,5,30,Vector3.up);var policy=new SurfaceContactPolicy(10,.1f);
                Assert.Throws<InvalidOperationException>(()=>new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,Input(rig),null,Surfaces(rig,m,.2f,0),limits,policy));Assert.That(Quaternion.Angle(hip.localRotation,before),Is.LessThan(.001f));
                Assert.Throws<InvalidOperationException>(()=>new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,Input(rig),null,Surfaces(rig,m,0,20),limits,policy));Assert.That(Quaternion.Angle(hip.localRotation,before),Is.LessThan(.001f));
            }
        }
        [Test]
        public void AnUnreachableRootPoseRollsBackEveryBoneWithoutMovingTheOwnedRoot()
        {
            using(var rig=new HumanoidTestRig())
            {
                var m=HumanoidMeasurements.Capture(rig.Binding);var initial=Input(rig);var surfaces=Surfaces(rig,m,0,5);
                using(var driver=new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,initial,null,surfaces,null,new SurfaceContactPolicy(15,.8f)))
                {
                    Assert.That(driver.Step(initial,.02f).Failed,Is.False);
                    var transforms=new System.Collections.Generic.List<Transform>(rig.Binding.Bones.Values);var positions=new Vector3[transforms.Count];var rotations=new Quaternion[transforms.Count];for(int i=0;i<transforms.Count;i++){positions[i]=transforms[i].localPosition;rotations[i]=transforms[i].localRotation;}
                    rig.Root.transform.position+=Vector3.up*m.MinimumLegReach*.45f;var ownedRoot=rig.Root.transform.position;
                    var input=new HumanoidMotionInput(new Pose(ownedRoot,rig.Root.transform.rotation),Vector3.zero,0,initial.GroundPose,Vector3.up,initial.State);
                    var result=driver.Step(input,.02f);Assert.That(result.Failed,Is.True,"A query envelope is not proof of a reachable complete pose.");Assert.That(rig.Root.transform.position,Is.EqualTo(ownedRoot));
                    for(int i=0;i<transforms.Count;i++){Assert.That(transforms[i].localPosition,Is.EqualTo(positions[i]));Assert.That(Quaternion.Angle(transforms[i].localRotation,rotations[i]),Is.LessThan(.001f));}
                }
            }
        }
        [Test]
        public void OccupiedHandsRemainUntouchedWithDifferentFootNormals()
        {
            using(var rig=new HumanoidTestRig())
            {
                var m=HumanoidMeasurements.Capture(rig.Binding);var initial=Input(rig);var surfaces=Surfaces(rig,m,.05f,8);
                using(var driver=new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,initial,null,surfaces,null,new SurfaceContactPolicy(15,.15f)))
                {
                    var arm=rig.Binding[UHPA.Anatomy.BoneRole.LeftLowerArm];arm.localRotation*=Quaternion.AngleAxis(27,Vector3.up);var rotation=arm.localRotation;var position=arm.localPosition;
                    var input=new HumanoidMotionInput(initial.RootPose,Vector3.zero,0,initial.GroundPose,Vector3.up,new BodyState(LimbAvailability.All,HandMask.Both,0));
                    Assert.That(driver.Step(input,.02f).Failed,Is.False);Assert.That(Quaternion.Angle(rotation,arm.localRotation),Is.LessThan(.001f));Assert.That(arm.localPosition,Is.EqualTo(position));
                }
            }
        }
        [Test]
        public void DisappearingOneOfTwoIndependentSupportsFailsBeforeAnyBoneWrite()
        {
            using(var rig=new HumanoidTestRig())
            {
                var m=HumanoidMeasurements.Capture(rig.Binding);var initial=Input(rig);var surfaces=Surfaces(rig,m,-.05f,8);
                using(var driver=new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,initial,null,surfaces,null,new SurfaceContactPolicy(15,.15f)))
                {
                    Assert.That(driver.Step(initial,.02f).Failed,Is.False);var hip=rig.Binding[UHPA.Anatomy.BoneRole.Hips];var before=hip.localPosition;var rotation=hip.localRotation;
                    surfaces.Right=new SupportFrame(8,1,surfaces.Right.Pose,false);var result=driver.Step(initial,.02f);Assert.That(result.Failed,Is.True);Assert.That(hip.localPosition,Is.EqualTo(before));Assert.That(Quaternion.Angle(hip.localRotation,rotation),Is.LessThan(.001f));
                }
            }
        }
        [Test]
        public void SwingLiftIsNotMisreportedAsTheUnderlyingSurfaceHeight()
        {
            using(var rig=new HumanoidTestRig())
            {
                var m=HumanoidMeasurements.Capture(rig.Binding);var initial=Input(rig);var surfaces=Surfaces(rig,m,0,0);var planner=new FootStepPlanner(m,GaitSettings.Neutral,initial,surfaces,new SupportMotionLimits(m.Height*.025f,5,15,Vector3.up),new SurfaceContactPolicy(15,.15f));bool sawLift=false;
                for(int i=1;i<=70;i++)
                {
                    var velocity=rig.Root.transform.forward*m.MinimumLegReach*.6f;rig.Root.transform.position+=velocity*.02f;var result=planner.Step(Input(rig,velocity),.02f);Assert.That(result.Failed,Is.False,result.Reason);
                    foreach(var foot in new[]{planner.Left,planner.Right})
                    {Assert.That(Mathf.Abs(foot.SurfacePoint.y-initial.GroundPose.position.y),Is.LessThan(1e-5f));Assert.That(Mathf.Abs(foot.LandingPoint.y-initial.GroundPose.position.y),Is.LessThan(1e-5f));if(foot.Planted)Assert.That(foot.SecondsUntilPlant,Is.Zero);else Assert.That(foot.SecondsUntilPlant,Is.GreaterThanOrEqualTo(0));sawLift|=!foot.Planted&&foot.Position.y-foot.SurfacePoint.y>m.MinimumLegReach*.01f;}
                }
                Assert.That(sawLift,Is.True);
            }
        }
    }
}
