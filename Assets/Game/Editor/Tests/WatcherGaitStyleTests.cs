using DarkFantasy.Locomotion;
using NUnit.Framework;
using UHPA.Animation;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class WatcherGaitStyleTests
    {
        [Test]
        public void InvalidControlsBecomeFiniteBoundedSettings()
        {
            var v=WatcherGaitStyle.Default;
            v.stride=float.NaN;v.arms=float.PositiveInfinity;v.elbow=-100;v.headTravel=999;
            var result=WatcherGaitStyle.Sanitize(v);
            Assert.That(result.stride,Is.EqualTo(WatcherGaitStyle.Default.stride));
            Assert.That(result.arms,Is.EqualTo(WatcherGaitStyle.Default.arms));
            Assert.That(result.elbow,Is.EqualTo(5));Assert.That(result.headTravel,Is.EqualTo(.15f));
            var settings=result.ToSettings();
            Assert.That(UHPAGaitValidation.Validate(ref settings),Is.Zero);
        }

        [TestCase(-.2f,.2f,1f)]
        [TestCase(.2f,-.2f,-1f)]
        [TestCase(.1f,.1f,0f)]
        public void ArmCounterSwingTracksActualFeet(float left,float right,float expectedSign)
        {
            Assert.That(math.sign(WatcherStyleMotionSource.CounterSwing(left,right,.4f)),Is.EqualTo(expectedSign));
        }

        [Test]
        public void SavedWatcherStyleStraightensSupportAndArmsCounterstep()
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));
            UHPARigData rig=null;
            try
            {
                var anatomy=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                Assert.That(RigBinder.TryBind(root.transform,anatomy,out var binding,out _),Is.True);
                rig=UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(binding));
                var saved=AssetDatabase.LoadAssetAtPath<WatcherGaitProfile>("Assets/Game/Art/Watcher/WatcherGait.asset");
                var source=new WatcherStyleMotionSource(rig,saved.Style);
                var pose=new UHPAPoseInput();float bestExtension=0;int armChecks=0;
                for(int i=0;i<600;i++)
                {
                    source.SetInput(new UHPAGaitInput {
                        RootPosition=new float3(0,0,i/60f),RootRotation=quaternion.identity,
                        ActualVelocity=new float3(0,0,1),GroundPoint=new float3(0,0,i/60f),
                        GroundNormal=new float3(0,1,0),SupportRotation=quaternion.identity,
                        SupportDeltaRotation=quaternion.identity,HasGroundedSample=1,Grounded=1 });
                    source.Fill(ref pose,1f/60);
                    Assert.That(pose.IsFinite,Is.True);
                    if(i<90)continue;
                    var output=source.GaitOutput;
                    if(output.LeftFoot.Planted!=0)
                    {
                        float3 hip=rig.Body.HipsReference+math.rotate(pose.PelvisRotation,rig.Body.LeftLeg.UpperReference-rig.Body.HipsReference)+pose.PelvisOffset;
                        float extension=math.distance(hip,pose.LeftLeg.Position)/rig.Body.LeftLeg.Reach;
                        Assert.That(extension,Is.LessThanOrEqualTo(1.0001f));
                        bestExtension=math.max(bestExtension,extension);
                    }
                    float separation=output.RightFoot.ContactPosition.z-output.LeftFoot.ContactPosition.z;
                    if(math.abs(separation)>.06f)
                    {
                        var carried=math.mul(math.mul(pose.SpineRotation,pose.ChestRotation),pose.PelvisRotation);
                        float l=math.rotate(math.inverse(carried),math.normalize(pose.LeftArm.BendHint)).z;
                        float r=math.rotate(math.inverse(carried),math.normalize(pose.RightArm.BendHint)).z;
                        Assert.That((l-r)*math.sign(separation),Is.GreaterThan(0),"Arm must follow the opposite leading leg");
                        armChecks++;
                    }
                }
                Assert.That(bestExtension,Is.GreaterThan(.985f),"Support leg must approach extension within the cycle");
                Assert.That(armChecks,Is.GreaterThan(100));
            }
            finally {if(rig!=null)UHPARigDataRegistry.Release(rig);Object.DestroyImmediate(root);}
        }

        [Test]
        public void LiveStyleChangesPreservePhaseAndProduceFiniteWatcherPoses()
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));
            UHPARigData rig=null;
            try
            {
                var profile=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                Assert.That(RigBinder.TryBind(root.transform,profile,out var binding,out _),Is.True);
                rig=UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(binding));
                var source=new WatcherStyleMotionSource(rig,WatcherGaitStyle.Default);
                var pose=new UHPAPoseInput();
                for(int i=0;i<180;i++)
                {
                    source.SetInput(new UHPAGaitInput {
                        RootPosition=new float3(0,0,i/60f),RootRotation=quaternion.identity,
                        ActualVelocity=new float3(0,0,1),GroundPoint=new float3(0,0,i/60f),
                        GroundNormal=new float3(0,1,0),SupportRotation=quaternion.identity,
                        SupportDeltaRotation=quaternion.identity,HasGroundedSample=1,Grounded=1 });
                    if(i==90)
                    {
                        float phase=source.Phase;var style=WatcherGaitStyle.Default;
                        style.arms=45;style.asymmetry=-.3f;style.shoulderTilt=8;style.lift=.18f;
                        source.SetStyle(style);
                        Assert.That(source.Phase,Is.EqualTo(phase),"A slider must not restart the step");
                    }
                    source.Fill(ref pose,1f/60);
                    Assert.That(pose.IsFinite,Is.True);
                }
            }
            finally {if(rig!=null)UHPARigDataRegistry.Release(rig);Object.DestroyImmediate(root);}
        }
    }
}
