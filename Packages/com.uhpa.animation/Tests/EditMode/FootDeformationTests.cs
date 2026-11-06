using System;
using NUnit.Framework;
using UHPA.Trajectories;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class FootDeformationTests
    {
        private static FootAffineFrame Identity(Vector3 translation=default)=>new FootAffineFrame(Vector3.right,Vector3.up,Vector3.forward,translation);
        private static FootEnvelopePolicy Policy()=>new FootEnvelopePolicy(10,.0001f,100);
        [Test] public void ColumnAndTranslationBoundsCoverEveryWeightedPointAlongAffineInterpolation()
        {
            var reference=new[]{Identity(),Identity(Vector3.up*.1f)};
            var vertices=new[]{new FootAffineVertex(new FootAffineInfluence(0,new Vector3(.1f,.2f,.3f),.7),new FootAffineInfluence(1,new Vector3(-.2f,.1f,0),.3)),new FootAffineVertex(new FootAffineInfluence(0,new Vector3(-.2f,0,.1f),1)),new FootAffineVertex(new FootAffineInfluence(1,new Vector3(.1f,-.1f,0),1))};
            var model=new FootAffineModel(reference,vertices);var target=new[]{new FootAffineFrame(Vector3.right+Vector3.up*.1f,Vector3.up,Vector3.forward,new Vector3(.05f,0,0)),Identity(Vector3.up*.2f)};
            var limits=new[]{FootAffineLimit.ObservedDelta(reference[0],target[0],1e-6),FootAffineLimit.ObservedDelta(reference[1],target[1],1e-6)};
            var result=model.Build(limits,Policy());Assert.That(result.Succeeded,Is.True,result.Failure.ToString());Assert.That(result.Envelope.IsRigidWithinLimits,Is.False);
            for(int step=0;step<=100;step++)
            {
                var frames=new[]{FootAffineFrame.Lerp(reference[0],target[0],step/100f),FootAffineFrame.Lerp(reference[1],target[1],step/100f)};
                Assert.That(result.Envelope.Validate(model,frames),Is.EqualTo(FootEnvelopeFailure.None));
                for(int i=0;i<vertices.Length;i++){var point=model.EvaluateVertex(i,frames)-result.Envelope.Box.CenterOffset;var half=result.Envelope.Box.HalfExtents;Assert.That(Mathf.Abs(point.x)<=half.x&&Mathf.Abs(point.y)<=half.y&&Mathf.Abs(point.z)<=half.z,Is.True);}
            }
        }
        [Test] public void SignedOriginCorrectionDoesNotAssumeFloatWeightsSumExactlyToOne()
        {
            double a=(double).6f,b=(double).4f,correction=a+b-1;var frames=new[]{Identity(Vector3.right*3),new FootAffineFrame(Vector3.zero,Vector3.zero,Vector3.zero,Vector3.right*100)};
            var point=new FootAffineVertex(new FootAffineInfluence(0,Vector3.zero,a),new FootAffineInfluence(0,Vector3.zero,b),new FootAffineInfluence(1,Vector3.zero,correction));
            var model=new FootAffineModel(frames,new[]{point});Assert.That(model.EvaluateVertex(0,frames).x,Is.EqualTo((a+b)*3+correction*100).Within(1e-6));
            var result=model.Build(new[]{new FootAffineLimit(0,0,0,.1),new FootAffineLimit(0,0,0,50)},new FootEnvelopePolicy(10,.0001f,200));Assert.That(result.Succeeded,Is.True);Assert.That(result.Envelope.Expansion,Is.GreaterThan(.1));
        }
        [Test] public void DefaultsBudgetWrongModelAndChangedPoseFailClosed()
        {
            var frames=new[]{Identity()};var vertex=new FootAffineVertex(new FootAffineInfluence(0,Vector3.right,1));var model=new FootAffineModel(frames,new[]{vertex});
            Assert.That(default(FootEnvelopeResult).Succeeded,Is.False);Assert.That(model.Build(new[]{default(FootAffineLimit)},Policy()).Succeeded,Is.False);
            var result=model.Build(new[]{new FootAffineLimit(0,0,0,0)},Policy());Assert.That(result.Succeeded,Is.True);Assert.That(result.Envelope.IsRigidWithinLimits,Is.True);
            Assert.That(result.Envelope.Validate(new FootAffineModel(frames,new[]{vertex}),frames),Is.EqualTo(FootEnvelopeFailure.ModelMismatch));Assert.That(result.Envelope.Validate(model,new[]{Identity(Vector3.up*.01f)}),Is.EqualTo(FootEnvelopeFailure.PoseOutside));
            Assert.That(model.Build(new[]{new FootAffineLimit(0,0,0,1)},new FootEnvelopePolicy(.01f,.0001f,100)).Failure,Is.EqualTo(FootEnvelopeFailure.ExpansionBudget));
        }
        [Test] public void AuthoringArraysAreCopiedAndInvalidIndicesOrNumbersAreRejected()
        {
            var input=new[]{Identity()};var vertices=new[]{new FootAffineVertex(new FootAffineInfluence(0,Vector3.right,1))};var model=new FootAffineModel(input,vertices);input[0]=Identity(Vector3.up*5);vertices[0]=new FootAffineVertex(new FootAffineInfluence(0,Vector3.up*9,1));Assert.That(model.EvaluateVertex(0,new[]{Identity()}),Is.EqualTo(Vector3.right));
            Assert.Throws<ArgumentException>(()=>new FootAffineLimit(double.NaN,0,0,0));Assert.Throws<ArgumentException>(()=>new FootAffineModel(new[]{Identity()},new[]{new FootAffineVertex(new FootAffineInfluence(3,Vector3.zero,1))}));
            Assert.That(model.Build(new[]{new FootAffineLimit(0,0,0,0)},default).Succeeded,Is.False);
        }
        [Test] public void CancellingHugeTermsCannotProduceALocallyTinyCertifiedBox()
        {
            var frame=new FootAffineFrame(new Vector3(1e20f,0,0),Vector3.right,new Vector3(-1e20f,0,0),Vector3.zero);
            var model=new FootAffineModel(new[]{frame},new[]{new FootAffineVertex(new FootAffineInfluence(0,new Vector3(1e20f,1,1e20f),1))});
            // The exact x is 1; the implementation's own A+1-A evaluation is deliberately not the oracle.
            Assert.That(model.Build(new[]{new FootAffineLimit(0,0,0,0)},Policy()).Failure,Is.EqualTo(FootEnvelopeFailure.NumericalRange));
        }
        [Test] public void FiniteOppositeEndpointTranslationsInterpolateWithoutIntermediateOverflow()
        {
            var a=Identity(Vector3.right*float.MaxValue);var b=Identity(Vector3.left*float.MaxValue);
            Assert.That(FootAffineFrame.Lerp(a,b,0).Translation,Is.EqualTo(a.Translation));Assert.That(FootAffineFrame.Lerp(a,b,.5f).Translation,Is.EqualTo(Vector3.zero));Assert.That(FootAffineFrame.Lerp(a,b,1).Translation,Is.EqualTo(b.Translation));
        }
    }
}
