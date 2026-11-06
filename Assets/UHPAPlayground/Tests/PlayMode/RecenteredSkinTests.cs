using System.Collections;
using NUnit.Framework;
using UHPA.Trajectories;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class RecenteredSkinTests
    {
        private GameObject root;private Mesh mesh;private SkinnedFootVolumeCapture capture;
        [UnityTearDown] public IEnumerator Cleanup(){capture?.Dispose();if(root!=null)Object.DestroyImmediate(root);if(mesh!=null)Object.DestroyImmediate(mesh);yield return null;}
        [UnityTest] public IEnumerator ACalfAnchorAtTheAnkleDoesNotMoveWhenOnlyTheFootRotates()
        {
            root=new GameObject("Owned re-centering fixture");root.transform.position=Vector3.right*5;
            var leg=new GameObject("Leg").transform;leg.SetParent(root.transform,false);var calf=new GameObject("Calf").transform;calf.SetParent(leg,false);calf.localPosition=Vector3.up*.3f;var foot=new GameObject("Foot").transform;foot.SetParent(calf,false);foot.localPosition=Vector3.down*.3f;
            var skinObject=new GameObject("Skin");skinObject.transform.SetParent(root.transform,false);var skin=skinObject.AddComponent<SkinnedMeshRenderer>();skin.quality=SkinQuality.Bone4;skin.bones=new[]{foot,calf};mesh=new Mesh();mesh.vertices=new[]{new Vector3(-.05f,0,0),new Vector3(.05f,0,0),new Vector3(0,.1f,.1f)};mesh.triangles=new[]{0,1,2};mesh.bindposes=new[]{foot.worldToLocalMatrix*skin.transform.localToWorldMatrix,calf.worldToLocalMatrix*skin.transform.localToWorldMatrix};var weight=new BoneWeight{boneIndex0=0,weight0=.7f,boneIndex1=1,weight1=.3f};mesh.boneWeights=new[]{weight,weight,weight};skin.sharedMesh=mesh;
            var region=new FootRegionPolicy(.5f,.2f,.5f,1,100,100,.0001f);Assert.That(SkinnedFootVolumeCapture.TryCapture(root.transform,leg,foot,Vector3.up,region,out capture,out var failure),Is.True,failure.ToString());Assert.That(capture.TryCaptureDeformation(out var model,out _),Is.True);
            var frames=new FootAffineFrame[model.Model.DependencyCount];foot.localRotation=Quaternion.Euler(25,0,0);Assert.That(model.CopyCurrentFrames(frames,100,out _),Is.EqualTo(FootEnvelopeFailure.None));for(int i=0;i<frames.Length-1;i++){Assert.That(model.Model.Reference(i).Translation.magnitude,Is.LessThan(1e-5f));Assert.That(frames[i].Translation.magnitude,Is.LessThan(1e-5f));}yield return null;
        }
    }
}
