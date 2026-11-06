using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UHPA.Trajectories;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class BoxClearanceQueryTests
    {
        private static readonly Vector3 Origin=new Vector3(50,0,0);
        private GameObject root;
        private readonly List<LabBoxClearanceQuery> queries=new List<LabBoxClearanceQuery>();
        [UnitySetUp] public IEnumerator Setup(){root=new GameObject("Owned OBB clearance fixture");root.transform.position=Origin;yield return null;}
        [UnityTearDown] public IEnumerator Cleanup(){foreach(var q in queries)q.Dispose();queries.Clear();if(root!=null){root.SetActive(false);UnityEngine.Object.DestroyImmediate(root);}yield return null;}
        private GameObject Child(string name,Vector3 point,Transform parent=null){var go=new GameObject(name);go.transform.SetParent(parent??root.transform,false);go.transform.localPosition=point;return go;}
        private BoxCollider Box(Vector3 point,Vector3 size,Transform parent=null){var go=Child("Owned clearance obstacle",point,parent);var collider=go.AddComponent<BoxCollider>();collider.size=size;return collider;}
        private LabBoxClearanceQuery Query(Transform excluded=null,int capacity=32,int mask=UnityEngine.Physics.DefaultRaycastLayers){var q=new LabBoxClearanceQuery(excluded,capacity,mask);queries.Add(q);return q;}
        private static SwingPathPolicy Policy()=>new SwingPathPolicy(128,4,.001f,.02f);
        private static SwingPathRequest Request(float maximum=.3f)=>new SwingPathRequest(new Pose(Origin+Vector3.up*.15f,Quaternion.identity),new Pose(Origin+new Vector3(1,.15f,0),Quaternion.identity),new SwingBox(Vector3.one*.03f),Vector3.up,0,maximum);
        private static BoxSweep Sweep()=>new BoxSweep(Origin+Vector3.up*.15f,Origin+new Vector3(1,.15f,0),Vector3.one*.03f,Quaternion.identity);
        [UnityTest]
        public IEnumerator ClearPathAndRaisedCandidateAreCheckedAgainstRealBoxes()
        {
            var planner=new FootSwingPlanner(Query(),Policy());Assert.That(planner.Plan(Request()).Succeeded,Is.True);
            Box(new Vector3(.5f,.1f,0),new Vector3(.15f,.2f,.2f));UnityEngine.Physics.SyncTransforms();var result=planner.Plan(Request());Assert.That(result.Succeeded,Is.True,result.Failure.ToString());Assert.That(result.Path.Lift,Is.GreaterThan(0));Assert.That(result.Path.Lift,Is.LessThanOrEqualTo(.3f));
            Assert.That(planner.Plan(Request(0)).Failure,Is.EqualTo(SwingFailure.CandidateBudgetExhausted));yield return null;
        }
        [UnityTest]
        public IEnumerator CeilingKeepsTheSearchFromAssumingThatMoreLiftIsAlwaysClearer()
        {
            Box(new Vector3(.5f,.1f,0),new Vector3(.15f,.2f,.2f));Box(new Vector3(.5f,.42f,0),new Vector3(.45f,.04f,.3f));UnityEngine.Physics.SyncTransforms();
            var result=new FootSwingPlanner(Query(),Policy()).Plan(Request());Assert.That(result.Succeeded,Is.True,result.Failure.ToString());Assert.That(result.Path.Lift,Is.GreaterThan(0));Assert.That(result.Path.Lift,Is.LessThan(.3f));yield return null;
        }
        [UnityTest]
        public IEnumerator AThinBarrierBetweenFreeEndpointSamplesIsStillDetected()
        {
            Box(new Vector3(.455f,.15f,0),new Vector3(.0005f,.2f,.2f));UnityEngine.Physics.SyncTransforms();var query=Query();var a=Origin+new Vector3(.35f,.15f,0);var b=Origin+new Vector3(.55f,.15f,0);var size=Vector3.one*.003f;
            Assert.That(query.Check(new BoxSweep(a,a,size,Quaternion.identity)).Succeeded,Is.True);Assert.That(query.Check(new BoxSweep(b,b,size,Quaternion.identity)).Succeeded,Is.True);Assert.That(query.Check(new BoxSweep(a,b,size,Quaternion.identity)).Failure,Is.EqualTo(SwingFailure.Blocked));Assert.That(new FootSwingPlanner(query,Policy()).Plan(Request(0)).Succeeded,Is.False);yield return null;
        }
        [UnityTest]
        public IEnumerator ALongRotatingBoxFindsAnObstacleEvenWithAnUnmovingCenter()
        {
            Box(new Vector3(.235f,1,0),new Vector3(.01f,.1f,.01f));UnityEngine.Physics.SyncTransforms();var query=Query();var p=Origin+Vector3.up;var start=new Pose(p,Quaternion.Euler(0,-45,0));var end=new Pose(p,Quaternion.Euler(0,45,0));var box=new SwingBox(new Vector3(.25f,.03f,.03f));
            Assert.That(query.Check(new BoxSweep(p,p,box.HalfExtents,start.rotation)).Succeeded,Is.True);Assert.That(query.Check(new BoxSweep(p,p,box.HalfExtents,end.rotation)).Succeeded,Is.True);
            var result=new FootSwingPlanner(query,Policy()).Plan(new SwingPathRequest(start,end,box,Vector3.up,0,0));Assert.That(result.Failure,Is.EqualTo(SwingFailure.CandidateBudgetExhausted));yield return null;
        }
        [UnityTest]
        public IEnumerator StartingInsideASolidAndAStationaryOverlappingBoxFailClosed()
        {
            Box(new Vector3(0,.15f,0),Vector3.one*.5f);UnityEngine.Physics.SyncTransforms();var query=Query();var p=Origin+Vector3.up*.15f;Assert.That(query.Check(new BoxSweep(p,p,Vector3.one*.03f,Quaternion.identity)).Failure,Is.EqualTo(SwingFailure.Blocked));Assert.That(new FootSwingPlanner(query,Policy()).Plan(Request()).Failure,Is.EqualTo(SwingFailure.EndpointBlocked));yield return null;
        }
        [UnityTest]
        public IEnumerator EndingInsideASolidIsNotAcceptedByACastThatStoppedBeforeIt()
        {
            Box(new Vector3(1,.15f,0),Vector3.one*.3f);UnityEngine.Physics.SyncTransforms();var result=new FootSwingPlanner(Query(),Policy()).Plan(Request());Assert.That(result.Failure,Is.EqualTo(SwingFailure.EndpointBlocked));Assert.That(result.QueryCount,Is.EqualTo(2));yield return null;
        }
        [UnityTest]
        public IEnumerator OwnCollidersTriggersAndLayersHaveTheSameFiltersOnOverlapAndCast()
        {
            var actor=Child("Owned exclusion actor",Vector3.zero);Box(new Vector3(.5f,.15f,0),new Vector3(2,1,1),actor.transform);Box(new Vector3(.5f,.15f,0),Vector3.one*.2f).isTrigger=true;var ignored=Box(new Vector3(.5f,.15f,0),Vector3.one*.2f);ignored.gameObject.layer=2;UnityEngine.Physics.SyncTransforms();
            Assert.That(Query(actor.transform).Check(Sweep()).Succeeded,Is.True);Assert.That(Query(actor.transform,32,~0).Check(Sweep()).Failure,Is.EqualTo(SwingFailure.Blocked));yield return null;
        }
        [UnityTest]
        public IEnumerator FilledOverlapAndCastBuffersCannotClaimCompleteness()
        {
            var a=Box(new Vector3(0,.15f,0),Vector3.one*.1f);var b=Box(new Vector3(0,.15f,0),Vector3.one*.1f);UnityEngine.Physics.SyncTransforms();Assert.That(Query(null,2).Check(Sweep()).Failure,Is.EqualTo(SwingFailure.BufferFull));a.transform.localPosition=new Vector3(.4f,.15f,0);b.transform.localPosition=new Vector3(.6f,.15f,0);UnityEngine.Physics.SyncTransforms();Assert.That(Query(null,2).Check(Sweep()).Failure,Is.EqualTo(SwingFailure.BufferFull));yield return null;
        }
        [UnityTest]
        public IEnumerator DestroyedExclusionDisposeInvalidDefaultAndUnsupportedRangesAreUnavailable()
        {
            var actor=Child("Owned vanished exclusion",Vector3.zero);var query=Query(actor.transform);UnityEngine.Object.DestroyImmediate(actor);Assert.That(query.Check(Sweep()).Failure,Is.EqualTo(SwingFailure.QueryUnavailable));var plain=Query();Assert.That(plain.Check(default).Succeeded,Is.False);Assert.That(plain.Check(new BoxSweep(Vector3.one*1e6f,Vector3.one*1e6f,Vector3.one,Quaternion.identity)).Failure,Is.EqualTo(SwingFailure.QueryRangeUnsupported));plain.Dispose();Assert.That(plain.Check(Sweep()).Failure,Is.EqualTo(SwingFailure.QueryUnavailable));yield return null;
        }
        [UnityTest]
        public IEnumerator WarmNativePlanningHasCalibratedZeroManagedAllocations()
        {
            var planner=new FootSwingPlanner(Query(),Policy());var request=Request();for(int i=0;i<30;i++)planner.Plan(request);Assert.That(Events(()=>{}),Is.Zero);Assert.That(Events(()=>{var a=new byte[1024];GC.KeepAlive(a);}),Is.GreaterThan(0));bool success=true;long allocated=Events(()=>{for(int i=0;i<100;i++)success&=planner.Plan(request).Succeeded;});Assert.That(success,Is.True);Assert.That(allocated,Is.Zero);yield return null;
        }
        private static long Events(Action action)
        {using(var recorder=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal,"GC.Alloc",1,Unity.Profiling.ProfilerRecorderOptions.SumAllSamplesInFrame|Unity.Profiling.ProfilerRecorderOptions.CollectOnlyOnCurrentThread)){if(!recorder.Valid)throw new InvalidOperationException("GC recorder unavailable");action();recorder.Stop();return recorder.Count==0?0:recorder.GetSample(0).Count;}}
    }
}
