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
        public void LeavingRaisedSurfaceDoesNotDropTheAnkleInOneFrame()
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);var step=GameObject.CreatePrimitive(PrimitiveType.Cube);
            UHPARigData rig=null;
            try
            {
                var anatomy=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                RigBinder.TryBind(root.transform,anatomy,out var binding,out _);rig=UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(binding));
                var leg=rig.Body.LeftLeg;
                floor.transform.position=new Vector3(100,-.1f,100);floor.transform.localScale=new Vector3(4,.2f,4);
                step.transform.position=new Vector3(100,.075f,100);step.transform.localScale=new Vector3(3,.15f,3);Physics.SyncTransforms();
                var input=new UHPAGaitInput{RootPosition=new float3(100,0,100),RootRotation=quaternion.identity};
                var probe=new WatcherGroundProbe(root.transform,~0);
                var pose=new UHPALimbTarget{Position=leg.EndReference,Rotation=leg.EndRotationInRoot,Weight=1};
                probe.Conform(ref pose,leg,input,true,1f/60);float before=pose.Position.y;
                step.SetActive(false);Physics.SyncTransforms();
                pose.Position=leg.EndReference;probe.Conform(ref pose,leg,input,false,1f/60);
                Assert.That(before-pose.Position.y,Is.InRange(0,.03f));
                Assert.That(FootClearance.MinimumHeight(input.RootPosition+pose.Position,pose.Rotation,leg,.3f,input.RootPosition,new float3(0,1,0)),Is.GreaterThanOrEqualTo(.0035f));
            }
            finally{if(rig!=null)UHPARigDataRegistry.Release(rig);Object.DestroyImmediate(root);Object.DestroyImmediate(floor);Object.DestroyImmediate(step);}
        }

        [Test]
        public void HeelStillClearsLedgeWhenCentreRayHasNoSurface()
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));
            var ledge=GameObject.CreatePrimitive(PrimitiveType.Cube);UHPARigData rig=null;
            try
            {
                var anatomy=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                RigBinder.TryBind(root.transform,anatomy,out var binding,out _);rig=UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(binding));
                var leg=rig.Body.LeftLeg;var origin=new float3(100,2,100);
                var heel=origin+leg.EndReference+FootClearance.SoleOffset(leg,.3f,0);
                ledge.transform.position=new Vector3(heel.x,2.05f,heel.z-.02f);
                ledge.transform.localScale=new Vector3(2,.1f,.08f);Physics.SyncTransforms();
                var probe=new WatcherGroundProbe(root.transform,~0);
                Assert.That(probe.Sample(origin+leg.ContactReference).Valid,Is.Zero,"Regression requires a missed centre ray");
                var pose=new UHPALimbTarget{Position=leg.EndReference,Rotation=leg.EndRotationInRoot,Weight=1};
                var input=new UHPAGaitInput{RootPosition=origin,RootRotation=quaternion.identity};
                probe.Conform(ref pose,leg,input,false);
                Assert.That(FootClearance.MinimumHeight(origin+pose.Position,pose.Rotation,leg,.3f,
                    new float3(100,2.1f,100),new float3(0,1,0)),Is.GreaterThanOrEqualTo(.0035f));
            }
            finally{if(rig!=null)UHPARigDataRegistry.Release(rig);Object.DestroyImmediate(root);Object.DestroyImmediate(ledge);}
        }

        [Test]
        public void StairEdgeUsesWholeSoleClearance()
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);var step=GameObject.CreatePrimitive(PrimitiveType.Cube);
            UHPARigData rig=null;
            try
            {
                var anatomy=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                RigBinder.TryBind(root.transform,anatomy,out var binding,out _);rig=UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(binding));
                var leg=rig.Body.LeftLeg;var origin=new float3(100,0,100);
                floor.transform.position=new Vector3(100,-.1f,100);floor.transform.localScale=new Vector3(4,.2f,4);
                var toe=origin+leg.EndReference+FootClearance.SoleOffset(leg,.3f,1);
                step.transform.position=new Vector3(toe.x,.075f,toe.z+.015f);step.transform.localScale=new Vector3(2,.15f,.08f);
                Physics.SyncTransforms();
                var pose=new UHPALimbTarget{Position=leg.EndReference,Rotation=leg.EndRotationInRoot,Weight=1};
                var input=new UHPAGaitInput{RootPosition=origin,RootRotation=quaternion.identity};
                new WatcherGroundProbe(root.transform,~0).Conform(ref pose,leg,input,false);
                float min=FootClearance.MinimumHeight(origin+pose.Position,pose.Rotation,leg,.3f,new float3(100,.15f,100),new float3(0,1,0));
                Assert.That(min,Is.GreaterThanOrEqualTo(.0035f),"A riser under the toe must clear the complete sole");
            }
            finally{if(rig!=null)UHPARigDataRegistry.Release(rig);Object.DestroyImmediate(root);Object.DestroyImmediate(floor);Object.DestroyImmediate(step);}
        }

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
