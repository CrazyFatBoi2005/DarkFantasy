using System;
using NUnit.Framework;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class SupportProbeTests
    {
        private static SupportProbeRequest Request(Vector3? joint=null,Vector3? candidate=null,Vector3? offset=null,float minimum=0,float maximum=1.5f,float slope=30)=>
            new SupportProbeRequest(joint??Vector3.up,candidate??Vector3.zero,Quaternion.identity,offset??Vector3.zero,Vector3.up,1,1,minimum,maximum,slope);
        private static SupportHit Hit(Vector3? point=null,Vector3? normal=null)=>new SupportHit(new SupportFrame(9,1,new Pose(Vector3.zero,Quaternion.identity)),point??Vector3.zero,normal??Vector3.up);
        [Test]
        public void FlatProbeReturnsSurfaceContactAndJointPose()
        {
            var request=Request();var result=SupportProbeValidator.Evaluate(request,Hit());
            Assert.That(result.Succeeded,Is.True,result.Failure.ToString());Assert.That(result.ContactPose.position,Is.EqualTo(Vector3.zero));Assert.That(result.JointPose.position,Is.EqualTo(Vector3.zero));
            Assert.That(request.RayOrigin,Is.EqualTo(Vector3.up));Assert.That(request.RayDirection,Is.EqualTo(Vector3.down));Assert.That(request.RayDistance,Is.EqualTo(2));
        }
        [Test]
        public void ReachUsesTheCalibratedSoleOffsetRatherThanTheFloorPoint()
        {
            var bare=SupportProbeValidator.Evaluate(Request(maximum:.95f),Hit());Assert.That(bare.Failure,Is.EqualTo(SupportProbeFailure.OutOfReach));
            var offset=SupportProbeValidator.Evaluate(Request(offset:Vector3.down*.1f,maximum:.95f),Hit());Assert.That(offset.Succeeded,Is.True,offset.Failure.ToString());
            Assert.That(Vector3.Distance(offset.JointPose.position,Vector3.up*.1f),Is.LessThan(1e-6f));
        }
        [Test]
        public void SurfaceNormalChangesTheContactOrientationAndOffset()
        {
            var normal=Quaternion.Euler(20,0,0)*Vector3.up;var result=SupportProbeValidator.Evaluate(Request(offset:Vector3.down*.1f),Hit(normal:normal));
            Assert.That(result.Succeeded,Is.True,result.Failure.ToString());
            Assert.That(Vector3.Angle(result.ContactPose.rotation*Vector3.up,normal),Is.LessThan(.01f));
            Assert.That(Vector3.Distance(result.JointPose.position,normal*.1f),Is.LessThan(1e-5f));
        }
        [Test]
        public void ArbitraryBoneAxesKeepTheCalibratedSoleDirection()
        {
            var rotation=Quaternion.Euler(0,0,-90);var normal=Quaternion.Euler(20,0,0)*Vector3.up;
            var request=new SupportProbeRequest(Vector3.up,Vector3.zero,rotation,Vector3.right*.1f,Vector3.up,1,1,0,1.5f,30);
            var result=SupportProbeValidator.Evaluate(request,Hit(normal:normal));Assert.That(result.Succeeded,Is.True,result.Failure.ToString());
            Assert.That(Vector3.Distance(result.JointPose.position,normal*.1f),Is.LessThan(1e-5f));
            Assert.That(Vector3.Angle(result.ContactPose.rotation*Vector3.right,-normal),Is.LessThan(.01f),"The bone's calibrated right axis is the sole direction here; local Y is not assumed.");
        }
        [Test]
        public void ASteepNearestSurfaceIsRejected()
        {
            var result=SupportProbeValidator.Evaluate(Request(slope:15),Hit(normal:Quaternion.Euler(30,0,0)*Vector3.up));Assert.That(result.Failure,Is.EqualTo(SupportProbeFailure.TooSteep));
        }
        [Test]
        public void AHitOutsideTheProbeOrOffItsRayIsNotTrusted()
        {
            Assert.That(SupportProbeValidator.Evaluate(Request(),Hit(point:Vector3.down*2)).Failure,Is.EqualTo(SupportProbeFailure.OutsideProbe));
            Assert.That(SupportProbeValidator.Evaluate(Request(),Hit(point:Vector3.right*.1f)).Failure,Is.EqualTo(SupportProbeFailure.OutsideProbe));
        }
        [Test]
        public void MinimumAndMaximumReachBothMatter()
        {
            Assert.That(SupportProbeValidator.Evaluate(Request(joint:Vector3.up*.2f,minimum:.5f),Hit()).Failure,Is.EqualTo(SupportProbeFailure.OutOfReach));
            Assert.That(SupportProbeValidator.Evaluate(Request(joint:Vector3.up*2,maximum:1),Hit()).Failure,Is.EqualTo(SupportProbeFailure.OutOfReach));
        }
        [Test]
        public void DefaultAndMalformedMeasurementsCannotReportSuccess()
        {
            Assert.That(default(SupportProbeResult).Succeeded,Is.False);
            Assert.That(SupportProbeValidator.Evaluate(default,Hit()).Failure,Is.EqualTo(SupportProbeFailure.InvalidRequest));
            Assert.That(SupportProbeValidator.Evaluate(Request(),Hit(normal:Vector3.zero)).Failure,Is.EqualTo(SupportProbeFailure.InvalidHit));
            Assert.That(SupportProbeValidator.Evaluate(Request(),Hit(point:new Vector3(float.NaN,0,0))).Failure,Is.EqualTo(SupportProbeFailure.InvalidHit));
            Assert.That(SupportProbeValidator.Evaluate(Request(),default).Failure,Is.EqualTo(SupportProbeFailure.UnavailableSurface));
            Assert.That(SupportProbeResult.Rejected(SupportProbeFailure.None).Succeeded,Is.False);
        }
        [Test]
        public void ALongReachCannotRelaxMembershipOfAShortProbe()
        {
            Assert.That(SupportProbeValidator.Evaluate(Request(maximum:1e20f),Hit(point:Vector3.right*.1f)).Failure,Is.EqualTo(SupportProbeFailure.OutsideProbe));
        }
        [Test]
        public void ALongProbeCannotRelaxTheLimbReachLimit()
        {
            var request=new SupportProbeRequest(Vector3.up,Vector3.zero,Quaternion.identity,Vector3.zero,Vector3.up,1e6f,1e6f,0,.5f,30);
            Assert.That(SupportProbeValidator.Evaluate(request,Hit()).Failure,Is.EqualTo(SupportProbeFailure.OutOfReach));
        }
        [Test]
        public void RequestRejectsInvalidBoundsAndOverflowingEndpoints()
        {
            Assert.Throws<ArgumentException>(()=>Request(candidate:new Vector3(float.NaN,0,0)));
            Assert.Throws<ArgumentException>(()=>Request(minimum:2,maximum:1));
            Assert.Throws<ArgumentException>(()=>new SupportProbeRequest(Vector3.up,new Vector3(0,float.MaxValue,0),Quaternion.identity,Vector3.zero,Vector3.up,float.MaxValue,1,0,2,30));
        }
    }
}
