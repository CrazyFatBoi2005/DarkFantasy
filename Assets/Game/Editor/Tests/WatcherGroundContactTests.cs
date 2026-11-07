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
    public sealed class WatcherGroundContactTests
    {
        [Test]
        public void ProbeFindsSeparateSurfacesAndIgnoresOwnCollider()
        {
            var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);
            var raised=GameObject.CreatePrimitive(PrimitiveType.Cube);
            var owner=GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                ground.transform.position=new Vector3(100,-.1f,100);ground.transform.localScale=new Vector3(.8f,.2f,.8f);
                raised.transform.position=new Vector3(101,0,100);raised.transform.localScale=new Vector3(.8f,.4f,.8f);
                owner.transform.position=new Vector3(100,.2f,100);owner.transform.localScale=Vector3.one*.2f;
                Physics.SyncTransforms();
                var probe=new WatcherGroundProbe(owner.transform,~0);
                var a=probe.Sample(new Vector3(100,0,100));var b=probe.Sample(new Vector3(101,0,100));
                Assert.That(a.Valid,Is.EqualTo(1));Assert.That(a.Point.y,Is.EqualTo(0).Within(.001f));
                Assert.That(b.Valid,Is.EqualTo(1));Assert.That(b.Point.y,Is.EqualTo(.2f).Within(.001f));
                Assert.That(probe.Sample(new Vector3(110,0,100)).Valid,Is.Zero);
            }
            finally {Object.DestroyImmediate(ground);Object.DestroyImmediate(raised);Object.DestroyImmediate(owner);}
        }

        [Test]
        public void SavedGaitKeepsCalibratedSolesAboveFloorWithoutPelvisSteps()
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));
            var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);
            UHPARigData rig=null;
            try
            {
                ground.transform.position=new Vector3(100,-.1f,105);ground.transform.localScale=new Vector3(5,.2f,20);Physics.SyncTransforms();
                var anatomy=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                RigBinder.TryBind(root.transform,anatomy,out var binding,out _);
                rig=UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(binding));
                Assert.That(rig.Bones[(int)BoneRole.LeftFoot].HasSole,Is.EqualTo(1));
                var source=new WatcherStyleMotionSource(rig,AssetDatabase.LoadAssetAtPath<WatcherGaitProfile>("Assets/Game/Art/Watcher/WatcherGait.asset").Style);
                source.GroundProbe=new WatcherGroundProbe(root.transform,~0);
                float previous=0,maxDelta=0;
                for(int i=0;i<480;i++)
                {
                    var pos=new float3(100,0,100+i/60f);
                    source.SetInput(new UHPAGaitInput {RootPosition=pos,RootRotation=quaternion.identity,
                        ActualVelocity=new float3(0,0,1),GroundPoint=pos,GroundNormal=new float3(0,1,0),
                        SupportRotation=quaternion.identity,SupportDeltaRotation=quaternion.identity,HasGroundedSample=1,Grounded=1});
                    var pose=new UHPAPoseInput();source.Fill(ref pose,1f/60);
                    Assert.That(pose.IsFinite,Is.True);
                    Assert.That(FootClearance.MinimumHeight(pos+pose.LeftLeg.Position,pose.LeftLeg.Rotation,rig.Body.LeftLeg,.2f,pos,new float3(0,1,0)),Is.GreaterThanOrEqualTo(.0035f));
                    Assert.That(FootClearance.MinimumHeight(pos+pose.RightLeg.Position,pose.RightLeg.Rotation,rig.Body.RightLeg,.2f,pos,new float3(0,1,0)),Is.GreaterThanOrEqualTo(.0035f));
                    if(i>120)maxDelta=math.max(maxDelta,math.abs(pose.PelvisOffset.y-previous));
                    previous=pose.PelvisOffset.y;
                }
                TestContext.WriteLine("Maximum 60 Hz pelvis delta: "+maxDelta);
                Assert.That(maxDelta,Is.LessThan(.015f),"A foot transition must not jerk the pelvis vertically");
            }
            finally {if(rig!=null)UHPARigDataRegistry.Release(rig);Object.DestroyImmediate(root);Object.DestroyImmediate(ground);}
        }
    }
}
