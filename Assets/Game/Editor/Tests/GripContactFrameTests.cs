using DarkFantasy.Items;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class GripContactFrameTests
    {
        [Test]
        public void MigratingOldPoseAndAligningDoesNotMoveOrRotateIt()
        {
            var profile=ScriptableObject.CreateInstance<GripPoseProfile>();
            try
            {
                var pos=new Vector3(.031f,-.14f,.07f);var angles=new Vector3(22,-74,39);var scale=new Vector3(.7f,1.2f,.9f);
                profile.SetItemPose(pos,angles);profile.SetFinger(4,new Vector3(15,30,-40));
                profile.InitializeContacts(new Vector3(.04f,.02f,-.01f),Quaternion.Euler(40,20,60),scale);
                Assert.That(profile.ItemPosition,Is.EqualTo(pos));
                profile.AlignContacts(scale);
                Assert.That(Vector3.Distance(profile.ItemPosition,pos),Is.LessThan(.000001f));
                Assert.That(Quaternion.Angle(profile.ItemRotation,Quaternion.Euler(angles)),Is.LessThan(.01f));
                Assert.That(profile.GetFinger(4),Is.EqualTo(new Vector3(15,30,-40)));
            }
            finally {Object.DestroyImmediate(profile);}
        }
        [Test]
        public void MatchingFramesAlignsContactWithScaledRotatedObject()
        {
            var point=new Vector3(.05f,.3f,-.1f);var scale=new Vector3(2,.5f,1);
            var palm=new Vector3(.03f,-.02f,.08f);var frame=Quaternion.Euler(35,75,15);var objectFrame=Quaternion.Euler(-50,20,80);
            GripPoseProfile.SolveContactPose(palm,frame,point,objectFrame,scale,out var position,out var rotation);
            Assert.That(Vector3.Distance(position+rotation*Vector3.Scale(point,scale),palm),Is.LessThan(.000001f));
            Assert.That(Quaternion.Angle(rotation*objectFrame,frame),Is.LessThan(.01f));
        }
        [Test]
        public void SqueezeZeroPreservesAuthoredPoseAndOtherFingers()
        {
            var profile=ScriptableObject.CreateInstance<GripPoseProfile>();
            try
            {
                var open=new Vector3[15];var closed=new Vector3[15];
                for(int i=0;i<15;i++){profile.SetFinger(i,new Vector3(i*3,20,-15));closed[i]=new Vector3(50,40,0);}
                var baseline=profile.GetFinger(3);var neighbour=profile.GetFinger(0);
                profile.InitializeSqueeze(open,closed);profile.SetSqueeze(1,1);
                Assert.That(Quaternion.Angle(Quaternion.Euler(profile.GetFinger(3)),Quaternion.Euler(closed[3])),Is.LessThan(.01f));
                Assert.That(profile.GetFinger(0),Is.EqualTo(neighbour));
                profile.SetSqueeze(1,0);
                Assert.That(Quaternion.Angle(Quaternion.Euler(profile.GetFinger(3)),Quaternion.Euler(baseline)),Is.LessThan(.01f));
                profile.SetSqueeze(1,-1);
                Assert.That(Quaternion.Angle(Quaternion.Euler(profile.GetFinger(3)),Quaternion.identity),Is.LessThan(.01f));
            }
            finally {Object.DestroyImmediate(profile);}
        }
        [Test]
        public void LegacySqueezeRecalibrationPreservesSavedItemAndFingerPose()
        {
            var p = ScriptableObject.CreateInstance<GripPoseProfile>();
            try
            {
                p.SetItemPose(new Vector3(.1f, -.2f, .3f), new Vector3(30, 50, -70));
                p.SetFinger(0, new Vector3(15, 25, 35));
                var open = new Vector3[15]; var closed = new Vector3[15];
                closed[0] = new Vector3(60, 0, 0);
                p.InitializeSqueeze(open, closed); p.SetSqueeze(0, .4f);
                var savedFinger = p.GetFinger(0); var savedPosition = p.ItemPosition; var savedRotation = p.ItemRotation;
                var serialized = new UnityEditor.SerializedObject(p);
                serialized.FindProperty("squeezeCalibrationVersion").intValue = 0;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                closed[0] = new Vector3(-60, 0, 0);
                p.InitializeSqueeze(open, closed);
                Assert.That(p.GetFinger(0), Is.EqualTo(savedFinger));
                Assert.That(p.ItemPosition, Is.EqualTo(savedPosition));
                Assert.That(p.ItemRotation, Is.EqualTo(savedRotation));
                Assert.That(p.GetSqueeze(0), Is.Zero);
                p.SetSqueeze(0, 1);
                Assert.That(Quaternion.Angle(Quaternion.Euler(p.GetFinger(0)), Quaternion.Euler(closed[0])), Is.LessThan(.01f));
                p.SetSqueeze(0, 0);
                Assert.That(Quaternion.Angle(Quaternion.Euler(p.GetFinger(0)), Quaternion.Euler(savedFinger)), Is.LessThan(.01f));
            }
            finally { Object.DestroyImmediate(p); }
        }
        [Test]
        public void WiderThumbOpeningPreservesCurrentPoseAndOtherControls()
        {
            var p = ScriptableObject.CreateInstance<GripPoseProfile>();
            try
            {
                var open = new Vector3[15]; var closed = new Vector3[15];
                closed[0] = closed[12] = new Vector3(40, 0, 0);
                p.InitializeSqueeze(open, closed);
                p.SetSqueeze(0, .7f); p.SetSqueeze(4, .5f);
                var thumb = p.GetFinger(12); var index = p.GetFinger(0);
                var serialized = new UnityEditor.SerializedObject(p);
                serialized.FindProperty("squeezeCalibrationVersion").intValue = 1;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                open[12] = new Vector3(-30, 0, 0);
                p.InitializeSqueeze(open, closed);
                Assert.That(p.GetFinger(12), Is.EqualTo(thumb));
                Assert.That(p.GetFinger(0), Is.EqualTo(index));
                Assert.That(p.GetSqueeze(0), Is.EqualTo(.7f));
                p.SetSqueeze(4, -1);
                Assert.That(Quaternion.Angle(Quaternion.Euler(p.GetFinger(12)), Quaternion.Euler(open[12])), Is.LessThan(.01f));
                p.SetSqueeze(4, 0);
                Assert.That(Quaternion.Angle(Quaternion.Euler(p.GetFinger(12)), Quaternion.Euler(thumb)), Is.LessThan(.01f));
            }
            finally { Object.DestroyImmediate(p); }
        }
        [Test]
        public void WorldRotationUsesGlobalAxisAndKeepsContactFixed()
        {
            var p=ScriptableObject.CreateInstance<GripPoseProfile>();
            try
            {
                var scale=new Vector3(.8f,1.2f,.9f);var socket=Quaternion.Euler(30,65,-20);
                p.SetItemPose(new Vector3(.1f,.2f,-.15f),new Vector3(40,-50,10));
                p.InitializeContacts(Vector3.up*.04f,Quaternion.Euler(10,20,30),scale);
                var before=p.ItemPosition+p.ItemRotation*Vector3.Scale(p.ObjectPoint,scale);
                var beforeWorld=socket*p.ItemRotation;var delta=Quaternion.AngleAxis(35,Vector3.up);
                p.RotateInWorld(delta,socket,scale);
                Assert.That(Vector3.Distance(before,p.ItemPosition+p.ItemRotation*Vector3.Scale(p.ObjectPoint,scale)),Is.LessThan(.000001f));
                Assert.That(Quaternion.Angle(socket*p.ItemRotation,delta*beforeWorld),Is.LessThan(.01f));
                var rotation=p.ItemRotation;p.AlignContacts(scale);
                Assert.That(Quaternion.Angle(rotation,p.ItemRotation),Is.LessThan(.01f));
            }
            finally {Object.DestroyImmediate(p);}
        }
        [Test]
        public void SurfacePickIgnoresBackFacingDirectionButRejectsBehindRay()
        {
            var a=new Vector3(-1,-1,2);var b=new Vector3(1,-1,2);var c=new Vector3(0,1,2);
            Assert.That(GripSurfacePicker.RayTriangle(new Ray(Vector3.zero,Vector3.forward),a,b,c,out var distance),Is.True);
            Assert.That(distance,Is.EqualTo(2).Within(.00001));
            Assert.That(GripSurfacePicker.RayTriangle(new Ray(Vector3.zero,Vector3.back),a,b,c,out _),Is.False);
        }
    }
}
