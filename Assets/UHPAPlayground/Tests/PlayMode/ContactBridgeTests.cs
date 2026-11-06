using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UHPA.Trajectories;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class ContactBridgeTests
    {
        private static readonly Vector3 Origin=new Vector3(50,0,0);
        private GameObject root;
        private readonly List<IDisposable> resources=new List<IDisposable>();
        [UnitySetUp] public IEnumerator Setup(){root=new GameObject("Owned contact bridge fixture");root.transform.position=Origin;yield return null;}
        [UnityTearDown] public IEnumerator Cleanup(){foreach(var resource in resources)resource.Dispose();resources.Clear();if(root!=null){root.SetActive(false);UnityEngine.Object.DestroyImmediate(root);}yield return null;}
        private BoxCollider Box(Vector3 position,Vector3 size){var go=new GameObject("Owned contact obstacle");go.transform.SetParent(root.transform,false);go.transform.localPosition=position;var box=go.AddComponent<BoxCollider>();box.size=size;return box;}
        private LabBoxSupportCaps Registry(){var r=new LabBoxSupportCaps();resources.Add(r);return r;}
        private LabContactBoxClearanceQuery Query(LabBoxSupportCaps registry,int capacity=32,Transform excluded=null,int mask=UnityEngine.Physics.DefaultRaycastLayers){var q=new LabContactBoxClearanceQuery(registry,excluded,capacity,mask);resources.Add(q);return q;}
        private static ContactSwingPolicy Policy()=>new ContactSwingPolicy(new SwingPathPolicy(128,4,.001f,.02f),.02f,.5f,2,.2f,.002f,15);
        private ContactSwingRequest Request(LabBoxSupportCaps registry,out BoxCollider low,out BoxCollider high,bool down=false)
        {
            low=Box(new Vector3(0,-.1f,0),new Vector3(2,.2f,2));high=Box(new Vector3(1.5f,0,0),new Vector3(1,.2f,2));
            Assert.That(registry.TryRegisterTop(low,.002f,out var a),Is.True);Assert.That(registry.TryRegisterTop(high,.002f,out var b),Is.True);UnityEngine.Physics.SyncTransforms();
            var start=new Pose(Origin+new Vector3(.5f,0,0),Quaternion.identity);var end=new Pose(Origin+new Vector3(1.5f,.1f,0),Quaternion.Euler(0,30,0));var foot=new SwingBox(Vector3.one*.03f,Vector3.up*.03f);
            return down?new ContactSwingRequest(end,start,foot,Vector3.up,b,a):new ContactSwingRequest(start,end,foot,Vector3.up,a,b);
        }
        [UnityTest] public IEnumerator RealStepUpAndDownKeepStrictFreeSpaceAndExplicitContact()
        {
            var registry=Registry();var request=Request(registry,out _,out _);var query=Query(registry);var planner=new ContactSwingPlanner(query,Policy());
            var up=planner.Plan(request);Assert.That(up.Succeeded,Is.True,up.Failure+"/"+up.Phase+"/"+up.ClearanceFailure);
            var down=planner.Plan(new ContactSwingRequest(request.End,request.Start,request.Box,request.Up,request.EndSupport,request.StartSupport));Assert.That(down.Succeeded,Is.True,down.Failure+"/"+down.Phase);
            Assert.That(query.FreeSpace.Check(up.Path.ReleaseSweep.Sweep).Succeeded,Is.False,"Public free query must still reject the floor contact");
            Assert.That(up.Path.ReleaseSweep.RespectsPlane&&up.Path.LandingSweep.RespectsPlane,Is.True);yield return null;
        }
        [UnityTest] public IEnumerator NeighbouringChildUnderTheSameOwnerIsNotExempted()
        {
            var registry=Registry();var request=Request(registry,out var low,out _);var obstacle=Box(new Vector3(.5f,.15f,0),new Vector3(.03f,.03f,.03f));obstacle.transform.SetParent(low.transform,true);UnityEngine.Physics.SyncTransforms();
            var result=new ContactSwingPlanner(Query(registry),Policy()).Plan(request);Assert.That(result.Succeeded,Is.False);Assert.That(result.Phase,Is.EqualTo(ContactPhase.Release));yield return null;
        }
        [UnityTest] public IEnumerator TransferAndLandingObstaclesReportTheirOwnPhase()
        {
            var registry=Registry();var request=Request(registry,out _,out _);var planner=new ContactSwingPlanner(Query(registry),Policy());var clear=planner.Plan(request);Assert.That(clear.Succeeded,Is.True);
            var air=(clear.Path.AirStart.position+clear.Path.AirEnd.position)*.5f-Origin+Vector3.up*.03f;var obstacle=Box(air,Vector3.one*.02f);UnityEngine.Physics.SyncTransforms();var transfer=planner.Plan(request);Assert.That(transfer.Phase,Is.EqualTo(ContactPhase.Transfer));Assert.That(transfer.Succeeded,Is.False);
            obstacle.transform.localPosition=new Vector3(1.5f,.18f,0);UnityEngine.Physics.SyncTransforms();var landing=planner.Plan(request);Assert.That(landing.Phase,Is.EqualTo(ContactPhase.Landing));Assert.That(landing.Succeeded,Is.False);yield return null;
        }
        [UnityTest] public IEnumerator CanonicalPlaneAndFiniteFaceCannotBeForged()
        {
            var registry=Registry();var request=Request(registry,out _,out _);var query=Query(registry);var cap=request.StartSupport;
            var forged=new SupportCap(cap.Id,cap.Revision,cap.Point-Vector3.up,Vector3.up,1);
            var deep=new SupportedBoxSweep(new BoxSweep(Origin+new Vector3(.5f,-.1f,0),Origin+new Vector3(.5f,.2f,0),Vector3.one*.03f,Quaternion.identity),forged);
            Assert.That(query.CheckContact(deep).Succeeded,Is.False);
            var outside=new SupportedBoxSweep(new BoxSweep(Origin+new Vector3(-3,.03f,0),Origin+new Vector3(-3,.2f,0),Vector3.one*.031f,Quaternion.identity),cap);
            Assert.That(query.CheckContact(outside).Succeeded,Is.False,"An infinite plane is not a finite supporting face");yield return null;
        }
        [UnityTest] public IEnumerator GeometryLifecycleAndDisposedRegistriesRetireTokens()
        {
            var registry=Registry();var box=Box(new Vector3(0,-.1f,0),new Vector3(2,.2f,2));Assert.That(registry.TryRegisterTop(box,.002f,out var original),Is.True);box.center=Vector3.right*.1f;Assert.That(registry.TryResolve(original,out _),Is.False);box.center=Vector3.zero;Assert.That(registry.TryResolve(original,out _),Is.False);
            Assert.That(registry.TryRegisterTop(box,.002f,out var resized),Is.True);box.size+=Vector3.one*.1f;Assert.That(registry.TryResolve(resized,out _),Is.False);
            Assert.That(registry.TryRegisterTop(box,.002f,out var moved),Is.True);box.transform.localPosition+=Vector3.up*.1f;Assert.That(registry.TryResolve(moved,out _),Is.False);
            Assert.That(registry.TryRegisterTop(box,.002f,out var layered),Is.True);box.gameObject.layer=2;Assert.That(registry.TryResolve(layered,out _),Is.False);
            Assert.That(registry.TryRegisterTop(box,.002f,out var disabled),Is.True);box.enabled=false;Assert.That(registry.TryResolve(disabled,out _),Is.False);box.enabled=true;Assert.That(registry.TryResolve(disabled,out _),Is.False);
            Assert.That(registry.TryRegisterTop(box,.002f,out var final),Is.True);registry.Dispose();Assert.That(registry.TryResolve(final,out _),Is.False);yield return null;
        }
        [UnityTest] public IEnumerator UnsupportedShapesShearAndNegativeScaleDoNotIssuePermissions()
        {
            var registry=Registry();var go=new GameObject("Owned sphere");go.transform.SetParent(root.transform,false);Assert.That(registry.TryRegisterTop(go.AddComponent<SphereCollider>(),.002f,out _),Is.False);
            var box=Box(Vector3.zero,Vector3.one);box.transform.localScale=new Vector3(-1,1,1);Assert.That(registry.TryRegisterTop(box,.002f,out _),Is.False);box.transform.localScale=Vector3.one;root.transform.localScale=new Vector3(2,1,1);box.transform.localRotation=Quaternion.Euler(0,0,30);Assert.That(registry.TryRegisterTop(box,.002f,out _),Is.False);yield return null;
        }
        [UnityTest] public IEnumerator PositiveNonUniformScaleAndTiltHaveAnAuthoritativeTopFace()
        {
            root.transform.localRotation=Quaternion.Euler(0,0,8);root.transform.localScale=new Vector3(1.3f,1.2f,.9f);var box=Box(new Vector3(0,-.1f,0),new Vector3(2,.2f,2));var registry=Registry();Assert.That(registry.TryRegisterTop(box,.002f,out var cap),Is.True);Assert.That(Vector3.Angle(cap.Normal,root.transform.up),Is.LessThan(.001f));UnityEngine.Physics.SyncTransforms();
            var sweep=new SupportedBoxSweep(new BoxSweep(cap.Point+cap.Normal*.03f,cap.Point+cap.Normal*.2f,Vector3.one*.031f,root.transform.rotation),cap);Assert.That(Query(registry).CheckContact(sweep).Succeeded,Is.True);yield return null;
        }
        [UnityTest] public IEnumerator DynamicDestroyedOrDisposedObjectsNeverKeepAUsablePermission()
        {
            var registry=Registry();var box=Box(Vector3.zero,Vector3.one);var body=box.gameObject.AddComponent<Rigidbody>();body.isKinematic=true;Assert.That(registry.TryRegisterTop(box,.002f,out _),Is.False);UnityEngine.Object.DestroyImmediate(body);Assert.That(registry.TryRegisterTop(box,.002f,out var cap),Is.True);UnityEngine.Object.DestroyImmediate(box);Assert.That(registry.TryResolve(cap,out _),Is.False);
            var request=Request(registry,out _,out _);var query=Query(registry);var result=new ContactSwingPlanner(query,Policy()).Plan(request);Assert.That(result.Succeeded,Is.True);query.Dispose();Assert.That(query.TryResolve(request.StartSupport,out _),Is.False);Assert.That(query.CheckContact(result.Path.ReleaseSweep).Succeeded,Is.False);yield return null;
        }
        [UnityTest] public IEnumerator ExcludedLayersSelfAndFullBuffersNeverGrantAContact()
        {
            var registry=Registry();var request=Request(registry,out var low,out _);var path=new ContactSwingPlanner(Query(registry),Policy()).Plan(request).Path;Assert.That(path.IsValid,Is.True);
            Assert.That(Query(registry,32,root.transform).CheckContact(path.ReleaseSweep).Succeeded,Is.False);Assert.That(Query(registry,32,null,0).CheckContact(path.ReleaseSweep).Succeeded,Is.False);
            Assert.That(Query(registry,1).CheckContact(path.ReleaseSweep).Succeeded,Is.False);low.isTrigger=true;Assert.That(Query(registry).CheckContact(path.ReleaseSweep).Succeeded,Is.False);yield return null;
        }
        [UnityTest] public IEnumerator WarmContactPlanningHasCalibratedZeroManagedAllocations()
        {
            var registry=Registry();var request=Request(registry,out _,out _);var planner=new ContactSwingPlanner(Query(registry),Policy());for(int i=0;i<30;i++)planner.Plan(request);Assert.That(Events(()=>{}),Is.Zero);Assert.That(Events(()=>{var data=new byte[1024];GC.KeepAlive(data);}),Is.GreaterThan(0));bool succeeded=true;var count=Events(()=>{for(int i=0;i<100;i++)succeeded&=planner.Plan(request).Succeeded;});Assert.That(succeeded,Is.True);Assert.That(count,Is.Zero);yield return null;
        }
        private static long Events(Action action){using(var recorder=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal,"GC.Alloc",1,Unity.Profiling.ProfilerRecorderOptions.SumAllSamplesInFrame|Unity.Profiling.ProfilerRecorderOptions.CollectOnlyOnCurrentThread)){if(!recorder.Valid)throw new InvalidOperationException("GC recorder unavailable");action();recorder.Stop();return recorder.Count==0?0:recorder.GetSample(0).Count;}}
    }
}
