using System;
using NUnit.Framework;
using UHPA.Body;
using UHPA.Locomotion;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class SupportTransportTests
    {
        private static HumanoidMotionInput Input(Vector3 velocity,float yaw,SupportTransport transport=default,Vector3? normal=null,Quaternion? root=null)=>new HumanoidMotionInput(new Pose(Vector3.zero,root??Quaternion.identity),velocity,yaw,new Pose(Vector3.zero,Quaternion.identity),normal??Vector3.up,new BodyState(LimbAvailability.All,HandMask.None,0),false,transport);
        [Test]
        public void DefaultTransportIsAnIdentityAndPreservesLegacyMotion()
        {
            var transport=default(SupportTransport);Assert.That(transport.Delta.position,Is.EqualTo(Vector3.zero));Assert.That(Quaternion.Angle(transport.Delta.rotation,Quaternion.identity),Is.LessThan(.001f));
            var input=Input(Vector3.forward,20);Assert.That(input.PlanarVelocity,Is.EqualTo(Vector3.forward));Assert.That(input.YawRate,Is.EqualTo(20));
        }
        [Test]
        public void CarrierVelocityAndYawDoNotBecomeWalkingOrTurningInput()
        {
            var carrier=new SupportTransport(new Pose(Vector3.right*.02f,Quaternion.Euler(0,2,0)),Vector3.right,100);
            var input=Input(Vector3.right+Vector3.down*.3f,100,carrier);
            Assert.That(input.Velocity,Is.EqualTo(Vector3.right+Vector3.down*.3f));Assert.That(input.PlanarVelocity,Is.EqualTo(Vector3.zero));Assert.That(input.YawRate,Is.Zero);
        }
        [Test]
        public void TransformMapsAnExistingWorldPoseInsteadOfRotatingAroundWorldZeroIncorrectly()
        {
            var pivot=new Vector3(10,0,20);var q=Quaternion.Euler(0,90,0);var carrier=new SupportTransport(new Pose(pivot-q*pivot,q),Vector3.zero,0);var pose=new Pose(pivot+Vector3.right,Quaternion.Euler(0,20,0));
            var mapped=carrier.Apply(pose);Assert.That(Vector3.Distance(mapped.position,pivot+Vector3.back),Is.LessThan(1e-5f));Assert.That(Quaternion.Angle(mapped.rotation,Quaternion.Euler(0,110,0)),Is.LessThan(.01f));
        }
        [Test]
        public void NonFiniteAndOverflowingRelativeMotionIsRejected()
        {
            Assert.Throws<ArgumentException>(()=>new SupportTransport(new Pose(Vector3.zero,default),Vector3.zero,0));
            Assert.Throws<ArgumentException>(()=>new SupportTransport(new Pose(Vector3.zero,Quaternion.identity),new Vector3(float.NaN,0,0),0));
            var velocity=new SupportTransport(new Pose(Vector3.zero,Quaternion.identity),Vector3.left*float.MaxValue,0);Assert.Throws<ArgumentException>(()=>Input(Vector3.right*float.MaxValue,0,velocity));
            var yaw=new SupportTransport(new Pose(Vector3.zero,Quaternion.identity),Vector3.zero,-float.MaxValue);Assert.Throws<ArgumentException>(()=>Input(Vector3.zero,float.MaxValue,yaw));
        }
        [Test]
        public void LargeFiniteNormalsAndRotationsAreNormalizedWithoutOverflow()
        {
            var input=Input(Vector3.down,0,default,Vector3.up*1e30f,new Quaternion(0,1e30f,0,1e30f));
            Assert.That(input.PlanarVelocity,Is.EqualTo(Vector3.zero));Assert.That(Vector3.Distance(input.GroundNormal,Vector3.up),Is.LessThan(1e-6f));Assert.That(Quaternion.Angle(input.RootPose.rotation,Quaternion.Euler(0,90,0)),Is.LessThan(.01f));
        }
    }
}
