using System;
using NUnit.Framework;
using UHPA.Trajectories;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class JointAirClearanceTests
    {
        private sealed class Provider:IJointAirCoverProvider
        {
            public JointAirFailure Failure,Final;public int Validations;public bool WrongInterval;
            public JointAirFailure ValidateSnapshot(){return ++Validations>1?Final:JointAirFailure.None;}
            public JointAirFailure GetCover(float a,float b,float skin,out JointAirCover cover)
            {cover=new JointAirCover(WrongInterval?0:a,WrongInterval?1:b,new Pose(Vector3.zero,Quaternion.identity),new SwingBox(Vector3.one*.01f),new JointWorldMotion(b-a,b-a),skin);return Failure;}
        }
        private sealed class Query:ISwingClearanceQuery
        {public SwingFailure Failure;public int Count;public float Threshold=100;public ClearanceCheck Check(in BoxSweep sweep){Count++;return Failure!=SwingFailure.None?ClearanceCheck.Rejected(Failure):sweep.HalfExtents.x>Threshold?ClearanceCheck.Rejected(SwingFailure.Blocked):ClearanceCheck.Clear();}}
        [TestCase(.01f)][TestCase(1f)][TestCase(100f)]public void IndependentMatrixWorldVerticesRemainInsideWholeAndQuarterCovers(float scale)
        {
            var nodes=new[]{new JointRotationNode(-1,new Vector3(2,0,0),scale,Quaternion.Euler(5,2,3),Quaternion.Euler(45,-35,18)),new JointRotationNode(0,Vector3.down,1,Quaternion.identity,Quaternion.Euler(0,0,75)),new JointRotationNode(1,Vector3.forward*.2f,1,Quaternion.identity,Quaternion.Euler(-60,25,0))};
            var external=new Pose(new Vector3(3,7,-2),Quaternion.Euler(9,-21,15));var tree=new JointRotationTree(nodes,external,1);var box=new SwingBox(new Vector3(.1f,.02f,.3f)*scale,new Vector3(.02f,0,.15f)*scale);
            for(int interval=0;interval<5;interval++)
            {
                float a=interval==0?0:(interval-1)*.25f,b=interval==0?1:interval*.25f;var cover=new JointAirCover(a,b,tree.Evaluate(2,a).Pose,box,tree.WorldMotion(2,a,b),.0001f*scale);var inv=Quaternion.Inverse(cover.Sweep.Orientation);
                for(int step=0;step<=200;step++)
                {
                    float t=a+(b-a)*step/200;var m=Matrix4x4.TRS(external.position,external.rotation,Vector3.one);
                    for(int i=0;i<nodes.Length;i++)m*=Matrix4x4.TRS(nodes[i].Position,Quaternion.Slerp(nodes[i].Start,nodes[i].End,t),Vector3.one*nodes[i].Scale);
                    var origin=m.MultiplyPoint3x4(Vector3.zero);var q=external.rotation;for(int i=0;i<nodes.Length;i++)q*=Quaternion.Slerp(nodes[i].Start,nodes[i].End,t);
                    for(int bits=0;bits<8;bits++){var p=box.CenterOffset+Vector3.Scale(box.HalfExtents,new Vector3((bits&1)==0?-1:1,(bits&2)==0?-1:1,(bits&4)==0?-1:1));var local=inv*(origin+q*p-cover.Sweep.StartCenter);for(int axis=0;axis<3;axis++)Assert.That(Mathf.Abs(local[axis]),Is.LessThanOrEqualTo(cover.Sweep.HalfExtents[axis]),"phase="+t+" axis="+axis);}
                }
            }
        }
        [Test]public void CoarseFalsePositiveRefinesAndReturnsContiguousImmutableCovers()
        {var provider=new Provider();var query=new Query{Threshold=.2f};var result=JointAirPlanner.Plan(provider,query,new JointAirPolicy(16,.001f,10));Assert.That(result.Succeeded,Is.True);Assert.That(result.Plan.Count,Is.EqualTo(8));for(int i=0;i<result.Plan.Count;i++){Assert.That(result.Plan[i].Begin,Is.EqualTo(i/8f));Assert.That(result.Plan[i].End,Is.EqualTo((i+1)/8f));}Assert.That(provider.Validations,Is.EqualTo(2));Assert.That(result.Queries,Is.EqualTo(query.Count));}
        [TestCase(SwingFailure.BufferFull,JointAirFailure.BufferFull)][TestCase(SwingFailure.QueryUnavailable,JointAirFailure.QueryUnavailable)][TestCase(SwingFailure.QueryRangeUnsupported,JointAirFailure.QueryRangeUnsupported)]public void UnknownNativeResultsFailClosedImmediately(SwingFailure native,JointAirFailure expected)
        {var result=JointAirPlanner.Plan(new Provider(),new Query{Failure=native},new JointAirPolicy(512,.001f,10));Assert.That(result.Failure,Is.EqualTo(expected));Assert.That(result.Queries,Is.EqualTo(1));Assert.That(result.Plan,Is.Null);}
        [Test]public void ExhaustionDoesNotClaimProvenCollisionAndIsBounded()
        {var result=JointAirPlanner.Plan(new Provider(),new Query{Failure=SwingFailure.Blocked},new JointAirPolicy(512,.001f,10));Assert.That(result.Failure,Is.EqualTo(JointAirFailure.SubdivisionBudget));Assert.That(result.Prepared,Is.EqualTo(10));Assert.That(result.Queries,Is.EqualTo(10));}
        [Test]public void PreparationRefinementAndSourceMutationNeverBecomeClear()
        {var result=JointAirPlanner.Plan(new Provider{Failure=JointAirFailure.RefinementRequired},new Query(),new JointAirPolicy(4,.001f,10));Assert.That(result.Failure,Is.EqualTo(JointAirFailure.SubdivisionBudget));Assert.That(result.Queries,Is.Zero);result=JointAirPlanner.Plan(new Provider{Final=JointAirFailure.StructureChanged},new Query(),new JointAirPolicy(4,.001f,10));Assert.That(result.Failure,Is.EqualTo(JointAirFailure.StructureChanged));Assert.That(result.Plan,Is.Null);}
        [Test]public void DefaultInvalidAndWrongReferenceAreRejected()
        {Assert.That(default(JointAirResult).Succeeded,Is.False);Assert.Throws<ArgumentException>(()=>new JointAirPolicy(3,.001f,1));Assert.Throws<ArgumentException>(()=>new JointWorldMotion(double.NaN,0));Assert.Throws<ArgumentException>(()=>new JointAirCover(0,1,default,default,default,.001f));Assert.That(JointAirPlanner.Plan(null,new Query(),default).Failure,Is.EqualTo(JointAirFailure.InvalidRequest));var provider=new Provider{WrongInterval=true};var result=JointAirPlanner.Plan(provider,new Query{Threshold=.4f},new JointAirPolicy(4,.001f,10));Assert.That(result.Failure,Is.EqualTo(JointAirFailure.InvalidRequest));}
        [Test]public void StationaryCoverIncludesPositiveMotionAndSkinInflation()
        {var motion=new JointWorldMotion(1,1);var cover=new JointAirCover(0,1,new Pose(Vector3.zero,Quaternion.identity),new SwingBox(Vector3.one),motion,.001f);Assert.That(cover.Sweep.Distance,Is.Zero);Assert.That(cover.Inflation,Is.GreaterThan(1));}
    }
}
