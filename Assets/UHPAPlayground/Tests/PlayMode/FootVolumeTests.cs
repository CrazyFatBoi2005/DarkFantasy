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
    public sealed class FootVolumeTests
    {
        private readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        private readonly List<SkinnedFootVolumeCapture> captures=new List<SkinnedFootVolumeCapture>();
        [UnityTearDown] public IEnumerator Cleanup(){foreach(var c in captures)c.Dispose();captures.Clear();foreach(var o in owned)if(o!=null)UnityEngine.Object.DestroyImmediate(o);owned.Clear();yield return null;}
        private GameObject Node(string name,Transform parent=null){var go=new GameObject(name);if(parent==null)owned.Add(go);else go.transform.SetParent(parent,false);return go;}
        private static FootRegionPolicy Policy(float scale=1)=>new FootRegionPolicy(.5f,.1f*scale,.6f*scale,1.5f*scale,200000,200000,.0001f*scale);
        private SkinnedMeshRenderer Synthetic(out Transform leg,out Transform foot)
        {
            var root=Node("Owned volume fixture");leg=Node("Semantic leg",root.transform).transform;var calf=Node("Calf",leg).transform;calf.localPosition=Vector3.up*.2f;foot=Node("Foot",calf).transform;foot.localPosition=Vector3.down*.2f;
            var renderer=Node("Skin",root.transform).AddComponent<SkinnedMeshRenderer>();var mesh=new Mesh{name="Owned mixed weight foot"};owned.Add(mesh);
            mesh.vertices=new[]{new Vector3(-.05f,0,-.1f),new Vector3(.05f,0,-.1f),new Vector3(0,.08f,.12f),new Vector3(0,.18f,.1f)};
            mesh.triangles=new[]{0,1,2,1,2,3};renderer.bones=new[]{foot,calf};renderer.rootBone=leg;renderer.quality=SkinQuality.Bone4;
            mesh.bindposes=new[]{foot.worldToLocalMatrix*renderer.transform.localToWorldMatrix,calf.worldToLocalMatrix*renderer.transform.localToWorldMatrix};
            mesh.boneWeights=new[]{new BoneWeight{boneIndex0=0,weight0=1},new BoneWeight{boneIndex0=0,weight0=1},new BoneWeight{boneIndex0=0,weight0=.6f,boneIndex1=1,weight1=.4f},new BoneWeight{boneIndex0=1,weight0=1}};mesh.RecalculateBounds();renderer.sharedMesh=mesh;return renderer;
        }
        private SkinnedFootVolumeCapture Capture(SkinnedMeshRenderer renderer,Transform leg,Transform foot,float scale=1)
        {
            Assert.That(SkinnedFootVolumeCapture.TryCapture(renderer.transform.parent,leg,foot,renderer.transform.parent.up,Policy(scale),out var capture,out var reason),Is.True,reason.ToString());captures.Add(capture);return capture;
        }
        private static float CheckBaked(SkinnedFootVolumeCapture capture,in FootVolumeFrame frame)
        {
            float worst=0;int measured=0;var inverse=Quaternion.Inverse(frame.Pose.rotation);var extents=frame.Box.HalfExtents;var center=frame.Box.CenterOffset;
            for(int source=0;source<capture.SourceCount;source++)
            {
                var renderer=capture.GetSource(source);var baked=new Mesh();
                try
                {
                    // useScale=true compensates renderer scale; TransformPoint then applies it exactly once.
                    renderer.BakeMesh(baked,true);var points=baked.vertices;
                    foreach(int index in capture.GetSelection(source).VertexIndices)
                    {var p=inverse*(renderer.transform.TransformPoint(points[index])-frame.Pose.position)-center;float error=Mathf.Max(Mathf.Abs(p.x)-extents.x,Mathf.Max(Mathf.Abs(p.y)-extents.y,Mathf.Abs(p.z)-extents.z));worst=Mathf.Max(worst,error);measured++;}
                }
                finally{UnityEngine.Object.DestroyImmediate(baked);}
            }
            Assert.That(measured,Is.EqualTo(frame.VertexCount));Assert.That(measured,Is.GreaterThan(0));return worst;
        }
        [UnityTest] public IEnumerator MixedWeightsAndChangedPoseMatchTheIndependentBakedSurface()
        {
            var renderer=Synthetic(out var leg,out var foot);var capture=Capture(renderer,leg,foot);Assert.That(capture.TryMeasure(out var first,out _),Is.True);Assert.That(CheckBaked(capture,first),Is.LessThanOrEqualTo(1e-6f));Assert.That(first.MatchesCapturedPose(),Is.True);
            var size=first.Box.HalfExtents*2;Assert.That(size.x,Is.EqualTo(.1f).Within(.0003f));Assert.That(size.y,Is.EqualTo(.18f).Within(.0003f));Assert.That(size.z,Is.EqualTo(.22f).Within(.0003f));Assert.That(Vector3.Distance(first.Box.CenterOffset,new Vector3(0,.09f,.01f)),Is.LessThan(1e-5f));
            foot.localRotation=Quaternion.Euler(25,18,-12);Assert.That(first.MatchesCapturedPose(),Is.False);Assert.That(capture.TryMeasure(out var second,out _),Is.True);Assert.That(CheckBaked(capture,second),Is.LessThanOrEqualTo(1e-6f));Assert.That(capture.TriangleCount,Is.EqualTo(2));yield return null;
        }
        [UnityTest] public IEnumerator ArbitraryAxesAndUniformScalesDoNotDoubleApplyImportedScale()
        {
            foreach(float scale in new[]{.01f,1,100})
            {
                var renderer=Synthetic(out var leg,out var foot);var root=renderer.transform.parent;root.localScale=Vector3.one*scale;root.localRotation=Quaternion.Euler(24,-31,9);var capture=Capture(renderer,leg,foot,scale);Assert.That(capture.TryMeasure(out var frame,out var reason),Is.True,reason.ToString());Assert.That(CheckBaked(capture,frame),Is.LessThanOrEqualTo(1e-6f));yield return null;
            }
        }
        [UnityTest] public IEnumerator SameCountSourceEditsAreCaughtByFullAuditAndPermanentlyRetireCapture()
        {
            var renderer=Synthetic(out var leg,out var foot);var capture=Capture(renderer,leg,foot);Assert.That(capture.AuditSource(),Is.EqualTo(FootVolumeFailure.None));var vertices=renderer.sharedMesh.vertices;vertices[0]+=Vector3.right*.02f;renderer.sharedMesh.vertices=vertices;Assert.That(capture.AuditSource(),Is.EqualTo(FootVolumeFailure.SourceChanged));vertices[0]-=Vector3.right*.02f;renderer.sharedMesh.vertices=vertices;Assert.That(capture.TryMeasure(out _,out _),Is.False);yield return null;
        }
        [UnityTest] public IEnumerator ReplacementBonesBlendShapesAndDestroyedDependenciesFailExplicitly()
        {
            var renderer=Synthetic(out var leg,out var foot);var capture=Capture(renderer,leg,foot);renderer.bones=new[]{leg,foot};Assert.That(capture.AuditSource(),Is.EqualTo(FootVolumeFailure.SourceChanged));renderer.bones=new[]{foot,foot.parent};
            var vertices=new Vector3[renderer.sharedMesh.vertexCount];renderer.sharedMesh.AddBlendShapeFrame("Unsupported deformation",100,vertices,vertices,vertices);Assert.That(SkinnedFootVolumeCapture.TryCapture(renderer.transform.parent,leg,foot,Vector3.up,Policy(),out _,out var reason),Is.False);Assert.That(reason,Is.EqualTo(FootVolumeFailure.UnsupportedSource));yield return null;
        }
        [UnityTest] public IEnumerator SameFlattenedIndicesCannotHideSubmeshRepartition()
        {
            var renderer=Synthetic(out var leg,out var foot);var capture=Capture(renderer,leg,foot);var mesh=renderer.sharedMesh;mesh.subMeshCount=2;mesh.SetTriangles(new[]{0,1,2},0);mesh.SetTriangles(new[]{1,2,3},1);Assert.That(capture.AuditSource(),Is.EqualTo(FootVolumeFailure.SourceChanged));yield return null;
        }
        [UnityTest] public IEnumerator ChangedTopologyWeightsBindPosesAndIndicesAreDetectedBeforeUse()
        {
            for(int variant=0;variant<4;variant++)
            {
                var renderer=Synthetic(out var leg,out var foot);var capture=Capture(renderer,leg,foot);var mesh=renderer.sharedMesh;
                if(variant==0)mesh.SetIndices(new[]{0,1,2,1,2,3},MeshTopology.LineStrip,0);
                else if(variant==1){var weights=mesh.boneWeights;weights[0]=new BoneWeight{boneIndex0=1,weight0=1};mesh.boneWeights=weights;}
                else if(variant==2){var poses=mesh.bindposes;poses[0].m03+=.01f;mesh.bindposes=poses;}
                else mesh.triangles=new[]{0,2,1,1,2,3};
                Assert.That(capture.AuditSource(),Is.EqualTo(FootVolumeFailure.SourceChanged),"Mutation "+variant);Assert.That(capture.TryMeasure(out _,out _),Is.False);yield return null;
            }
        }
        [UnityTest] public IEnumerator DestroyedFootReplacedMeshAndNewRendererInvalidateCapture()
        {
            for(int variant=0;variant<3;variant++)
            {
                var renderer=Synthetic(out var leg,out var foot);var capture=Capture(renderer,leg,foot);Assert.That(capture.TryMeasure(out var frame,out _),Is.True);
                if(variant==0)UnityEngine.Object.DestroyImmediate(foot.gameObject);
                else if(variant==1){var mesh=UnityEngine.Object.Instantiate(renderer.sharedMesh);owned.Add(mesh);renderer.sharedMesh=mesh;}
                else Node("Added unaudited renderer",renderer.transform.parent).AddComponent<SkinnedMeshRenderer>();
                Assert.That(capture.AuditSource(),Is.Not.EqualTo(FootVolumeFailure.None));Assert.That(frame.MatchesCapturedPose(),Is.False);capture.Dispose();Assert.That(capture.TryMeasure(out _,out _),Is.False);yield return null;
            }
        }
        [UnityTest] public IEnumerator MoreThanFourInfluencesAndClothAreExplicitlyUnsupported()
        {
            var renderer=Synthetic(out var leg,out var foot);var bones=new Transform[5];bones[0]=foot;for(int i=1;i<5;i++)bones[i]=Node("Extra weighted child",foot).transform;renderer.bones=bones;var poses=new Matrix4x4[5];for(int i=0;i<5;i++)poses[i]=bones[i].worldToLocalMatrix*renderer.transform.localToWorldMatrix;
            // SetBoneWeights on an already fixed-four-weight buffer hits a Unity format conversion error; author this fixture in the variable-weight format from the start.
            var variableMesh=new Mesh{vertices=renderer.sharedMesh.vertices,triangles=renderer.sharedMesh.triangles,bindposes=poses};owned.Add(variableMesh);renderer.sharedMesh=variableMesh;
            var counts=new Unity.Collections.NativeArray<byte>(4,Unity.Collections.Allocator.Temp);var weights=new Unity.Collections.NativeArray<BoneWeight1>(20,Unity.Collections.Allocator.Temp);
            try{for(int i=0;i<4;i++){counts[i]=5;for(int j=0;j<5;j++)weights[i*5+j]=new BoneWeight1{boneIndex=j,weight=.2f};}renderer.sharedMesh.SetBoneWeights(counts,weights);}
            finally{counts.Dispose();weights.Dispose();}
            Assert.That(SkinnedFootVolumeCapture.TryCapture(renderer.transform.parent,leg,foot,Vector3.up,Policy(),out _,out var reason),Is.False);Assert.That(reason,Is.EqualTo(FootVolumeFailure.UnsupportedSource));yield return null;
            var second=Synthetic(out var secondLeg,out var secondFoot);second.gameObject.AddComponent<Cloth>();Assert.That(SkinnedFootVolumeCapture.TryCapture(second.transform.parent,secondLeg,secondFoot,Vector3.up,Policy(),out _,out reason),Is.False);Assert.That(reason,Is.EqualTo(FootVolumeFailure.UnsupportedSource));
        }
        [UnityTest] public IEnumerator WarmCapturedGeometryMeasurementHasCalibratedZeroManagedAllocations()
        {
            var renderer=Synthetic(out var leg,out var foot);var capture=Capture(renderer,leg,foot);for(int i=0;i<30;i++)capture.TryMeasure(out _,out _);Assert.That(Events(()=>{}),Is.Zero);Assert.That(Events(()=>{var data=new byte[1024];GC.KeepAlive(data);}),Is.GreaterThan(0));bool ok=true;long count=Events(()=>{for(int i=0;i<100;i++)ok&=capture.TryMeasure(out _,out _);});Assert.That(ok,Is.True);Assert.That(count,Is.Zero,"Full source audits allocate separately and are deliberately outside this captured-geometry measurement contract");yield return null;
        }
        [UnityTest] public IEnumerator FiniteLocalBoundsCannotCertifyAnOverflowingWorldBox()
        {
            var renderer=Synthetic(out var leg,out var foot);var weights=renderer.sharedMesh.boneWeights;for(int i=0;i<weights.Length;i++)weights[i]=new BoneWeight{boneIndex0=0,weight0=1};renderer.sharedMesh.boneWeights=weights;var capture=Capture(renderer,leg,foot);var root=renderer.transform.parent;var old=root.position;
            try{root.position=new Vector3(float.MaxValue,0,0);Assert.That(capture.TryMeasure(out var frame,out var reason),Is.False);Assert.That(frame.IsValid,Is.False);Assert.That(reason,Is.EqualTo(FootVolumeFailure.NumericalRange));}
            finally{root.position=old;}yield return null;
        }
        [Serializable] private sealed class Row{public string fixture,side,failure;public int variant,vertices,triangles,seeds;public float bakedOutside,width,height,depth;public bool passed;}
        [Serializable] private sealed class Report{public List<Row> cases;}
        [UnityTest] public IEnumerator ThreeBodiesBothFeetAndChangedJointPosesCoverAllSelectedBakedVertices()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");var rows=new List<Row>();
            for(int body=0;body<3;body++)
            {
                var fixture=matrix.Fixtures[body];var actor=UnityEngine.Object.Instantiate(fixture.Prefab,Vector3.zero,Quaternion.identity);owned.Add(actor);foreach(var animator in actor.GetComponentsInChildren<Animator>(true))animator.enabled=false;
                Assert.That(RigBinder.TryBind(actor.transform.Find("Visual"),fixture.Profile,out var rig,out _),Is.True);var anatomy=HumanoidMeasurements.Capture(rig);
                foreach(var limb in new[]{anatomy.LeftLeg,anatomy.RightLeg})
                {
                    var policy=new FootRegionPolicy(.5f,limb.LowerLength*.2f,limb.LowerLength*.9f,limb.Reach,200000,200000,anatomy.Height*.0001f);
                    Assert.That(SkinnedFootVolumeCapture.TryCapture(rig,limb,policy,out var capture,out var failure),Is.True,fixture.Name+" "+failure);captures.Add(capture);var foot=rig[limb.EndRole];var old=foot.localRotation;
                    for(int variant=0;variant<4;variant++)
                    {
                        var row=new Row{fixture=fixture.Name,side=limb.EndRole.ToString(),variant=variant};rows.Add(row);foot.localRotation=old*Quaternion.Euler(variant==1?25:variant==2?-25:0,variant==3?30:0,variant==3?15:0);
                        try{Assert.That(capture.AuditSource(),Is.EqualTo(FootVolumeFailure.None));Assert.That(capture.TryMeasure(out var frame,out failure),Is.True,failure.ToString());row.vertices=capture.VertexCount;row.triangles=capture.TriangleCount;row.seeds=capture.SeedCount;row.bakedOutside=CheckBaked(capture,frame);var size=frame.Box.HalfExtents*2;row.width=size.x;row.height=size.y;row.depth=size.z;row.passed=row.bakedOutside<=1e-6f;}
                        catch(Exception exception){row.failure=exception.Message;}
                        yield return null;
                    }
                    foot.localRotation=old;
                }
                actor.SetActive(false);
            }
            Directory.CreateDirectory("output/uhpa/stage-5/runs");File.WriteAllText("output/uhpa/stage-5/runs/foot-volume-real-bodies.json",JsonUtility.ToJson(new Report{cases=rows},true));foreach(var row in rows)Assert.That(row.passed,Is.True,row.fixture+"/"+row.side+"/"+row.variant+" "+row.failure+" outside="+row.bakedOutside);
        }
        private static long Events(Action action){using(var recorder=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal,"GC.Alloc",1,Unity.Profiling.ProfilerRecorderOptions.SumAllSamplesInFrame|Unity.Profiling.ProfilerRecorderOptions.CollectOnlyOnCurrentThread)){if(!recorder.Valid)throw new InvalidOperationException("GC recorder unavailable");action();recorder.Stop();return recorder.Count==0?0:recorder.GetSample(0).Count;}}
    }
}
