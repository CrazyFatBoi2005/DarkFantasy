using System;
using System.Collections;
using NUnit.Framework;
using UHPA.Contacts;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class PhysicsSupportQueryTests
    {
        private static readonly Vector3 Origin=new Vector3(50,0,0);
        private static SupportProbeRequest Request(Vector3? point=null,Vector3? joint=null,float maximum=1.5f,float slope=30)=>new SupportProbeRequest(joint??Origin+Vector3.up,point??Origin,Quaternion.identity,Vector3.zero,Vector3.up,1,1,0,maximum,slope);
        private static long AllocationEvents(Action action)
        {
            var options=Unity.Profiling.ProfilerRecorderOptions.SumAllSamplesInFrame|Unity.Profiling.ProfilerRecorderOptions.CollectOnlyOnCurrentThread;
            using(var recorder=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal,"GC.Alloc",1,options))
            {
                if(!recorder.Valid)throw new InvalidOperationException("Unity allocation recorder unavailable; no zero-allocation claim is possible.");
                action();recorder.Stop();return recorder.Count==0?0:recorder.GetSample(0).Count;
            }
        }
        private sealed class Fixture:IDisposable
        {
            public readonly GameObject Root=new GameObject("Owned support query fixture");
            public Fixture(){Root.transform.position=Origin;}
            public BoxCollider Box(string name,Vector3 local,Vector3 size,Transform parent=null)
            {var go=new GameObject(name);go.transform.SetParent(parent??Root.transform,false);go.transform.localPosition=local;var box=go.AddComponent<BoxCollider>();box.size=size;return box;}
            public BoxCollider Floor()=>Box("Owned floor",Vector3.down*.1f,new Vector3(4,.2f,4));
            public void Dispose(){UnityEngine.Object.DestroyImmediate(Root);}
        }
        [UnityTest]
        public IEnumerator FlatFloorHasStableIdentityAndDoesNotAllocateOnTheWarmProbePath()
        {
            using(var f=new Fixture())using(var query=new LabPhysicsSupportQuery())
            {
                f.Floor();UnityEngine.Physics.SyncTransforms();var request=Request();var first=query.Probe(request);Assert.That(first.Succeeded,Is.True,first.Failure.ToString());
                for(int i=0;i<30;i++)query.Probe(request);
                Assert.That(AllocationEvents(()=>{}),Is.Zero,"The recorder must not invent allocations in an empty region.");
                Assert.That(AllocationEvents(()=>{var calibration=new byte[1024];GC.KeepAlive(calibration);}),Is.GreaterThan(0),"Allocation measurement must first detect a known array.");
                bool success=true;ulong id=first.Hit.Frame.Id;
                long allocated=AllocationEvents(()=>{for(int i=0;i<100;i++){var result=query.Probe(request);success&=result.Succeeded&&result.Hit.Frame.Id==id;}});
                Assert.That(success,Is.True);Assert.That(allocated,Is.Zero,"A warmed fixed-buffer query must not allocate managed arrays/objects per probe.");
                Assert.That(Vector3.Distance(first.Hit.Point,Origin),Is.LessThan(1e-5f));
                SupportFrame frame;Assert.That(query.TryGetFrame(id,out frame),Is.True);Assert.That(frame.Id,Is.EqualTo(id));
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator NearestPhysicalBlockerWinsEvenWhenTheFloorIsAlsoReachable()
        {
            using(var f=new Fixture())using(var query=new LabPhysicsSupportQuery())
            {
                f.Floor();f.Box("Owned raised blocker",Vector3.up*.4f,new Vector3(.5f,.2f,.5f));UnityEngine.Physics.SyncTransforms();
                var result=query.Probe(Request());Assert.That(result.Succeeded,Is.True,result.Failure.ToString());Assert.That(result.Hit.Point.y,Is.EqualTo(.5f).Within(1e-5f));
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator SteepNearestBlockerCannotBeReplacedWithTheHiddenFloor()
        {
            using(var f=new Fixture())using(var query=new LabPhysicsSupportQuery())
            {
                f.Floor();var blocker=f.Box("Owned steep blocker",Vector3.up*.4f,new Vector3(.5f,.1f,.5f));blocker.transform.rotation=Quaternion.Euler(0,0,35);UnityEngine.Physics.SyncTransforms();
                Assert.That(query.Probe(Request(slope:15)).Failure,Is.EqualTo(SupportProbeFailure.TooSteep));
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator UnreachableNearestBlockerCannotBeReplacedWithTheHiddenFloor()
        {
            using(var f=new Fixture())using(var query=new LabPhysicsSupportQuery())
            {
                f.Floor();f.Box("Owned unreachable blocker",Vector3.up*.6f,new Vector3(.5f,.2f,.5f));UnityEngine.Physics.SyncTransforms();
                Assert.That(query.Probe(Request(joint:Origin+Vector3.up*.2f,maximum:.3f)).Failure,Is.EqualTo(SupportProbeFailure.OutOfReach));
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator SelfChildrenAndTriggersAreIgnored()
        {
            using(var f=new Fixture())
            {
                f.Floor();var actor=new GameObject("Owned actor exclusion root");actor.transform.SetParent(f.Root.transform,false);
                f.Box("Owned self collider",Vector3.up*.5f,Vector3.one*.4f,actor.transform);
                f.Box("Owned trigger",Vector3.up*.7f,Vector3.one*.2f).isTrigger=true;UnityEngine.Physics.SyncTransforms();
                using(var query=new LabPhysicsSupportQuery(actor.transform))
                {var result=query.Probe(Request());Assert.That(result.Succeeded,Is.True,result.Failure.ToString());Assert.That(result.Hit.Point.y,Is.EqualTo(0).Within(1e-5f));}
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator NoHitInvalidInputAndFullBufferAreExplicitFailures()
        {
            using(var f=new Fixture())using(var query=new LabPhysicsSupportQuery(capacity:2))
            {
                UnityEngine.Physics.SyncTransforms();Assert.That(query.Probe(Request()).Failure,Is.EqualTo(SupportProbeFailure.NoSurface));Assert.That(query.Probe(default).Failure,Is.EqualTo(SupportProbeFailure.InvalidRequest));
                f.Floor();f.Box("Owned upper",Vector3.up*.6f,Vector3.one*.1f);f.Box("Owned middle",Vector3.up*.3f,Vector3.one*.1f);UnityEngine.Physics.SyncTransforms();
                Assert.That(query.Probe(Request()).Failure,Is.EqualTo(SupportProbeFailure.BufferFull));
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator GradualShapeChangesCannotEvadeRevisionByUpdatingTheComparisonBaseline()
        {
            using(var f=new Fixture())using(var query=new LabPhysicsSupportQuery())
            {
                var floor=f.Floor();UnityEngine.Physics.SyncTransforms();var first=query.Probe(Request());SupportFrame frame=first.Hit.Frame;
                for(int i=1;i<=8;i++){floor.transform.localScale=new Vector3(1+i*.000025f,1,1);Assert.That(query.TryGetFrame(first.Hit.Frame.Id,out frame),Is.True);}
                Assert.That(frame.Revision,Is.GreaterThan(first.Hit.Frame.Revision),"Cumulative shape change is measured against the captured revision, not only the previous tiny change.");
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator MovingAChildColliderInsideItsMarkerInvalidatesTheOldGeometry()
        {
            using(var f=new Fixture())using(var query=new LabPhysicsSupportQuery())
            {
                f.Root.AddComponent<LabSurfaceIdentity>().Initialize("owned child support");var floor=f.Floor();UnityEngine.Physics.SyncTransforms();var first=query.Probe(Request());
                floor.transform.localPosition+=Vector3.right*.01f;SupportFrame moved;Assert.That(query.TryGetFrame(first.Hit.Frame.Id,out moved),Is.True);Assert.That(moved.Revision,Is.GreaterThan(first.Hit.Frame.Revision));
                floor.transform.localRotation=Quaternion.Euler(0,15,0);SupportFrame rotated;Assert.That(query.TryGetFrame(first.Hit.Frame.Id,out rotated),Is.True);Assert.That(rotated.Revision,Is.GreaterThan(moved.Revision));
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator DestroyingTheExcludedActorDoesNotTurnItsQueryIntoAnUnfilteredWorldQuery()
        {
            using(var f=new Fixture())
            {
                f.Floor();var actor=new GameObject("Owned excluded actor");actor.transform.SetParent(f.Root.transform,false);
                using(var query=new LabPhysicsSupportQuery(actor.transform))
                {UnityEngine.Physics.SyncTransforms();Assert.That(query.Probe(Request()).Succeeded,Is.True);UnityEngine.Object.DestroyImmediate(actor);Assert.That(query.Probe(Request()).Failure,Is.EqualTo(SupportProbeFailure.QueryUnavailable));}
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator IndependentRegistriesCannotReuseEachOthersSupportIdentity()
        {
            using(var f=new Fixture())using(var a=new LabPhysicsSupportQuery())using(var b=new LabPhysicsSupportQuery())
            {
                f.Floor();UnityEngine.Physics.SyncTransforms();var first=a.Probe(Request());var other=b.Probe(Request());Assert.That(first.Hit.Frame.Id,Is.Not.EqualTo(other.Hit.Frame.Id));SupportFrame frame;Assert.That(b.TryGetFrame(first.Hit.Frame.Id,out frame),Is.False);
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator StartingInsideAnExternalSolidCannotAcceptTheFloorBehindIt()
        {
            using(var f=new Fixture())using(var query=new LabPhysicsSupportQuery())
            {
                f.Floor();f.Box("Owned box containing ray origin",Vector3.up,Vector3.one);UnityEngine.Physics.SyncTransforms();
                var result=query.Probe(Request());Assert.That(result.Succeeded,Is.False,"A ray starting inside the outer solid must not accept the hidden floor.");
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator StartingInsideTheExcludedActorStillAllowsAnExternalFloor()
        {
            using(var f=new Fixture())
            {
                f.Floor();var actor=new GameObject("Owned actor around origin");actor.transform.SetParent(f.Root.transform,false);f.Box("Owned actor volume",Vector3.up,Vector3.one,actor.transform);UnityEngine.Physics.SyncTransforms();
                using(var query=new LabPhysicsSupportQuery(actor.transform)){var result=query.Probe(Request());Assert.That(result.Succeeded,Is.True,result.Failure.ToString());Assert.That(result.Hit.Point.y,Is.EqualTo(0).Within(1e-5f));}
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator AcceptedPhysicalSlopeUsesItsNormalForTheSoleOffset()
        {
            using(var f=new Fixture())using(var query=new LabPhysicsSupportQuery())
            {
                var floor=f.Floor();floor.transform.rotation=Quaternion.Euler(0,0,20);UnityEngine.Physics.SyncTransforms();
                var request=new SupportProbeRequest(Origin+Vector3.up,Origin,Quaternion.identity,Vector3.down*.1f,Vector3.up,1,1,0,1.5f,30);
                var result=query.Probe(request);Assert.That(result.Succeeded,Is.True,result.Failure.ToString());
                Assert.That(Vector3.Angle(result.Hit.Normal,Quaternion.Euler(0,0,20)*Vector3.up),Is.LessThan(.01f));Assert.That(Vector3.Distance(result.JointPose.position-result.Hit.Point,result.Hit.Normal*.1f),Is.LessThan(1e-5f));
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator RealMovingSurfaceKeepsTheSameRevisionAndContactAtThreeTimesteps()
        {
            foreach(float dt in new[]{1f/30,1f/60,1f/120})
            using(var f=new Fixture())using(var query=new LabPhysicsSupportQuery())
            {
                f.Root.AddComponent<LabSurfaceIdentity>().Initialize("owned continuous platform");f.Floor();UnityEngine.Physics.SyncTransforms();
                var local=Vector3.right*.2f;var first=query.Probe(Request(Origin+local,Origin+local+Vector3.up));SupportAnchor anchor;SupportFailure failure;
                Assert.That(first.Succeeded,Is.True);Assert.That(SupportAnchor.TryCapture(first.Hit.Frame,first.ContactPose,first.Hit.Normal,new SupportMotionLimits(.05f,10,30,Vector3.up),out anchor,out failure),Is.True);
                for(int i=1;i<=Mathf.CeilToInt(6/dt);i++)
                {
                    float t=i*dt;float phase=t<=3?t:6-t;var rotation=Quaternion.Euler(0,phase*20,0);var position=Origin+Vector3.forward*(phase*.1f);
                    f.Root.transform.SetPositionAndRotation(position,rotation);UnityEngine.Physics.SyncTransforms();var expected=position+rotation*local;
                    var probe=query.Probe(Request(expected,expected+Vector3.up));Assert.That(probe.Succeeded,Is.True,probe.Failure.ToString());Assert.That(probe.Hit.Frame.Id,Is.EqualTo(first.Hit.Frame.Id));Assert.That(probe.Hit.Frame.Revision,Is.EqualTo(first.Hit.Frame.Revision),"Rigid movement must not be mistaken for a geometry edit.");
                    var result=anchor.Resolve(query,dt);Assert.That(result.Succeeded,Is.True,result.Failure.ToString());Assert.That(Vector3.Distance(result.Pose.position,expected),Is.LessThan(1e-5f));
                }
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator LayerMaskIsAppliedBeforeChoosingTheNearestHit()
        {
            using(var f=new Fixture())using(var query=new LabPhysicsSupportQuery(layerMask:1<<30))
            {
                var floor=f.Floor();floor.gameObject.layer=30;f.Box("Owned excluded layer blocker",Vector3.up*.5f,Vector3.one*.2f);UnityEngine.Physics.SyncTransforms();
                var result=query.Probe(Request());Assert.That(result.Succeeded,Is.True,result.Failure.ToString());Assert.That(result.Hit.Point.y,Is.EqualTo(0).Within(1e-5f));
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator MarkerPivotMovesAnExistingAnchorWithTranslationAndYaw()
        {
            using(var f=new Fixture())using(var query=new LabPhysicsSupportQuery())
            {
                f.Root.AddComponent<LabSurfaceIdentity>().Initialize("owned moving support");f.Floor();UnityEngine.Physics.SyncTransforms();
                var point=Origin+Vector3.right*.2f;var hit=query.Probe(Request(point,point+Vector3.up));Assert.That(hit.Succeeded,Is.True);
                SupportAnchor anchor;SupportFailure failure;Assert.That(SupportAnchor.TryCapture(hit.Hit.Frame,hit.ContactPose,hit.Hit.Normal,new SupportMotionLimits(.2f,30,30,Vector3.up),out anchor,out failure),Is.True);
                var rotation=Quaternion.Euler(0,15,0);f.Root.transform.SetPositionAndRotation(Origin+Vector3.forward*.01f,rotation);UnityEngine.Physics.SyncTransforms();
                var result=anchor.Resolve(query,.02f);Assert.That(result.Succeeded,Is.True,result.Failure.ToString());Assert.That(Vector3.Distance(result.Pose.position,Origin+Vector3.forward*.01f+rotation*Vector3.right*.2f),Is.LessThan(1e-5f));
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator DisabledThenEnabledColliderInvalidatesTheOldRevision()
        {
            using(var f=new Fixture())using(var query=new LabPhysicsSupportQuery())
            {
                var floor=f.Floor();UnityEngine.Physics.SyncTransforms();var hit=query.Probe(Request());SupportAnchor anchor;SupportFailure failure;
                Assert.That(SupportAnchor.TryCapture(hit.Hit.Frame,hit.ContactPose,hit.Hit.Normal,new SupportMotionLimits(.2f,30,30,Vector3.up),out anchor,out failure),Is.True);
                floor.enabled=false;Assert.That(anchor.Resolve(query,.02f).Failure,Is.EqualTo(SupportFailure.Unavailable));
                floor.enabled=true;UnityEngine.Physics.SyncTransforms();Assert.That(anchor.Resolve(query,.02f).Failure,Is.EqualTo(SupportFailure.IdentityChanged));
                Assert.That(query.Probe(Request()).Hit.Frame.Revision,Is.GreaterThan(hit.Hit.Frame.Revision));
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator DestroyedAndRecreatedSurfaceHasANewIdentity()
        {
            using(var f=new Fixture())using(var query=new LabPhysicsSupportQuery())
            {
                var floor=f.Floor();UnityEngine.Physics.SyncTransforms();var first=query.Probe(Request());Assert.That(first.Succeeded,Is.True);UnityEngine.Object.DestroyImmediate(floor.gameObject);
                SupportFrame frame;Assert.That(query.TryGetFrame(first.Hit.Frame.Id,out frame),Is.False);f.Floor();UnityEngine.Physics.SyncTransforms();
                var next=query.Probe(Request());Assert.That(next.Succeeded,Is.True);Assert.That(next.Hit.Frame.Id,Is.Not.EqualTo(first.Hit.Frame.Id));
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator ScaleAndExplicitShapeInvalidationChangeTheRevision()
        {
            using(var f=new Fixture())using(var registry=new LabSupportFrameRegistry())using(var query=new LabPhysicsSupportQuery(registry:registry))
            {
                var floor=f.Floor();UnityEngine.Physics.SyncTransforms();var first=query.Probe(Request());Assert.That(first.Succeeded,Is.True);
                floor.transform.localScale=new Vector3(2,1,2);SupportFrame scaled;Assert.That(query.TryGetFrame(first.Hit.Frame.Id,out scaled),Is.True);Assert.That(scaled.Revision,Is.GreaterThan(first.Hit.Frame.Revision));
                registry.Invalidate(floor);SupportFrame invalidated;Assert.That(query.TryGetFrame(first.Hit.Frame.Id,out invalidated),Is.True);Assert.That(invalidated.Revision,Is.GreaterThan(scaled.Revision));
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator DisposingAQueryDoesNotDisposeABorrowedSharedRegistry()
        {
            using(var f=new Fixture())using(var registry=new LabSupportFrameRegistry())
            {
                f.Floor();UnityEngine.Physics.SyncTransforms();var a=new LabPhysicsSupportQuery(registry:registry);using(var b=new LabPhysicsSupportQuery(registry:registry))
                {
                    var first=a.Probe(Request());var second=b.Probe(Request());Assert.That(first.Hit.Frame.Id,Is.EqualTo(second.Hit.Frame.Id));a.Dispose();Assert.That(a.Probe(Request()).Failure,Is.EqualTo(SupportProbeFailure.QueryUnavailable));Assert.That(b.Probe(Request()).Succeeded,Is.True);
                    registry.Dispose();Assert.That(b.Probe(Request()).Failure,Is.EqualTo(SupportProbeFailure.QueryUnavailable));
                }
            }
            yield return null;
        }
    }
}
