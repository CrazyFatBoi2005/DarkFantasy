using System;
using NUnit.Framework;
using UHPA.Trajectories;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class JointRotationBoundsTests
    {
        private static JointRotationTree Tree(float scale=1,bool rootTurns=false)=>new JointRotationTree(new[]{
            new JointRotationNode(-1,new Vector3(2,0,0),scale,Quaternion.identity,Quaternion.Euler(0,rootTurns?80:0,0)),
            new JointRotationNode(0,Vector3.up,1,Quaternion.Euler(0,0,17),Quaternion.Euler(20,0,17)),
            new JointRotationNode(1,Vector3.down*.5f,1,Quaternion.identity,Quaternion.Euler(30,0,0)),
            new JointRotationNode(2,Vector3.forward*.2f,1,Quaternion.identity,Quaternion.Euler(0,15,0))},new Pose(new Vector3(1,2,3),Quaternion.Euler(13,-27,5)),1);
        [TestCase(.01f)] [TestCase(1f)] [TestCase(100f)] public void AnalyticWholeIntervalCoversEveryRelativeAffineFrame(float scale)
        {
            var tree=Tree(scale);for(int bone=0;bone<4;bone++)
            {
                var anchor=tree.AnchorAt(bone,2,0);var reference=tree.RelativeFrame(bone,2,anchor,0);var limit=tree.Limit(bone,2,anchor,0,1,1e-5*scale,1e-5*scale);
                for(int step=0;step<=200;step++)Assert.That(limit.Covers(reference,tree.RelativeFrame(bone,2,anchor,step/200f)),Is.True,"bone="+bone+" phase="+step);
            }
        }
        [Test] public void CommonRootRotationCancelsAndParentAnchorAvoidsFalseTranslation()
        {
            var a=Tree();var b=Tree(1,true);var anchor=a.AnchorAt(1,2,0);var first=a.Limit(1,2,anchor,0,1,0,1e-6);var second=b.Limit(1,2,anchor,0,1,0,1e-6);
            Assert.That(first.X,Is.EqualTo(second.X).Within(1e-10));Assert.That(first.Translation,Is.LessThan(a.NumericalTranslationAllowance(1,2,anchor)+1e-5));Assert.That(second.Translation,Is.EqualTo(first.Translation).Within(1e-9));
        }
        [Test] public void SubintervalUsesItsOwnReferenceAndOriginCorrectionIsCovered()
        {
            var tree=Tree(1,true);var anchor=tree.AnchorAt(1,2,.4f);var reference=tree.RelativeFrame(1,2,anchor,.4f);var small=tree.Limit(1,2,anchor,.4f,.5f,1e-5,1e-5);var large=tree.Limit(1,2,anchor,0,1,1e-5,1e-5);Assert.That(small.X,Is.LessThan(large.X));var origin=tree.OriginLimit(2,.4f,.5f,1e-5);
            var baseOrigin=tree.OriginFrame(2,.4f);for(int step=0;step<=100;step++){float t=.4f+step*.001f;Assert.That(small.Covers(reference,tree.RelativeFrame(1,2,anchor,t)),Is.True);Assert.That(origin.Covers(baseOrigin,tree.OriginFrame(2,t)),Is.True);}
        }
        [Test] public void InvalidTreeScaleQuaternionAndIntervalsAreRejected()
        {
            Assert.Throws<ArgumentException>(()=>new JointRotationNode(-1,Vector3.zero,0,Quaternion.identity,Quaternion.identity));Assert.Throws<ArgumentException>(()=>new JointRotationNode(-1,Vector3.zero,1,default,Quaternion.identity));
            Assert.Throws<ArgumentException>(()=>new JointRotationTree(new[]{new JointRotationNode(0,Vector3.zero,1,Quaternion.identity,Quaternion.identity)},new Pose(Vector3.zero,Quaternion.identity),1));
            var tree=Tree();Assert.Throws<ArgumentException>(()=>tree.Limit(1,2,Vector3.zero,.5f,.4f,0,0));Assert.Throws<ArgumentOutOfRangeException>(()=>tree.RelativeFrame(9,2,Vector3.zero,0));
        }
        [TestCase(.01f)] [TestCase(1f)] [TestCase(100f)] public void IndependentMatrixHierarchyStaysInsideAnalyticBounds(float scale)
        {
            var tree=Tree(scale,true);var external=Matrix4x4.TRS(new Vector3(1,2,3),Quaternion.Euler(13,-27,5),Vector3.one);
            for(int bone=0;bone<4;bone++)
            {
                var anchor=tree.AnchorAt(bone,2,0);var reference=Independent(tree,external,bone,anchor,0);var limits=tree.Limit(bone,2,anchor,0,1,0,0);
                for(int i=0;i<=100;i++)Assert.That(limits.Covers(reference,Independent(tree,external,bone,anchor,i/100f)),Is.True,"Independent matrix bone="+bone+" phase="+i);
            }
        }
        private static FootAffineFrame Independent(JointRotationTree tree,Matrix4x4 external,int bone,Vector3 anchor,float phase)
        {
            var world=new Matrix4x4[tree.Count];for(int i=0;i<world.Length;i++){var node=tree.Node(i);world[i]=(node.Parent<0?external:world[node.Parent])*Matrix4x4.TRS(node.Position,Quaternion.Slerp(node.Start,node.End,phase),Vector3.one*node.Scale);}
            var inverse=Matrix4x4.TRS(world[2].GetColumn(3),world[2].rotation,Vector3.one).inverse;var matrix=inverse*world[bone]*Matrix4x4.Translate(anchor);return new FootAffineFrame(matrix.GetColumn(0),matrix.GetColumn(1),matrix.GetColumn(2),matrix.GetColumn(3));
        }
        [Test] public void OppositeQuaternionSignsDescribeTheSameConstantProgram()
        {
            var q=Quaternion.Euler(17,29,-31);var minus=new Quaternion(-q.x,-q.y,-q.z,-q.w);var tree=new JointRotationTree(new[]{new JointRotationNode(-1,Vector3.zero,1,q,minus)},new Pose(Vector3.zero,Quaternion.identity),1);
            for(int i=0;i<=100;i++)Assert.That(Quaternion.Angle(tree.LocalRotation(0,i/100f),q),Is.LessThan(.05f));
        }
    }
}
