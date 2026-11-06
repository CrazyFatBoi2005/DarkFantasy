using System.Linq;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Locomotion;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class HumanoidLocomotionTests
    {
        private static HumanoidMotionInput Input(HumanoidTestRig rig, Vector3 velocity, Vector3 ground, LimbAvailability limbs=LimbAvailability.All, HandMask occupied=HandMask.None) =>
            new HumanoidMotionInput(new Pose(rig.Root.transform.position,rig.Root.transform.rotation),velocity,0,new Pose(ground,Quaternion.identity),Vector3.up,new BodyState(limbs,occupied,0));
        [Test]
        public void LongIdleDoesNotAccumulateBoneRotationOrMoveTheRoot()
        {
            using(var rig=new HumanoidTestRig())
            using(var driver=new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,Input(rig,Vector3.zero,rig.Root.transform.position)))
            {
                var idle=Input(rig,Vector3.down*.3f,rig.Root.transform.position);
                Assert.That(driver.Step(idle,.02f).Failed,Is.False);
                var rotations=rig.Binding.Bones.ToDictionary(p=>p.Key,p=>p.Value.localRotation);
                var positions=rig.Binding.Bones.ToDictionary(p=>p.Key,p=>p.Value.localPosition);
                var root=rig.Root.transform.position;
                string profile=JsonUtility.ToJson(rig.Definition);
                for(int i=0;i<3000;i++) Assert.That(driver.Step(idle,.02f).Failed,Is.False);
                foreach(var p in rig.Binding.Bones)
                {
                    Assert.That(Quaternion.Angle(rotations[p.Key],p.Value.localRotation),Is.LessThan(.001f),p.Key.ToString());
                    Assert.That(Vector3.Distance(positions[p.Key],p.Value.localPosition),Is.LessThan(1e-6f),p.Key.ToString());
                }
                Assert.That(rig.Root.transform.position,Is.EqualTo(root));
                Assert.That(JsonUtility.ToJson(rig.Definition),Is.EqualTo(profile));
            }
        }
        [TestCase(1f/30)] [TestCase(1f/60)] [TestCase(1f/120)]
        public void WalkAndStopPreservesLengthsContactsAndControllerOwnership(float dt)
        {
            using(var rig=new HumanoidTestRig(100))
            using(var driver=new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,Input(rig,Vector3.zero,rig.Root.transform.position)))
            {
                var ground=rig.Root.transform.position;
                float reach=driver.Measurements.MinimumLegReach;
                int steps=0;
                for(int i=0;i<Mathf.CeilToInt(6/dt);i++)
                {
                    var velocity=i*dt<3?rig.Root.transform.forward*reach*.6f:Vector3.zero;
                    rig.Root.transform.position+=velocity*dt;
                    var before=rig.Root.transform.position;
                    var result=driver.Step(Input(rig,velocity,ground),dt);
                    Assert.That(result.Failed,Is.False,result.Reason);
                    Assert.That(result.MaxSegmentError,Is.LessThanOrEqualTo(.001f));
                    Assert.That(result.MaxContactError,Is.LessThanOrEqualTo(.015f));
                    Assert.That(result.MaxSupportPenetration,Is.LessThanOrEqualTo(.01f));
                    Assert.That(rig.Root.transform.position,Is.EqualTo(before));
                    steps=driver.TotalSteps;
                }
                Assert.That(steps,Is.GreaterThan(2));
                Assert.That(driver.LeftFoot.Planted&&driver.RightFoot.Planted,Is.True);
            }
        }
        [Test]
        public void DamagedStateDoesNotLetHealthyGaitOverwriteThePose()
        {
            using(var rig=new HumanoidTestRig())
            using(var driver=new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,Input(rig,Vector3.zero,rig.Root.transform.position)))
            {
                driver.Step(Input(rig,Vector3.zero,rig.Root.transform.position),.02f);
                var rotations=rig.Binding.Bones.ToDictionary(p=>p.Key,p=>p.Value.localRotation);
                var result=driver.Step(Input(rig,Vector3.zero,rig.Root.transform.position,LimbAvailability.All&~LimbAvailability.LeftLeg),.02f);
                Assert.That(result.Failed,Is.True);
                foreach(var p in rig.Binding.Bones) Assert.That(Quaternion.Angle(rotations[p.Key],p.Value.localRotation),Is.LessThan(.001f));
            }
        }
        [Test]
        public void ZeroTimeDoesNotApplyAHiddenPoseChange()
        {
            using(var rig=new HumanoidTestRig())
            using(var driver=new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,Input(rig,Vector3.zero,rig.Root.transform.position)))
            {
                var rotations=rig.Binding.Bones.ToDictionary(p=>p.Key,p=>p.Value.localRotation);
                driver.Step(Input(rig,Vector3.zero,rig.Root.transform.position),0);
                foreach(var p in rig.Binding.Bones) Assert.That(Quaternion.Angle(rotations[p.Key],p.Value.localRotation),Is.LessThan(.001f));
            }
        }
        [Test]
        public void MoreThanFourWeightsAreExplicitlyRejectedWithoutChangingPose()
        {
            using(var rig=new HumanoidTestRig())
            {
                var mesh=new Mesh();mesh.vertices=new[]{Vector3.zero,Vector3.right,Vector3.forward};mesh.triangles=new[]{0,1,2};
                mesh.bindposes=Enumerable.Repeat(Matrix4x4.identity,5).ToArray();
                var counts=new Unity.Collections.NativeArray<byte>(new byte[]{5,5,5},Unity.Collections.Allocator.Temp);
                var weights=new Unity.Collections.NativeArray<BoneWeight1>(15,Unity.Collections.Allocator.Temp);
                try{for(int v=0;v<3;v++)for(int j=0;j<5;j++)weights[v*5+j]=new BoneWeight1{boneIndex=j,weight=.2f};mesh.SetBoneWeights(counts,weights);}
                finally{counts.Dispose();weights.Dispose();}
                var skin=rig.Root.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;skin.bones=rig.Binding.Bones.Values.Take(5).ToArray();
                var rotations=rig.Binding.Bones.ToDictionary(p=>p.Key,p=>p.Value.localRotation);
                try
                {
                    var error=Assert.Throws<System.NotSupportedException>(()=>new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,Input(rig,Vector3.zero,rig.Root.transform.position)));
                    StringAssert.Contains("four influences",error.Message);
                    foreach(var p in rig.Binding.Bones)Assert.That(Quaternion.Angle(rotations[p.Key],p.Value.localRotation),Is.LessThan(.001f));
                }
                finally{Object.DestroyImmediate(mesh);}
            }
        }
        [Test]
        public void UnreadableSupportMeshIsRejectedBeforeBorrowedPoseChanges()
        {
            using(var rig=new HumanoidTestRig())
            {
                var mesh=new Mesh();mesh.vertices=new[]{Vector3.zero,Vector3.right,Vector3.forward};mesh.triangles=new[]{0,1,2};mesh.UploadMeshData(true);
                var skin=rig.Root.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;
                var rotations=rig.Binding.Bones.ToDictionary(p=>p.Key,p=>p.Value.localRotation);
                try
                {
                    Assert.Throws<System.NotSupportedException>(()=>new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,Input(rig,Vector3.zero,rig.Root.transform.position)));
                    foreach(var p in rig.Binding.Bones)Assert.That(Quaternion.Angle(rotations[p.Key],p.Value.localRotation),Is.LessThan(.001f));
                }
                finally{Object.DestroyImmediate(mesh);}
            }
        }
        [Test]
        public void OccupiedArmsRemainOwnedByTheGripLayer()
        {
            using(var rig=new HumanoidTestRig())
            using(var driver=new HumanoidLocomotionDriver(rig.Binding,GaitSettings.Neutral,Input(rig,Vector3.zero,rig.Root.transform.position)))
            {
                var arm=rig.Binding[BoneRole.LeftLowerArm];arm.localRotation*=Quaternion.AngleAxis(27,Vector3.up);
                var rotation=arm.localRotation;
                var result=driver.Step(Input(rig,Vector3.zero,rig.Root.transform.position,LimbAvailability.All,HandMask.Both),.02f);
                Assert.That(result.Failed,Is.False,result.Reason);
                Assert.That(Quaternion.Angle(rotation,arm.localRotation),Is.LessThan(.001f));
            }
        }
    }
}
