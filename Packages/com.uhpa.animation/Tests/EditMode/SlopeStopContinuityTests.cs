using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Contacts;
using UHPA.Locomotion;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class SlopeStopContinuityTests
    {
        private sealed class Slope:ISupportQuery
        {
            public SupportFrame Frame;
            public bool TryGetFrame(ulong id,out SupportFrame value){value=Frame;return id==Frame.Id;}
            public SupportProbeResult Probe(in SupportProbeRequest request)
            {
                var normal=Frame.Pose.rotation*Vector3.up;float t=Vector3.Dot(normal,Frame.Pose.position-request.RayOrigin)/Vector3.Dot(normal,request.RayDirection);
                return SupportProbeValidator.Evaluate(request,new SupportHit(Frame,request.RayOrigin+request.RayDirection*t,normal));
            }
        }
        [TestCase(1f/30,.13f)] [TestCase(1f/30,.19f)] [TestCase(1f/30,.31f)]
        [TestCase(1f/60,.13f)] [TestCase(1f/60,.19f)] [TestCase(1f/60,.31f)]
        [TestCase(1f/120,.13f)] [TestCase(1f/120,.19f)] [TestCase(1f/120,.31f)]
        public void StoppingAtDifferentRunPhasesDoesNotMakeThePelvisJumpOnADownhillPlane(float dt,float stopAfter)
        {
            using(var rig=new HumanoidTestRig(100))
            {
                rig.Root.transform.rotation=Quaternion.identity;var m=HumanoidMeasurements.Capture(rig.Binding);var origin=rig.Root.transform.position;var slope=new Slope{Frame=new SupportFrame(7,1,new Pose(origin,Quaternion.Euler(8,0,0)))};
                HumanoidMotionInput Input(Vector3 velocity)=>new HumanoidMotionInput(new Pose(rig.Root.transform.position,rig.Root.transform.rotation),velocity,0,new Pose(rig.Root.transform.position,Quaternion.identity),Vector3.up,new BodyState(LimbAvailability.All,HandMask.None,0),true);
                using(var driver=new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,Input(Vector3.zero),null,slope,null,new SurfaceContactPolicy(15,.2f)))
                {
                    Assert.That(driver.Step(Input(Vector3.zero),.02f).Failed,Is.False);var previousHip=rig.Binding[BoneRole.Hips].position;var previousRoot=rig.Root.transform.position;
                    for(int i=1;i<=Mathf.CeilToInt(3/dt);i++)
                    {
                        float seconds=i*dt;float runSpeed=Mathf.Min(m.MinimumLegReach*1.4f,m.Height*.65f);float travel=Mathf.Clamp(seconds-1,0,stopAfter)*runSpeed;rig.Root.transform.position=origin+new Vector3(0,-Mathf.Tan(8*Mathf.Deg2Rad)*travel,travel);
                        var result=driver.Step(Input((rig.Root.transform.position-previousRoot)/dt),dt);Assert.That(result.Failed,Is.False,"t="+seconds+" "+result.Reason);
                        var hip=rig.Binding[BoneRole.Hips].position;Assert.That(Vector3.Distance(hip,previousHip)/m.Height,Is.LessThanOrEqualTo(.025f),"t="+seconds);previousHip=hip;previousRoot=rig.Root.transform.position;
                    }
                }
            }
        }
    }
}
