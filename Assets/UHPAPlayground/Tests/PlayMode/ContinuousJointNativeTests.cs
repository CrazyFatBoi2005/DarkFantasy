using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Locomotion;
using UHPA.Trajectories;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class ContinuousJointNativeTests
    {
        private readonly List<GameObject> actors=new List<GameObject>();private readonly List<SkinnedFootVolumeCapture> captures=new List<SkinnedFootVolumeCapture>();private readonly List<Mesh> meshes=new List<Mesh>();
        private string fixtureName;
        [UnityTearDown] public IEnumerator Cleanup(){foreach(var c in captures)c.Dispose();captures.Clear();foreach(var a in actors)if(a!=null){a.SetActive(false);UnityEngine.Object.DestroyImmediate(a);}actors.Clear();foreach(var mesh in meshes)if(mesh!=null)UnityEngine.Object.DestroyImmediate(mesh);meshes.Clear();yield return null;}
        private SkinnedFootVolumeCapture Fixture(int body,bool right,out RigBinding rig,out HumanoidMeasurements anatomy,out LimbAnatomy leg)
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");var f=matrix.Fixtures[body];var actor=UnityEngine.Object.Instantiate(f.Prefab);actors.Add(actor);foreach(var animator in actor.GetComponentsInChildren<Animator>(true))animator.enabled=false;
            fixtureName=f.Name;
            foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))if(skin.sharedMesh!=null){var mesh=UnityEngine.Object.Instantiate(skin.sharedMesh);meshes.Add(mesh);skin.sharedMesh=mesh;}
            Assert.That(RigBinder.TryBind(actor.transform.Find("Visual"),f.Profile,out rig,out _),Is.True);anatomy=HumanoidMeasurements.Capture(rig);leg=right?anatomy.RightLeg:anatomy.LeftLeg;var policy=new FootRegionPolicy(.5f,leg.LowerLength*.2f,leg.LowerLength*.9f,leg.Reach,200000,200000,anatomy.Height*.0001f);Assert.That(SkinnedFootVolumeCapture.TryCapture(rig,leg,policy,out var capture,out var reason),Is.True,reason.ToString());captures.Add(capture);return capture;
        }
        private static FootJointProgram Program(SkinnedFootVolumeCapture capture,RigBinding rig,LimbAnatomy leg)
        {
            var targets=new[]{new JointRotationTarget(rig[leg.UpperRole],rig[leg.UpperRole].localRotation*Quaternion.Euler(8,2,0)),new JointRotationTarget(rig[leg.MiddleRole],rig[leg.MiddleRole].localRotation*Quaternion.Euler(12,0,0)),new JointRotationTarget(rig[leg.EndRole],rig[leg.EndRole].localRotation*Quaternion.Euler(15,-4,0))};Assert.That(FootJointProgram.TryCapture(capture,rig.Root,targets,out var program,out var failure),Is.True,failure.ToString());return program;
        }
        private static void ApplyOwned(FootJointProgram program,float t){for(int i=0;i<program.Count;i++)program.Transform(i).localRotation=program.Tree.LocalRotation(i,t);}
        private static float Outside(SkinnedFootVolumeCapture capture,FootJointCertificate certificate,Pose pose)
        {
            float worst=0;int count=0;var inverse=Quaternion.Inverse(pose.rotation);
            for(int source=0;source<capture.SourceCount;source++)
            {var skin=capture.GetSource(source);var baked=new Mesh();try{skin.BakeMesh(baked,true);var points=baked.vertices;var selection=capture.GetSelection(source);for(int i=0;i<selection.VertexCount;i++){var p=inverse*(skin.transform.TransformPoint(points[selection.VertexIndices[i]])-pose.position)-certificate.Envelope.Box.CenterOffset;var half=certificate.Envelope.Box.HalfExtents;worst=Mathf.Max(worst,Mathf.Max(Mathf.Abs(p.x)-half.x,Mathf.Max(Mathf.Abs(p.y)-half.y,Mathf.Abs(p.z)-half.z)));count++;}}finally{UnityEngine.Object.DestroyImmediate(baked);}}
            Assert.That(count,Is.EqualTo(capture.VertexCount));return worst;
        }
        [Serializable] private sealed class Row{public string fixture,side,failure;public float begin,end,outside;public double expansion;public int samples,vertices;public bool passed;}
        [Serializable] private sealed class Report{public string scope="Analytic nominal-uniform quaternion programs with explicit fixed near-uniform import perturbation allowance; no arbitrary IK or collision certificate.";public List<Row> cases;}
        [UnityTest] public IEnumerator ThreeBodiesBothFeetContinuousWholeAndSubintervalProgramsCoverRealBakedGeometry()
        {
            var rows=new List<Row>();
            for(int body=0;body<3;body++)for(int side=0;side<2;side++)
            {
                var capture=Fixture(body,side==1,out var rig,out var anatomy,out var leg);var program=Program(capture,rig,leg);var policy=new FootEnvelopePolicy(leg.Reach*2,anatomy.Height*.0001f,100);var whole=program.CertifyInterval(0,1,policy);Assert.That(whole.Succeeded,Is.True,whole.Failure+" "+whole.EnvelopeFailure);
                for(int interval=0;interval<5;interval++)
                {
                    float begin=interval==0?0:(interval-1)*.25f,end=interval==0?1:interval*.25f;ApplyOwned(program,begin);var result=interval==0?whole:program.CertifyInterval(begin,end,policy);Assert.That(result.Succeeded,Is.True,result.Failure+" "+result.EnvelopeFailure);
                    var row=new Row{fixture=fixtureName,side=leg.EndRole.ToString(),begin=begin,end=end,expansion=result.Certificate.Envelope.Expansion,vertices=capture.VertexCount};rows.Add(row);
                    try{for(int step=0;step<=20;step++){float phase=begin+(end-begin)*step/20;ApplyOwned(program,phase);Assert.That(result.Certificate.ValidateCurrent(phase,out var pose),Is.EqualTo(JointProgramFailure.None),"phase="+phase);row.outside=Mathf.Max(row.outside,Outside(capture,result.Certificate,pose));row.samples++;}row.passed=row.outside==0;if(interval>0)Assert.That(result.Certificate.Envelope.Expansion,Is.LessThanOrEqualTo(whole.Certificate.Envelope.Expansion));}
                    catch(Exception e){row.passed=false;row.failure=e.Message;}yield return null;
                }
                ApplyOwned(program,0);actors[actors.Count-1].SetActive(false);
            }
            Directory.CreateDirectory("output/uhpa/stage-5/runs");File.WriteAllText("output/uhpa/stage-5/runs/continuous-joint-programs.json",JsonUtility.ToJson(new Report{cases=rows},true));foreach(var row in rows)Assert.That(row.passed,Is.True,row.fixture+" "+row.side+" "+row.begin+" "+row.failure);
        }
        [UnityTest] public IEnumerator LocalTranslationScaleParentPoseAndUnexpectedRotationRevokeProgramWitness()
        {
            for(int variant=0;variant<6;variant++)
            {
                var capture=Fixture(0,false,out var rig,out var anatomy,out var leg);var program=Program(capture,rig,leg);var policy=new FootEnvelopePolicy(leg.Reach*2,.0001f,100);var result=program.CertifyInterval(0,1,policy);Assert.That(result.Succeeded,Is.True);var node=rig[leg.MiddleRole];
                if(variant==0)node.localPosition+=Vector3.right*.01f;else if(variant==1)node.localScale*=1.1f;else if(variant==2)rig.Root.parent.position+=Vector3.right;else if(variant==3)node.localRotation*=Quaternion.Euler(5,0,0);else if(variant==4)new GameObject("Owned unexpected child").transform.SetParent(node,false);else node.SetParent(rig.Root,true);
                var reason=result.Certificate.ValidateCurrent(0,out _);Assert.That(reason,Is.EqualTo(variant==3?JointProgramFailure.PoseMismatch:JointProgramFailure.StructureChanged));actors[actors.Count-1].SetActive(false);yield return null;
            }
        }
        [UnityTest] public IEnumerator WrongReferenceUnsupportedScaleAndOutOfIntervalNeverCertify()
        {
            var capture=Fixture(1,false,out var rig,out _,out var leg);var program=Program(capture,rig,leg);var policy=new FootEnvelopePolicy(leg.Reach*2,.0001f,100);Assert.That(program.CertifyInterval(.5f,1,policy).Failure,Is.EqualTo(JointProgramFailure.PoseMismatch));ApplyOwned(program,.5f);var result=program.CertifyInterval(.5f,.75f,policy);Assert.That(result.Succeeded,Is.True,result.Failure+" "+result.EnvelopeFailure);Assert.That(result.Certificate.ValidateCurrent(.4f,out _),Is.EqualTo(JointProgramFailure.OutsideInterval));
            rig[leg.MiddleRole].localScale=new Vector3(1,2,1);Assert.That(FootJointProgram.TryCapture(capture,rig.Root,new JointRotationTarget[0],out _,out var failure),Is.False);Assert.That(failure,Is.EqualTo(JointProgramFailure.UnsupportedStructure));yield return null;
        }
        [UnityTest] public IEnumerator AuditedSourceMutationAndDisposeInvalidateOldCertificates()
        {
            var capture=Fixture(0,false,out var rig,out _,out var leg);var program=Program(capture,rig,leg);var result=program.CertifyInterval(0,1,new FootEnvelopePolicy(leg.Reach*2,.0001f,100));Assert.That(result.Succeeded,Is.True);var mesh=capture.GetSource(0).sharedMesh;var vertices=mesh.vertices;vertices[0]+=Vector3.right*.001f;mesh.vertices=vertices;Assert.That(capture.AuditSource(),Is.EqualTo(FootVolumeFailure.SourceChanged));Assert.That(result.Certificate.ValidateCurrent(0,out _),Is.EqualTo(JointProgramFailure.SourceUnavailable));
            var second=Fixture(0,false,out rig,out _,out leg);var next=Program(second,rig,leg).CertifyInterval(0,1,new FootEnvelopePolicy(leg.Reach*2,.0001f,100));Assert.That(next.Succeeded,Is.True);second.Dispose();Assert.That(next.Certificate.ValidateCurrent(0,out _),Is.EqualTo(JointProgramFailure.SourceUnavailable));yield return null;
        }
        [UnityTest] public IEnumerator WarmProgramWitnessHasCalibratedZeroManagedAllocations()
        {
            var capture=Fixture(0,false,out var rig,out _,out var leg);var program=Program(capture,rig,leg);var result=program.CertifyInterval(0,1,new FootEnvelopePolicy(leg.Reach*2,.0001f,100));Assert.That(result.Succeeded,Is.True);for(int i=0;i<30;i++)result.Certificate.ValidateCurrent(0,out _);Assert.That(Events(()=>{}),Is.Zero);Assert.That(Events(()=>{var bytes=new byte[1024];GC.KeepAlive(bytes);}),Is.GreaterThan(0));bool ok=true;long count=Events(()=>{for(int i=0;i<100;i++)ok&=result.Certificate.ValidateCurrent(0,out _)==JointProgramFailure.None;});Assert.That(ok,Is.True);Assert.That(count,Is.Zero);yield return null;
        }
        [UnityTest] public IEnumerator SameExternalMatrixCannotHideANegativeScaleRotationAlias()
        {
            var capture=Fixture(2,false,out var rig,out _,out var leg);var parent=rig.Root.parent;parent.localRotation=Quaternion.identity;parent.localScale=Vector3.one;var program=Program(capture,rig,leg);var before=parent.localToWorldMatrix;
            parent.localRotation=new Quaternion(0,1,0,0);parent.localScale=new Vector3(-1,1,-1);Assert.That(parent.localToWorldMatrix.Equals(before),Is.True,"The matrix-only guard really sees an unchanged matrix");Assert.That(program.ValidateCurrent(0),Is.EqualTo(JointProgramFailure.StructureChanged));yield return null;
        }
        private static long Events(Action action){using(var recorder=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal,"GC.Alloc",1,Unity.Profiling.ProfilerRecorderOptions.SumAllSamplesInFrame|Unity.Profiling.ProfilerRecorderOptions.CollectOnlyOnCurrentThread)){if(!recorder.Valid)throw new InvalidOperationException("GC recorder unavailable");action();recorder.Stop();return recorder.Count==0?0:recorder.GetSample(0).Count;}}
    }
}
