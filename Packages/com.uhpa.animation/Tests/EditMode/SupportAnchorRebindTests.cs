using System;
using NUnit.Framework;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class SupportAnchorRebindTests
    {
        private static SupportAnchor Anchor()
        {
            SupportAnchor anchor;SupportFailure failure;Assert.That(SupportAnchor.TryCapture(new SupportFrame(1,1,new Pose(Vector3.zero,Quaternion.identity)),new Pose(Vector3.right*.2f,Quaternion.identity),Vector3.up,new SupportMotionLimits(.05f,10,30,Vector3.up),out anchor,out failure),Is.True);return anchor;
        }
        [Test]
        public void ReleasedAnchorCanBeReusedOnADifferentSupportWithoutReplacingItsLimits()
        {
            var anchor=Anchor();SupportFailure failure;var frame=new SupportFrame(2,3,new Pose(Vector3.right*100,Quaternion.identity));
            Assert.That(anchor.TryRebind(frame,new Pose(Vector3.right*100.2f,Quaternion.identity),Vector3.up,out failure),Is.True,failure.ToString());Assert.That(anchor.SupportId,Is.EqualTo(2));Assert.That(anchor.SupportRevision,Is.EqualTo(3));
            var result=anchor.Resolve(new SupportFrame(2,3,new Pose(Vector3.right*100.1f,Quaternion.identity)),.02f);Assert.That(result.Failure,Is.EqualTo(SupportFailure.TranslationDiscontinuity),"Explicit release/rebind does not loosen the original motion policy.");
        }
        [Test]
        public void FailedRebindKeepsAllPreviousState()
        {
            var anchor=Anchor();var before=anchor.LastPose;SupportFailure failure;
            Assert.That(anchor.TryRebind(new SupportFrame(2,1,new Pose(Vector3.zero,Quaternion.identity)),new Pose(new Vector3(float.NaN,0,0),Quaternion.identity),Vector3.up,out failure),Is.False);
            Assert.That(anchor.SupportId,Is.EqualTo(1));Assert.That(anchor.SupportRevision,Is.EqualTo(1));Assert.That(anchor.LastPose.position,Is.EqualTo(before.position));Assert.That(anchor.Resolve(new SupportFrame(1,1,new Pose(Vector3.right*.01f,Quaternion.identity)),.02f).Succeeded,Is.True);
        }
        [Test]
        public void WarmRebindDoesNotAllocateContactObjects()
        {
            var anchor=Anchor();SupportFailure failure;var frame=new SupportFrame(2,1,new Pose(Vector3.zero,Quaternion.identity));var pose=new Pose(Vector3.right*.2f,Quaternion.identity);
            for(int i=0;i<20;i++)anchor.TryRebind(frame,pose,Vector3.up,out failure);
            Assert.That(Events(()=>{}),Is.Zero);Assert.That(Events(()=>{var bytes=new byte[1024];GC.KeepAlive(bytes);}),Is.GreaterThan(0));
            bool accepted=true;long events=Events(()=>{for(int i=0;i<100;i++)accepted&=anchor.TryRebind(frame,pose,Vector3.up,out failure);});Assert.That(accepted,Is.True);Assert.That(events,Is.Zero);
        }
        private static long Events(Action body)
        {
            using(var recorder=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal,"GC.Alloc",1,Unity.Profiling.ProfilerRecorderOptions.SumAllSamplesInFrame|Unity.Profiling.ProfilerRecorderOptions.CollectOnlyOnCurrentThread))
            {if(!recorder.Valid)throw new InvalidOperationException("GC.Alloc recorder unavailable.");body();recorder.Stop();return recorder.Count==0?0:recorder.GetSample(0).Count;}
        }
    }
}
