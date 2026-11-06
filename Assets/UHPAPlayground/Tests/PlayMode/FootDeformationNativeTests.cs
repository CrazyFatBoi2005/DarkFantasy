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
    public sealed class FootDeformationNativeTests
    {
        private readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();private readonly List<SkinnedFootVolumeCapture> captures=new List<SkinnedFootVolumeCapture>();
        [UnityTearDown] public IEnumerator Cleanup(){foreach(var capture in captures)capture.Dispose();captures.Clear();foreach(var o in owned)if(o!=null)UnityEngine.Object.DestroyImmediate(o);owned.Clear();yield return null;}
        private GameObject Node(string name,Transform parent=null){var go=new GameObject(name);if(parent==null)owned.Add(go);else go.transform.SetParent(parent,false);return go;}
        private SkinnedFootVolumeCapture Synthetic(out Transform foot,float scale=1)
        {
            var root=Node("Owned deformation fixture");var leg=Node("Leg",root.transform).transform;var calf=Node("Calf",leg).transform;calf.localPosition=Vector3.up*.2f;foot=Node("Foot",calf).transform;foot.localPosition=Vector3.down*.2f;
            var skin=Node("Skin",root.transform).AddComponent<SkinnedMeshRenderer>();skin.quality=SkinQuality.Bone4;skin.bones=new[]{foot,calf};var mesh=new Mesh{name="Owned deformation mesh"};owned.Add(mesh);mesh.vertices=new[]{new Vector3(-.05f,0,-.1f),new Vector3(.05f,0,-.1f),new Vector3(0,.08f,.12f),new Vector3(0,.18f,.1f)};mesh.triangles=new[]{0,1,2,1,2,3};mesh.bindposes=new[]{foot.worldToLocalMatrix*skin.transform.localToWorldMatrix,calf.worldToLocalMatrix*skin.transform.localToWorldMatrix};mesh.boneWeights=new[]{new BoneWeight{boneIndex0=0,weight0=.6f,boneIndex1=1,weight1=.4f},new BoneWeight{boneIndex0=0,weight0=1},new BoneWeight{boneIndex0=0,weight0=.6f,boneIndex1=1,weight1=.4f},new BoneWeight{boneIndex0=1,weight0=1}};mesh.RecalculateBounds();skin.sharedMesh=mesh;root.transform.localScale=Vector3.one*scale;root.transform.localRotation=Quaternion.Euler(17,23,-11);
            var policy=new FootRegionPolicy(.5f,.1f*scale,.6f*scale,1.5f*scale,1000,1000,.0001f*scale);Assert.That(SkinnedFootVolumeCapture.TryCapture(root.transform,leg,foot,root.transform.up,policy,out var capture,out var failure),Is.True,failure.ToString());captures.Add(capture);return capture;
        }
        private static FootAffineLimit[] Limits(FootSkinDeformationModel model,FootAffineFrame[] sample,double margin=1e-5)
        {var result=new FootAffineLimit[model.Model.DependencyCount];for(int i=0;i<result.Length;i++)result[i]=FootAffineLimit.ObservedDelta(model.Model.Reference(i),sample[i],margin);return result;}
        private static float BakedOutside(SkinnedFootVolumeCapture capture,FootAffineEnvelope envelope,Pose pose)
        {
            var inverse=Quaternion.Inverse(pose.rotation);float worst=0;int measured=0;
            for(int source=0;source<capture.SourceCount;source++)
            {var skin=capture.GetSource(source);var baked=new Mesh();try{skin.BakeMesh(baked,true);var points=baked.vertices;var selected=capture.GetSelection(source);for(int i=0;i<selected.VertexCount;i++){var p=inverse*(skin.transform.TransformPoint(points[selected.VertexIndices[i]])-pose.position)-envelope.Box.CenterOffset;var half=envelope.Box.HalfExtents;worst=Mathf.Max(worst,Mathf.Max(Mathf.Abs(p.x)-half.x,Mathf.Max(Mathf.Abs(p.y)-half.y,Mathf.Abs(p.z)-half.z)));measured++;}}finally{UnityEngine.Object.DestroyImmediate(baked);}}
            Assert.That(measured,Is.EqualTo(capture.VertexCount));return worst;
        }
        [UnityTest] public IEnumerator MixedSkinningScaleAndSignedOriginCorrectionMatchRealBakedGeometry()
        {
            foreach(float scale in new[]{.01f,1,100})
            {
                var capture=Synthetic(out var foot,scale);Assert.That(capture.TryCaptureDeformation(out var model,out _),Is.True);var original=foot.localRotation;var frames=new FootAffineFrame[model.Model.DependencyCount];var root=foot.root;root.position=new Vector3(10,0,0);foot.localRotation=original*Quaternion.Euler(25,10,-10);
                Assert.That(model.CopyCurrentFrames(frames,1000,out _),Is.EqualTo(FootEnvelopeFailure.None));var result=model.Model.Build(Limits(model,frames),new FootEnvelopePolicy(100*scale,.0001f*scale,1000));Assert.That(result.Succeeded,Is.True,result.Failure.ToString());Assert.That(model.ValidateCurrent(result.Envelope,out var pose),Is.EqualTo(FootEnvelopeFailure.None));Assert.That(BakedOutside(capture,result.Envelope,pose),Is.Zero);Assert.That(result.Envelope.Expansion,Is.GreaterThan(0));yield return null;
            }
        }
        [UnityTest] public IEnumerator FrozenLimitsRejectChangedPoseAndSourceAuditRevokesLinkedWitness()
        {
            var capture=Synthetic(out var foot);Assert.That(capture.TryCaptureDeformation(out var model,out _),Is.True);var zero=new FootAffineLimit[model.Model.DependencyCount];for(int i=0;i<zero.Length;i++)zero[i]=new FootAffineLimit(0,0,0,0);var result=model.Model.Build(zero,new FootEnvelopePolicy(1,.0001f,100));Assert.That(result.Succeeded,Is.True);Assert.That(result.Envelope.IsRigidWithinLimits,Is.True);Assert.That(model.ValidateCurrent(result.Envelope,out _),Is.EqualTo(FootEnvelopeFailure.None));foot.localRotation*=Quaternion.Euler(10,0,0);Assert.That(model.ValidateCurrent(result.Envelope,out _),Is.EqualTo(FootEnvelopeFailure.PoseOutside));
            var mesh=capture.GetSource(0).sharedMesh;var vertices=mesh.vertices;vertices[0]+=Vector3.right*.01f;mesh.vertices=vertices;Assert.That(capture.AuditSource(),Is.EqualTo(FootVolumeFailure.SourceChanged));Assert.That(model.ValidateCurrent(result.Envelope,out _),Is.EqualTo(FootEnvelopeFailure.SourceUnavailable));yield return null;
        }
        [UnityTest] public IEnumerator BuffersWorldRangeDifferentModelAndDisposeFailClosed()
        {
            var capture=Synthetic(out _);Assert.That(capture.TryCaptureDeformation(out var model,out _),Is.True);Assert.That(model.CopyCurrentFrames(new FootAffineFrame[0],100,out _),Is.EqualTo(FootEnvelopeFailure.InvalidRequest));var frames=new FootAffineFrame[model.Model.DependencyCount];Assert.That(model.CopyCurrentFrames(frames,.00001f,out _),Is.EqualTo(FootEnvelopeFailure.NumericalRange));Assert.That(capture.TryCaptureDeformation(out var other,out _),Is.True);Assert.That(other.CopyCurrentFrames(frames,100,out _),Is.EqualTo(FootEnvelopeFailure.None));var envelope=other.Model.Build(Limits(other,frames),new FootEnvelopePolicy(1,.0001f,100)).Envelope;Assert.That(model.ValidateCurrent(envelope,out _),Is.EqualTo(FootEnvelopeFailure.ModelMismatch));capture.Dispose();Assert.That(model.CopyCurrentFrames(frames,100,out _),Is.EqualTo(FootEnvelopeFailure.SourceUnavailable));yield return null;
        }
        [UnityTest] public IEnumerator WarmCurrentWitnessHasCalibratedZeroManagedAllocations()
        {
            var capture=Synthetic(out _);Assert.That(capture.TryCaptureDeformation(out var model,out _),Is.True);var frames=new FootAffineFrame[model.Model.DependencyCount];Assert.That(model.CopyCurrentFrames(frames,100,out _),Is.EqualTo(FootEnvelopeFailure.None));var envelope=model.Model.Build(Limits(model,frames),new FootEnvelopePolicy(1,.0001f,100)).Envelope;for(int i=0;i<30;i++)model.ValidateCurrent(envelope,out _);Assert.That(Events(()=>{}),Is.Zero);Assert.That(Events(()=>{var bytes=new byte[1024];GC.KeepAlive(bytes);}),Is.GreaterThan(0));bool ok=true;long count=Events(()=>{for(int i=0;i<100;i++)ok&=model.ValidateCurrent(envelope,out _)==FootEnvelopeFailure.None;});Assert.That(ok,Is.True);Assert.That(count,Is.Zero);yield return null;
        }
        [Serializable] private sealed class Row{public string fixture,side,failure;public int variant,vertices,dependencies;public double expansion;public float outside;public bool passed;}
        [Serializable] private sealed class Report{public List<Row> cases;public string scope="Observed pose family only; observed deltas do not prove a continuous IK range.";}
        [UnityTest] public IEnumerator ThreeBodiesBothFeetAndFourObservedPosesStayInsideTheirConditionalEnvelope()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");var rows=new List<Row>();
            for(int body=0;body<3;body++)
            {
                var fixture=matrix.Fixtures[body];var actor=UnityEngine.Object.Instantiate(fixture.Prefab);owned.Add(actor);foreach(var animator in actor.GetComponentsInChildren<Animator>(true))animator.enabled=false;Assert.That(RigBinder.TryBind(actor.transform.Find("Visual"),fixture.Profile,out var rig,out _),Is.True);var anatomy=HumanoidMeasurements.Capture(rig);
                foreach(var limb in new[]{anatomy.LeftLeg,anatomy.RightLeg})
                {
                    var policy=new FootRegionPolicy(.5f,limb.LowerLength*.2f,limb.LowerLength*.9f,limb.Reach,200000,200000,anatomy.Height*.0001f);Assert.That(SkinnedFootVolumeCapture.TryCapture(rig,limb,policy,out var capture,out var failure),Is.True,failure.ToString());captures.Add(capture);Assert.That(capture.TryCaptureDeformation(out var model,out _),Is.True);var foot=rig[limb.EndRole];var old=foot.localRotation;var frames=new FootAffineFrame[model.Model.DependencyCount];var limits=new FootAffineLimit[frames.Length];for(int i=0;i<limits.Length;i++)limits[i]=new FootAffineLimit(0,0,0,0);
                    for(int variant=0;variant<4;variant++)
                    {foot.localRotation=old*Turn(variant);Assert.That(model.CopyCurrentFrames(frames,100,out _),Is.EqualTo(FootEnvelopeFailure.None));var observed=Limits(model,frames);for(int i=0;i<limits.Length;i++)limits[i]=new FootAffineLimit(Math.Max(limits[i].X,observed[i].X),Math.Max(limits[i].Y,observed[i].Y),Math.Max(limits[i].Z,observed[i].Z),Math.Max(limits[i].Translation,observed[i].Translation));}
                    var result=model.Model.Build(limits,new FootEnvelopePolicy(limb.Reach*2,anatomy.Height*.0001f,100));Assert.That(result.Succeeded,Is.True,fixture.Name+" "+result.Failure);
                    for(int variant=0;variant<4;variant++)
                    {var row=new Row{fixture=fixture.Name,side=limb.EndRole.ToString(),variant=variant,vertices=capture.VertexCount,dependencies=frames.Length,expansion=result.Envelope.Expansion};rows.Add(row);foot.localRotation=old*Turn(variant);try{Assert.That(model.ValidateCurrent(result.Envelope,out var pose),Is.EqualTo(FootEnvelopeFailure.None));row.outside=BakedOutside(capture,result.Envelope,pose);row.passed=row.outside==0;}catch(Exception e){row.failure=e.Message;}yield return null;}foot.localRotation=old;
                }
                actor.SetActive(false);
            }
            Directory.CreateDirectory("output/uhpa/stage-5/runs");File.WriteAllText("output/uhpa/stage-5/runs/foot-deformation-real-bodies.json",JsonUtility.ToJson(new Report{cases=rows},true));foreach(var row in rows)Assert.That(row.passed,Is.True,row.fixture+" "+row.side+" "+row.variant+" "+row.failure);
        }
        private static Quaternion Turn(int variant)=>Quaternion.Euler(variant==1?25:variant==2?-25:0,variant==3?30:0,variant==3?15:0);
        private static long Events(Action action){using(var recorder=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal,"GC.Alloc",1,Unity.Profiling.ProfilerRecorderOptions.SumAllSamplesInFrame|Unity.Profiling.ProfilerRecorderOptions.CollectOnlyOnCurrentThread)){if(!recorder.Valid)throw new InvalidOperationException("GC recorder unavailable");action();recorder.Stop();return recorder.Count==0?0:recorder.GetSample(0).Count;}}
    }
}
