using System;
using NUnit.Framework;
using UHPA.Trajectories;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class FootSwingPathTests
    {
        private sealed class Query:ISwingClearanceQuery
        {
            public int Count;public bool Obstacle,Endpoint,Unavailable,Full,Unknown;
            public ClearanceCheck Check(in BoxSweep sweep)
            {
                Count++;if(Unknown)return default;if(Unavailable)return ClearanceCheck.Rejected(SwingFailure.QueryUnavailable);if(Full)return ClearanceCheck.Rejected(SwingFailure.BufferFull);
                if(Endpoint&&sweep.StartCenter.x<.1f)return ClearanceCheck.Rejected(SwingFailure.Blocked);
                if(Obstacle&&Mathf.Min(sweep.StartCenter.x,sweep.EndCenter.x)-sweep.HalfExtents.x<.55f&&Mathf.Max(sweep.StartCenter.x,sweep.EndCenter.x)+sweep.HalfExtents.x>.45f&&Mathf.Min(sweep.StartCenter.y,sweep.EndCenter.y)-sweep.HalfExtents.y<.2f)return ClearanceCheck.Rejected(SwingFailure.Blocked);
                return ClearanceCheck.Clear();
            }
        }
        private static SwingPathPolicy Policy(int segments=128,int attempts=4)=>new SwingPathPolicy(segments,attempts,.001f,.02f);
        private static SwingPathRequest Request(float initial=0,float maximum=.3f)=>new SwingPathRequest(new Pose(new Vector3(0,.15f,0),Quaternion.identity),new Pose(new Vector3(1,.15f,0),Quaternion.identity),new SwingBox(Vector3.one*.03f),Vector3.up,initial,maximum);
        [Test]
        public void EmptySpaceCertifiesTheFirstCandidateAndPreservesExactEndpoints()
        {
            var query=new Query();var request=Request();var result=new FootSwingPlanner(query,Policy()).Plan(request);Assert.That(result.Succeeded,Is.True,result.Failure.ToString());Assert.That(result.Path.Lift,Is.Zero);Assert.That(result.Path.Evaluate(0).position,Is.EqualTo(request.Start.position));Assert.That(result.Path.Evaluate(1).position,Is.EqualTo(request.End.position));Assert.That(result.QueryCount,Is.EqualTo(query.Count));Assert.That(query.Count,Is.EqualTo(2+result.Path.SegmentCount));
        }
        [Test]
        public void LowObstacleRequiresOneOfTheBoundedHigherCandidates()
        {
            var result=new FootSwingPlanner(new Query{Obstacle=true},Policy()).Plan(Request());Assert.That(result.Succeeded,Is.True,result.Failure.ToString());Assert.That(result.Path.Lift,Is.GreaterThan(0));Assert.That(result.Path.Lift,Is.LessThanOrEqualTo(.3f));Assert.That(result.Attempts,Is.GreaterThan(1));Assert.That(result.QueryCount,Is.LessThanOrEqualTo(2+4*128));
            var blocked=new FootSwingPlanner(new Query{Obstacle=true},Policy()).Plan(Request(0,0));Assert.That(blocked.Succeeded,Is.False);Assert.That(blocked.Failure,Is.EqualTo(SwingFailure.CandidateBudgetExhausted));Assert.That(blocked.Path.IsValid,Is.False);
        }
        [Test]
        public void EndpointOverlapAndIncompleteQueryCannotBecomeSuccess()
        {
            var endpoint=new FootSwingPlanner(new Query{Endpoint=true},Policy()).Plan(Request());Assert.That(endpoint.Failure,Is.EqualTo(SwingFailure.EndpointBlocked));Assert.That(endpoint.QueryCount,Is.EqualTo(1));
            Assert.That(new FootSwingPlanner(new Query{Unknown=true},Policy()).Plan(Request()).Failure,Is.EqualTo(SwingFailure.QueryUnavailable));
            Assert.That(new FootSwingPlanner(new Query{Full=true},Policy()).Plan(Request()).Failure,Is.EqualTo(SwingFailure.BufferFull));
            Assert.That(default(ClearanceCheck).Succeeded,Is.False);Assert.That(default(SwingPlanResult).Succeeded,Is.False);Assert.That(default(FootSwingPath).IsValid,Is.False);
            Assert.That(ClearanceCheck.Rejected(SwingFailure.None).Succeeded,Is.False);
        }
        [Test]
        public void InvalidSnapshotsAndNumericalOrSubdivisionBudgetsFailClosed()
        {
            Assert.Throws<ArgumentException>(()=>new SwingBox(new Vector3(1,0,1)));Assert.Throws<ArgumentException>(()=>new SwingBox(Vector3.one,new Vector3(float.NaN,0,0)));
            Assert.Throws<ArgumentException>(()=>new BoxSweep(Vector3.zero,Vector3.one,Vector3.one,default));
            Assert.Throws<ArgumentException>(()=>new BoxSweep(Vector3.one*(float.MaxValue*.9f),Vector3.one*(float.MaxValue*.9f),Vector3.one*(float.MaxValue*.2f),Quaternion.identity),"A finite center/extent tuple can still overflow its world bounding volume.");
            Assert.Throws<ArgumentException>(()=>new SwingPathRequest(new Pose(Vector3.zero,Quaternion.identity),new Pose(Vector3.one,Quaternion.identity),default,Vector3.up,0,1));
            Assert.Throws<ArgumentException>(()=>new SwingPathRequest(new Pose(Vector3.zero,Quaternion.identity),new Pose(Vector3.one,Quaternion.identity),new SwingBox(Vector3.one),Vector3.zero,0,1));
            Assert.Throws<ArgumentException>(()=>new SwingPathPolicy(3,4,.001f,.02f));Assert.Throws<ArgumentException>(()=>new SwingPathPolicy(16,0,.001f,.02f));Assert.Throws<ArgumentException>(()=>new SwingPathPolicy(16,1,.02f,.01f));
            Assert.Throws<ArgumentException>(()=>new FootSwingPlanner(new Query(),default));
            var query=new Query();Assert.That(new FootSwingPlanner(query,Policy()).Plan(default).Failure,Is.EqualTo(SwingFailure.InvalidRequest));Assert.That(query.Count,Is.Zero);
            Assert.That(new FootSwingPlanner(query,Policy(1)).Plan(Request(.3f,.3f)).Failure,Is.EqualTo(SwingFailure.SubdivisionBudget));
            var far=new SwingPathRequest(new Pose(Vector3.one*1e8f,Quaternion.identity),new Pose(Vector3.one*1e8f,Quaternion.identity),new SwingBox(Vector3.one*.03f),Vector3.up,0,0);Assert.That(new FootSwingPlanner(new Query(),Policy()).Plan(far).Failure,Is.EqualTo(SwingFailure.PrecisionInsufficient));
        }
        [TestCase(.01f,179.99f)] [TestCase(1f,180f)] [TestCase(100f,90f)] [TestCase(1f,.001f)]
        public void EveryDenseCornerSampleIsContainedByItsConservativeChordSweep(float scale,float angle)
        {
            var box=new SwingBox(new Vector3(.15f,.04f,.08f)*scale,new Vector3(.1f,.08f,.15f)*scale);var start=new Pose(new Vector3(50,1,2)*scale,Quaternion.Euler(13,21,37));var end=new Pose(new Vector3(50.8f,.9f,2.6f)*scale,Quaternion.AngleAxis(angle,new Vector3(1,2,3).normalized)*start.rotation);
            var request=new SwingPathRequest(start,end,box,new Vector3(.2f,1,.1f),.3f*scale,.3f*scale);var result=new FootSwingPlanner(new Query(),new SwingPathPolicy(128,1,.001f*scale,.02f*scale)).Plan(request);Assert.That(result.Succeeded,Is.True,result.Failure.ToString());
            for(int i=0;i<result.Path.SegmentCount;i++)
            {
                var sweep=result.Path.GetSweep(i);var inverse=Quaternion.Inverse(sweep.Orientation);
                for(int j=0;j<=12;j++)
                {
                    float fraction=j/12f;var pose=result.Path.Evaluate((i+fraction)/result.Path.SegmentCount);var center=Vector3.Lerp(sweep.StartCenter,sweep.EndCenter,fraction);
                    for(int mask=0;mask<8;mask++)
                    {var corner=new Vector3((mask&1)==0?-box.HalfExtents.x:box.HalfExtents.x,(mask&2)==0?-box.HalfExtents.y:box.HalfExtents.y,(mask&4)==0?-box.HalfExtents.z:box.HalfExtents.z);var local=inverse*(pose.position+pose.rotation*(box.CenterOffset+corner)-center);Assert.That(Mathf.Abs(local.x),Is.LessThanOrEqualTo(sweep.HalfExtents.x+scale*1e-5f));Assert.That(Mathf.Abs(local.y),Is.LessThanOrEqualTo(sweep.HalfExtents.y+scale*1e-5f));Assert.That(Mathf.Abs(local.z),Is.LessThanOrEqualTo(sweep.HalfExtents.z+scale*1e-5f));}
                }
            }
        }
        [Test]
        public void PureRotationAndStationaryVolumesAreStillChecked()
        {
            var request=new SwingPathRequest(new Pose(Vector3.up,Quaternion.identity),new Pose(Vector3.up,Quaternion.Euler(0,170,0)),new SwingBox(new Vector3(.3f,.03f,.03f)),Vector3.up,0,0);var query=new Query();var result=new FootSwingPlanner(query,Policy()).Plan(request);Assert.That(result.Succeeded,Is.True);Assert.That(result.Path.SegmentCount,Is.GreaterThan(1));Assert.That(query.Count,Is.GreaterThan(3));
            var still=new SwingPathRequest(request.Start,request.Start,request.Box,Vector3.up,0,0);Assert.That(new FootSwingPlanner(new Query(),Policy()).Plan(still).Succeeded,Is.True);
        }
        [Test]
        public void WarmPlanningDoesNotAllocateManagedObjects()
        {
            var planner=new FootSwingPlanner(new Query(),Policy());var request=Request();for(int i=0;i<20;i++)planner.Plan(request);Assert.That(Events(()=>{}),Is.Zero);Assert.That(Events(()=>{var a=new byte[1024];GC.KeepAlive(a);}),Is.GreaterThan(0));bool success=true;long events=Events(()=>{for(int i=0;i<100;i++)success&=planner.Plan(request).Succeeded;});Assert.That(success,Is.True);Assert.That(events,Is.Zero);
        }
        private static long Events(Action action)
        {using(var recorder=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal,"GC.Alloc",1,Unity.Profiling.ProfilerRecorderOptions.SumAllSamplesInFrame|Unity.Profiling.ProfilerRecorderOptions.CollectOnlyOnCurrentThread)){if(!recorder.Valid)throw new InvalidOperationException("GC recorder unavailable");action();recorder.Stop();return recorder.Count==0?0:recorder.GetSample(0).Count;}}
    }
}
