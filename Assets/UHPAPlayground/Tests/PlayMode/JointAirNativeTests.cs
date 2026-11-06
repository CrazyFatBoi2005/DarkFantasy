using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UHPA.Trajectories;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class JointAirNativeTests
    {
        private readonly List<GameObject> objects=new List<GameObject>();private readonly List<IDisposable> resources=new List<IDisposable>();
        private static readonly Vector3 Origin=new Vector3(30,5,30);
        [UnityTearDown]public IEnumerator Cleanup(){foreach(var r in resources)r.Dispose();resources.Clear();foreach(var go in objects)if(go!=null){go.SetActive(false);UnityEngine.Object.DestroyImmediate(go);}objects.Clear();yield return null;}
        private BoxCollider Box(Vector3 point,Vector3 size){var go=new GameObject("Owned joint-air obstacle");objects.Add(go);go.layer=31;go.transform.position=Origin+point;var c=go.AddComponent<BoxCollider>();c.size=size;return c;}
        private LabBoxClearanceQuery Query(int capacity=32){var q=new LabBoxClearanceQuery(null,capacity,1<<31);resources.Add(q);return q;}
        private sealed class Analytic:IJointAirCoverProvider
        {
            public readonly JointRotationTree Tree;public readonly SwingBox Box;public readonly int Foot;
            public Analytic(bool rotateOnly=false){Box=new SwingBox(rotateOnly?new Vector3(.3f,.02f,.02f):Vector3.one*.025f);Foot=rotateOnly?0:1;Tree=rotateOnly?new JointRotationTree(new[]{new JointRotationNode(-1,Origin,1,Quaternion.Euler(0,-45,0),Quaternion.Euler(0,45,0))},new Pose(Vector3.zero,Quaternion.identity),1):new JointRotationTree(new[]{new JointRotationNode(-1,Origin,1,Quaternion.identity,Quaternion.Euler(0,0,90)),new JointRotationNode(0,Vector3.down,1,Quaternion.identity,Quaternion.identity)},new Pose(Vector3.zero,Quaternion.identity),1);}
            public JointAirFailure ValidateSnapshot()=>JointAirFailure.None;
            public JointAirFailure GetCover(float a,float b,float skin,out JointAirCover cover){cover=new JointAirCover(a,b,Tree.Evaluate(Foot,a).Pose,Box,Tree.WorldMotion(Foot,a,b),skin);return JointAirFailure.None;}
            public BoxSweep PoseBox(float t){var p=Tree.Evaluate(Foot,t).Pose;return new BoxSweep(p.position,p.position,Box.HalfExtents,p.rotation);}
        }
        private static JointAirPolicy Policy(int limit=128)=>new JointAirPolicy(limit,.0005f,.2f);
        [UnityTest]public IEnumerator ThinBarrierBetweenClearArcEndpointsIsNotSkipped()
        {
            var p=new Analytic();var mid=p.Tree.Evaluate(p.Foot,.5f).Pose.position-Origin;Box(mid,new Vector3(.0005f,.2f,.2f));UnityEngine.Physics.SyncTransforms();var q=Query();Assert.That(q.Check(p.PoseBox(0)).Succeeded,Is.True);Assert.That(q.Check(p.PoseBox(1)).Succeeded,Is.True);Assert.That(q.Check(p.PoseBox(.5f)).Failure,Is.EqualTo(SwingFailure.Blocked));var result=JointAirPlanner.Plan(p,q,Policy());Assert.That(result.Failure,Is.EqualTo(JointAirFailure.SubdivisionBudget));yield return null;
        }
        [UnityTest]public IEnumerator RotatingLongBoxHitsEvenWhenItsCenterDoesNotMove()
        {
            var p=new Analytic(true);Box(new Vector3(.29f,0,0),Vector3.one*.01f);UnityEngine.Physics.SyncTransforms();var q=Query();Assert.That(q.Check(p.PoseBox(0)).Succeeded,Is.True);Assert.That(q.Check(p.PoseBox(1)).Succeeded,Is.True);Assert.That(q.Check(p.PoseBox(.5f)).Failure,Is.EqualTo(SwingFailure.Blocked));Assert.That(JointAirPlanner.Plan(p,q,Policy()).Succeeded,Is.False);yield return null;
        }
        [UnityTest]public IEnumerator CoarseOverlapRefinesIntoACompletelyClearArc()
        {
            var p=new Analytic();Box(new Vector3(.25f,-.25f,0),Vector3.one*.03f);UnityEngine.Physics.SyncTransforms();var q=Query();p.GetCover(0,1,.0005f,out var coarse);Assert.That(q.Check(coarse.Sweep).Failure,Is.EqualTo(SwingFailure.Blocked));var result=JointAirPlanner.Plan(p,q,Policy());Assert.That(result.Succeeded,Is.True,result.Failure.ToString());Assert.That(result.Plan.Count,Is.GreaterThan(1));foreach(var t in new[]{0f,.25f,.5f,.75f,1f})Assert.That(q.Check(p.PoseBox(t)).Succeeded,Is.True);yield return null;
        }
        [UnityTest]public IEnumerator NativeBufferSaturationAndDisposedQueryFailClosed()
        {
            var p=new Analytic();Box(new Vector3(0,-1,0),Vector3.one*.2f);UnityEngine.Physics.SyncTransforms();var q=Query(1);var result=JointAirPlanner.Plan(p,q,new JointAirPolicy(8,.0005f,100));Assert.That(result.Failure,Is.EqualTo(JointAirFailure.BufferFull));q.Dispose();Assert.That(JointAirPlanner.Plan(p,q,Policy()).Failure,Is.EqualTo(JointAirFailure.QueryUnavailable));yield return null;
        }
        [UnityTest]public IEnumerator FloorIsAnObstacleAndHasNoImplicitContactPermission()
        {
            var p=new Analytic();Box(new Vector3(0,-1.04f,0),new Vector3(4,.1f,4));UnityEngine.Physics.SyncTransforms();Assert.That(JointAirPlanner.Plan(p,Query(),Policy()).Succeeded,Is.False);yield return null;
        }
        [Serializable]private sealed class Row{public string fixture,side;public bool passed;public int intervals,samples,queries;public float outside;}
        [Serializable]private sealed class Report{public List<Row> cases;}
        private LabJointAirCalibration Calibration(int body,bool right=false)
        {var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");var c=LabJointAirCalibration.Create(matrix.Fixtures[body],Origin,right);resources.Add(c);return c;}
        private static float Outside(LabJointAirCalibration c,JointAirCover cover)
        {
            float outside=0;for(int index=0;index<c.Capture.SourceCount;index++)
            {var skin=c.Capture.GetSource(index);var baked=new Mesh();try{skin.BakeMesh(baked,true);var points=baked.vertices;var selection=c.Capture.GetSelection(index);for(int i=0;i<selection.VertexCount;i++){var world=skin.transform.TransformPoint(points[selection.VertexIndices[i]]);var p=Quaternion.Inverse(cover.Sweep.Orientation)*(world-cover.Sweep.StartCenter);for(int axis=0;axis<3;axis++)outside=Mathf.Max(outside,Mathf.Abs(p[axis])-cover.Sweep.HalfExtents[axis]);}}finally{UnityEngine.Object.DestroyImmediate(baked);}}return outside;
        }
        [UnityTest]public IEnumerator ThreeBodiesBothFeetClearAirPlansCoverIndependentNativeGeometry()
        {
            var rows=new List<Row>();for(int body=0;body<3;body++)for(int side=0;side<2;side++)
            {
                var c=Calibration(body,side==1);var q=Query();UnityEngine.Physics.SyncTransforms();var result=JointAirPlanner.Plan(c,q,new JointAirPolicy(128,.0005f,.06f));Assert.That(result.Succeeded,Is.True,body+" "+side+" "+result.Failure);Assert.That(c.ValidateSnapshot(),Is.EqualTo(JointAirFailure.None));
                var row=new Row{fixture=c.Actor.name,side=side==0?"left":"right",intervals=result.Plan.Count,queries=result.Queries};rows.Add(row);
                for(int i=0;i<result.Plan.Count;i++){var cover=result.Plan[i];for(int sample=0;sample<=4;sample++){c.Preview(cover.Begin+(cover.End-cover.Begin)*sample/4);row.outside=Mathf.Max(row.outside,Outside(c,cover));row.samples++;}c.Restore();}row.passed=row.outside==0;Assert.That(row.passed,Is.True);c.Dispose();yield return null;
            }
            Directory.CreateDirectory("output/uhpa/stage-5/runs");File.WriteAllText("output/uhpa/stage-5/runs/joint-air-real-bodies.json",JsonUtility.ToJson(new Report{cases=rows},true));
        }
        private static long Events(Action action){using(var recorder=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal,"GC.Alloc",1,Unity.Profiling.ProfilerRecorderOptions.SumAllSamplesInFrame|Unity.Profiling.ProfilerRecorderOptions.CollectOnlyOnCurrentThread)){if(!recorder.Valid)throw new InvalidOperationException("GC recorder unavailable");action();recorder.Stop();return recorder.Count==0?0:recorder.GetSample(0).Count;}}
        [UnityTest]public IEnumerator WorldCoverArithmeticHasCalibratedZeroManagedAllocationsNotPlanner()
        {
            var c=Calibration(0);Assert.That(c.Capture.TryMeasure(out var frame,out _),Is.True);var pose=frame.Pose;var box=frame.Box;bool valid=true;Action calculate=()=>{for(int i=0;i<100;i++){var cover=new JointAirCover(0,1,pose,box,c.Program.WorldFootMotion(0,1),.0005f);valid&=cover.IsValid;}};calculate();Assert.That(Events(()=>{}),Is.Zero);Assert.That(Events(()=>{var bytes=new byte[1024];GC.KeepAlive(bytes);}),Is.GreaterThan(0));Assert.That(Events(calculate),Is.Zero);Assert.That(valid,Is.True);yield return null;
        }
        [UnityTest]public IEnumerator EmptyFirstRendererDoesNotBreakObstaclePointSelection()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");var fixture=matrix.Fixtures[0];var prefab=UnityEngine.Object.Instantiate(fixture.Prefab);objects.Add(prefab);prefab.SetActive(false);
            UHPA.Anatomy.RigBinding rig;UHPA.Anatomy.RigValidationReport report;Assert.That(UHPA.Anatomy.RigBinder.TryBind(prefab.transform.Find("Visual"),fixture.Profile,out rig,out report),Is.True);
            var skin=rig.Root.gameObject.AddComponent<SkinnedMeshRenderer>();var mesh=new Mesh();mesh.vertices=new[]{Vector3.zero,Vector3.right*.01f,Vector3.up*.01f};mesh.triangles=new[]{0,1,2};var head=rig[UHPA.Anatomy.BoneRole.Head];mesh.boneWeights=new[]{new BoneWeight{weight0=1},new BoneWeight{weight0=1},new BoneWeight{weight0=1}};mesh.bindposes=new[]{head.worldToLocalMatrix*skin.transform.localToWorldMatrix};skin.bones=new[]{head};skin.sharedMesh=mesh;
            try
            {
                var custom=new LabRigFixture("Empty first renderer","owned test",prefab,fixture.Profile);var c=LabJointAirCalibration.Create(custom,Origin);resources.Add(c);Assert.That(c.Capture.SourceCount,Is.GreaterThan(1));Assert.That(c.Capture.GetSelection(0).VertexCount,Is.Zero);Assert.That(LabJointAirDemo.TrySelectedPoint(c.Capture,out var point),Is.True);Assert.That(float.IsNaN(point.x),Is.False);c.Dispose();
            }
            finally{UnityEngine.Object.DestroyImmediate(prefab);UnityEngine.Object.DestroyImmediate(mesh);}
            yield return null;
        }
        [UnityTest]public IEnumerator OwnedCalibrationRestoresPoseAndRejectsStructureSourceAndDisposedChanges()
        {
            var c=Calibration(0);var before=new Quaternion[c.Program.Count];for(int i=0;i<before.Length;i++)before[i]=c.Program.Transform(i).localRotation;Assert.That(c.GetCover(.25f,.5f,.0005f,out _),Is.EqualTo(JointAirFailure.None));for(int i=0;i<before.Length;i++){var actual=c.Program.Transform(i).localRotation;double squared=(double)(actual.x-before[i].x)*(actual.x-before[i].x)+(double)(actual.y-before[i].y)*(actual.y-before[i].y)+(double)(actual.z-before[i].z)*(actual.z-before[i].z)+(double)(actual.w-before[i].w)*(actual.w-before[i].w);Assert.That(squared,Is.LessThan(1e-12),"Restored node="+i);}Assert.That(c.ValidateSnapshot(),Is.EqualTo(JointAirFailure.None));
            c.Rig[c.Leg.MiddleRole].localPosition+=Vector3.right*.01f;Assert.That(c.GetCover(0,1,.0005f,out _),Is.EqualTo(JointAirFailure.StructureChanged));c.Dispose();Assert.That(c.GetCover(0,1,.0005f,out _),Is.EqualTo(JointAirFailure.SourceUnavailable));
            var other=Calibration(0);var mesh=other.Capture.GetSource(0).sharedMesh;var vertices=mesh.vertices;vertices[0]+=Vector3.right*.001f;mesh.vertices=vertices;Assert.That(JointAirPlanner.Plan(other,Query(),Policy()).Failure,Is.EqualTo(JointAirFailure.SourceUnavailable));yield return null;
        }
    }
}
