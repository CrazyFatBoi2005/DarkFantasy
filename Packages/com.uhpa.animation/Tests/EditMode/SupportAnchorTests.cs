using System;
using NUnit.Framework;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class SupportAnchorTests
    {
        private static SupportFrame Frame(Vector3 position,Quaternion rotation,ulong id=7,uint revision=1,bool available=true)=>new SupportFrame(id,revision,new Pose(position,rotation),available);
        private static SupportMotionLimits Limits(float distance=.05f,float rotation=10,float tilt=30)=>new SupportMotionLimits(distance,rotation,tilt,Vector3.up);
        private static SupportAnchor Anchor(Vector3 contact=default,SupportMotionLimits? limits=null)
        {
            SupportAnchor anchor;SupportFailure failure;
            Assert.That(SupportAnchor.TryCapture(Frame(Vector3.zero,Quaternion.identity),new Pose(contact,Quaternion.identity),Vector3.up,limits??Limits(),out anchor,out failure),Is.True,failure.ToString());
            return anchor;
        }
        [Test]
        public void RepeatedStationaryFramesDoNotIntegrateDrift()
        {
            var anchor=Anchor(new Vector3(.2f,0,.1f));var expected=anchor.LastPose;
            for(int i=0;i<10000;i++)Assert.That(anchor.Resolve(Frame(Vector3.zero,Quaternion.identity),.02f).Succeeded,Is.True);
            Assert.That(Vector3.Distance(anchor.LastPose.position,expected.position),Is.LessThan(1e-6f));
            Assert.That(Quaternion.Angle(anchor.LastPose.rotation,expected.rotation),Is.LessThan(.001f));
        }
        [Test]
        public void TranslationPreservesTheLocalContactAndReportsVelocity()
        {
            var anchor=Anchor(new Vector3(.2f,0,.1f));var result=anchor.Resolve(Frame(Vector3.right*.02f,Quaternion.identity),.02f);
            Assert.That(result.Succeeded&&result.Applied,Is.True);
            Assert.That(Vector3.Distance(result.Pose.position,new Vector3(.22f,0,.1f)),Is.LessThan(1e-6f));
            Assert.That(Vector3.Distance(result.PointVelocity,Vector3.right),Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(result.PointDelta,Vector3.right*.02f),Is.LessThan(1e-6f));
        }
        [Test]
        public void YawAroundAnOffsetPivotReturnsAnExactWorldMapping()
        {
            var origin=new Vector3(10,0,20);SupportAnchor anchor;SupportFailure failure;
            Assert.That(SupportAnchor.TryCapture(Frame(origin,Quaternion.identity),new Pose(origin+Vector3.right,Quaternion.Euler(0,25,0)),Vector3.up,Limits(3,120),out anchor,out failure),Is.True);
            var rotation=Quaternion.Euler(0,90,0);var result=anchor.Resolve(Frame(origin,rotation),1);
            Assert.That(result.Succeeded,Is.True,result.Failure.ToString());
            Assert.That(Vector3.Distance(result.Pose.position,origin+rotation*Vector3.right),Is.LessThan(1e-5f));
            var body=new Vector3(12,1,21);
            Assert.That(Vector3.Distance(result.SupportDelta.position+result.SupportDelta.rotation*body,origin+rotation*(body-origin)),Is.LessThan(1e-5f));
            Assert.That(Quaternion.Angle(result.Pose.rotation,rotation*Quaternion.Euler(0,25,0)),Is.LessThan(.01f));
            Assert.That(Vector3.Distance(result.AngularVelocity,Vector3.up*Mathf.PI*.5f),Is.LessThan(1e-5f));
        }
        [TestCase(1f/30)] [TestCase(1f/60)] [TestCase(1f/120)]
        public void CombinedTranslationYawAndReversalRetainTheOriginalLocalPoint(float dt)
        {
            var local=new Vector3(.2f,0,.1f);var anchor=Anchor(local);float t=0;
            for(int i=0;i<Mathf.CeilToInt(6/dt);i++)
            {
                t+=dt;float phase=t<=3?t:6-t;var rotation=Quaternion.Euler(0,phase*20,0);var position=new Vector3(phase*.1f,0,0);
                var result=anchor.Resolve(Frame(position,rotation),dt);
                Assert.That(result.Succeeded,Is.True,result.Failure.ToString());
                Assert.That(Vector3.Distance(result.Pose.position,position+rotation*local),Is.LessThan(1e-5f));
                Assert.That(Vector3.Angle(result.Normal,Vector3.up),Is.LessThan(.001f));
            }
        }
        [TestCase(false)] [TestCase(true)]
        public void LostOrRecreatedSupportCannotConsumeTheLastValidContact(bool recreated)
        {
            var anchor=Anchor(Vector3.right*.2f);var before=anchor.LastPose;
            var frame=recreated?Frame(Vector3.right*.01f,Quaternion.identity,7,2):Frame(Vector3.zero,Quaternion.identity,7,1,false);
            var failed=anchor.Resolve(frame,.02f);
            Assert.That(failed.Succeeded,Is.False);Assert.That(failed.Applied,Is.False);
            Assert.That(failed.Failure,Is.EqualTo(recreated?SupportFailure.IdentityChanged:SupportFailure.Unavailable));
            Assert.That(failed.Pose.position,Is.EqualTo(before.position));Assert.That(anchor.LastPose.position,Is.EqualTo(before.position));
            Assert.That(anchor.Resolve(Frame(Vector3.right*.01f,Quaternion.identity),.02f).Succeeded,Is.True);
        }
        [Test]
        public void TeleportIsRejectedWithoutPoisoningTheFollowingValidFrame()
        {
            var anchor=Anchor();var failed=anchor.Resolve(Frame(Vector3.right*10,Quaternion.identity),.02f);
            Assert.That(failed.Failure,Is.EqualTo(SupportFailure.TranslationDiscontinuity));Assert.That(anchor.LastPose.position,Is.EqualTo(Vector3.zero));
            Assert.That(anchor.Resolve(Frame(Vector3.right*.01f,Quaternion.identity),.02f).Succeeded,Is.True);
        }
        [Test]
        public void ExcessiveRotationAndTiltAreDifferentFailures()
        {
            var anchor=Anchor();Assert.That(anchor.Resolve(Frame(Vector3.zero,Quaternion.Euler(0,45,0)),.02f).Failure,Is.EqualTo(SupportFailure.RotationDiscontinuity));
            var tilted=Anchor(default,Limits(.05f,90,20));Assert.That(tilted.Resolve(Frame(Vector3.zero,Quaternion.Euler(35,0,0)),.02f).Failure,Is.EqualTo(SupportFailure.TiltExceeded));
            Assert.That(tilted.LastPose.position,Is.EqualTo(Vector3.zero));
        }
        [Test]
        public void PausedResolveDoesNotQueryOrConsumeTheSupportFrame()
        {
            var anchor=Anchor();var source=new Source{Value=Frame(Vector3.right*50,Quaternion.identity)};
            var paused=anchor.Resolve(source,0);
            Assert.That(paused.Succeeded,Is.True);Assert.That(paused.Applied,Is.False);Assert.That(source.Calls,Is.Zero);
            Assert.That(paused.PointDelta,Is.EqualTo(Vector3.zero));Assert.That(anchor.LastPose.position,Is.EqualTo(Vector3.zero));
            Assert.That(anchor.Resolve(source,.02f).Failure,Is.EqualTo(SupportFailure.TranslationDiscontinuity));Assert.That(source.Calls,Is.EqualTo(1));
        }
        [TestCase(-1f)] [TestCase(float.NaN)] [TestCase(float.PositiveInfinity)]
        public void InvalidTimeDoesNotChangeState(float dt)
        {
            var anchor=Anchor();Assert.That(anchor.Resolve(Frame(Vector3.right*.01f,Quaternion.identity),dt).Failure,Is.EqualTo(SupportFailure.InvalidDeltaTime));
            Assert.That(anchor.LastPose.position,Is.EqualTo(Vector3.zero));
        }
        [Test]
        public void NonFiniteAndZeroRotationsAreRejectedAtCaptureAndResolve()
        {
            SupportAnchor anchor;SupportFailure failure;
            Assert.That(SupportAnchor.TryCapture(Frame(new Vector3(float.NaN,0,0),Quaternion.identity),new Pose(Vector3.zero,Quaternion.identity),Vector3.up,Limits(),out anchor,out failure),Is.False);
            Assert.That(failure,Is.EqualTo(SupportFailure.InvalidFrame));Assert.That(anchor,Is.Null);
            var valid=Anchor();Assert.That(valid.Resolve(Frame(Vector3.zero,default),.02f).Failure,Is.EqualTo(SupportFailure.InvalidFrame));
            Assert.That(valid.LastPose.position,Is.EqualTo(Vector3.zero));
        }
        [Test]
        public void InvalidNormalContactAndDefaultLimitsAreRejected()
        {
            SupportAnchor anchor;SupportFailure failure;
            var frame=Frame(Vector3.zero,Quaternion.identity);var pose=new Pose(Vector3.zero,Quaternion.identity);
            Assert.That(SupportAnchor.TryCapture(frame,pose,Vector3.zero,Limits(),out anchor,out failure),Is.False);Assert.That(failure,Is.EqualTo(SupportFailure.InvalidContact));
            Assert.That(SupportAnchor.TryCapture(frame,new Pose(new Vector3(float.PositiveInfinity,0,0),Quaternion.identity),Vector3.up,Limits(),out anchor,out failure),Is.False);
            Assert.That(SupportAnchor.TryCapture(frame,pose,Vector3.up,default,out anchor,out failure),Is.False);Assert.That(failure,Is.EqualTo(SupportFailure.InvalidLimits));
        }
        [Test]
        public void FiniteHugeQuaternionIsNormalizedWithoutOverflow()
        {
            SupportAnchor anchor;SupportFailure failure;
            var q=new Quaternion(0,1e30f,0,1e30f);var frame=Frame(Vector3.zero,q);
            Assert.That(SupportAnchor.TryCapture(frame,new Pose(Vector3.right,q),Vector3.up*1e30f,Limits(),out anchor,out failure),Is.True,failure.ToString());
            var result=anchor.Resolve(frame,.02f);Assert.That(result.Succeeded,Is.True,result.Failure.ToString());
            Assert.That(Quaternion.Angle(result.Pose.rotation,Quaternion.Euler(0,90,0)),Is.LessThan(.01f));
            Assert.That(Vector3.Distance(result.Pose.position,Vector3.right),Is.LessThan(1e-5f));
        }
        [Test]
        public void DerivedInfiniteVelocityIsRejectedBeforeStateChanges()
        {
            var anchor=Anchor();var failed=anchor.Resolve(Frame(Vector3.right*.01f,Quaternion.identity),float.Epsilon);
            Assert.That(failed.Failure,Is.EqualTo(SupportFailure.NonFiniteMotion));Assert.That(anchor.LastPose.position,Is.EqualTo(Vector3.zero));
        }
        [Test]
        public void OverflowInDerivedLocalCoordinatesCannotCreateAnAnchor()
        {
            SupportAnchor anchor;SupportFailure failure;
            var frame=Frame(Vector3.zero,Quaternion.Euler(0,45,0));
            Assert.That(SupportAnchor.TryCapture(frame,new Pose(new Vector3(float.MaxValue,0,float.MaxValue),Quaternion.identity),Vector3.up,Limits(),out anchor,out failure),Is.False);
            Assert.That(failure,Is.EqualTo(SupportFailure.InvalidContact));Assert.That(anchor,Is.Null);
        }
        [Test]
        public void DefaultResolutionCannotReportASuccessfulInvalidPose()
        {
            var result=default(SupportResolution);Assert.That(result.Succeeded,Is.False);Assert.That(result.Applied,Is.False);Assert.That(result.Failure,Is.EqualTo(SupportFailure.InvalidFrame));
        }
        [Test]
        public void AnchorRetainsItsCapturedLimitsAndMissingProviderCannotMoveIt()
        {
            var limits=Limits();var anchor=Anchor(default,limits);limits=Limits(100,180,90);
            Assert.That(anchor.Resolve(Frame(Vector3.right*2,Quaternion.identity),.02f).Failure,Is.EqualTo(SupportFailure.TranslationDiscontinuity));
            Assert.That(anchor.Resolve((ISupportFrameSource)null,.02f).Failure,Is.EqualTo(SupportFailure.Unavailable));Assert.That(anchor.LastPose.position,Is.EqualTo(Vector3.zero));
        }
        [Test]
        public void TwoFeetRemainIndependentOnTheSameSupport()
        {
            var left=Anchor(Vector3.left*.2f,Limits(.2f,30));var right=Anchor(Vector3.right*.2f,Limits(.2f,30));
            var frame=Frame(Vector3.forward*.01f,Quaternion.Euler(0,15,0));var a=left.Resolve(frame,.02f);var b=right.Resolve(frame,.02f);
            Assert.That(a.Succeeded&&b.Succeeded,Is.True);Assert.That(Vector3.Distance(a.Pose.position,b.Pose.position),Is.EqualTo(.4f).Within(1e-5f));
            Assert.That(Vector3.Distance(a.PointVelocity,b.PointVelocity),Is.GreaterThan(.1f));
        }
        private sealed class Source:ISupportFrameSource
        {
            public SupportFrame Value;public int Calls;
            public bool TryGetFrame(ulong id,out SupportFrame frame){Calls++;frame=Value;return Value.Available;}
        }
    }
}
