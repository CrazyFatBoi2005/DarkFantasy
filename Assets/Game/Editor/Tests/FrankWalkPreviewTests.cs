using System.Linq;
using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTests
{
    public sealed class FrankWalkPreviewTests
    {
        [Test]
        public void SavedSceneUsesMatchedWalkingSpeed()
        {
            var scene=SceneManager.GetSceneByPath(FrankWalkReviewBuilder.ScenePath);bool opened=!scene.IsValid()||!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(FrankWalkReviewBuilder.ScenePath,OpenSceneMode.Additive);
            try
            {
                var preview=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<FrankWalkPreview>()).Single();
                Assert.That(new SerializedObject(preview).FindProperty("walkingSpeed").floatValue,Is.EqualTo(.9f).Within(.001f));
                Assert.That(preview.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh.blendShapeCount,Is.EqualTo(9));
            }
            finally {if(opened)EditorSceneManager.CloseScene(scene,true);}
        }
        [Test]
        public void CharacterPoseClockUsesEightFpsIndependentlyOfRoute()
        {
            Assert.That(FrankWalkPreview.AnimationPoseFps,Is.EqualTo(8));
            Assert.That(FrankWalkPreview.AnimationSampleTime(.124f,1.625f),Is.Zero);
            Assert.That(FrankWalkPreview.AnimationSampleTime(.125f,1.625f),Is.EqualTo(.125f));
            Assert.That(FrankWalkPreview.AnimationSampleTime(.249f,1.625f),Is.EqualTo(.125f));
            Assert.That(FrankWalkPreview.AnimationSampleTime(1.625f,1.625f),Is.Zero.Within(.00001f));
            Assert.That(FrankWalkPreview.RoutePosition(.124f,3.2f,.65f),Is.Not.EqualTo(FrankWalkPreview.RoutePosition(0,3.2f,.65f)));
        }
        [Test]
        public void RigPreservesApprovedSurfaceAndMaterial()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(FrankWalkReviewBuilder.PrefabPath);
            Assert.That(prefab,Is.Not.Null);
            var assignedClip=new SerializedObject(prefab.GetComponent<FrankWalkPreview>()).FindProperty("walkingClip").objectReferenceValue as AnimationClip;
            Assert.That(assignedClip,Is.Not.Null);Assert.That(assignedClip.frameRate,Is.EqualTo(8));
            Assert.That(assignedClip.length,Is.EqualTo(1.125f).Within(.001f));
            Assert.That(new SerializedObject(prefab.GetComponent<FrankWalkPreview>()).FindProperty("walkingSpeed").floatValue,Is.EqualTo(.9f).Within(.001f));
            var skin=prefab.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.That(skin,Is.Not.Null);Assert.That(skin.bones.Length,Is.EqualTo(23));
            var mesh=skin.sharedMesh;
            Assert.That(mesh.triangles.Length/3,Is.EqualTo(4142));Assert.That(mesh.vertexCount,Is.EqualTo(7179));
            Assert.That(mesh.boneWeights.Length,Is.EqualTo(mesh.vertexCount));
            foreach(var w in mesh.boneWeights) Assert.That(w.weight0+w.weight1+w.weight2+w.weight3,Is.EqualTo(1f).Within(.00001f));
            var approved=AssetDatabase.LoadAssetAtPath<Material>(FrankWalkReviewBuilder.StaticAssetRoot+"/Frank_Matte_0.mat");
            Assert.That(skin.sharedMaterials,Has.All.EqualTo(approved));
            Assert.That(approved.GetTexture("_BaseMap").filterMode,Is.EqualTo(FilterMode.Point));
            var original=AssetDatabase.LoadAllAssetsAtPath(FrankWalkReviewBuilder.StaticAssetRoot+"/Frank.glb").OfType<Mesh>().Single();
            Assert.That(mesh.vertices,Is.EqualTo(original.vertices));Assert.That(mesh.uv,Is.EqualTo(original.uv));Assert.That(mesh.triangles,Is.EqualTo(original.triangles));
        }
        [Test]
        public void WalkDeformsLegsKeepsFeetGroundedAndClosesLoop()
        {
            var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FrankWalkReviewBuilder.PrefabPath));
            var baked=new Mesh();
            try
            {
                var skin=root.GetComponentInChildren<SkinnedMeshRenderer>();var animation=root.GetComponentInChildren<Animation>();
                var clip=AssetDatabase.LoadAllAssetsAtPath(FrankWalkReviewBuilder.AssetRoot+"/Frank_Test_Walk.glb").OfType<AnimationClip>().Single();
                Assert.That(animation,Is.Not.Null);Assert.That(clip.legacy,Is.True);
                var first=new Vector3[0];float maxDelta=0;
                for(int frame=0;frame<=20;frame++)
                {
                    var p=animation.transform.localPosition;var r=animation.transform.localRotation;var s=animation.transform.localScale;
                    clip.SampleAnimation(animation.gameObject,clip.length*frame/20f);
                    animation.transform.localPosition=p;animation.transform.localRotation=r;animation.transform.localScale=s;
                    skin.BakeMesh(baked);var vertices=baked.vertices;
                    if(frame==0)first=vertices;
                    for(int i=0;i<vertices.Length;i++)
                    {
                        Assert.That(float.IsNaN(vertices[i].x)||float.IsInfinity(vertices[i].x)||float.IsNaN(vertices[i].y)||float.IsInfinity(vertices[i].y)||float.IsNaN(vertices[i].z)||float.IsInfinity(vertices[i].z),Is.False);
                        Assert.That(FrankWalkReviewBuilder.BakedVertexWorldPosition(skin,vertices[i]).y,Is.GreaterThanOrEqualTo(-.025f));
                        float d=Vector3.Distance(vertices[i],first[i]);maxDelta=Mathf.Max(maxDelta,d);
                        if(frame==20)Assert.That(d,Is.LessThan(.001f));
                    }
                    Assert.That(skin.bounds.min.y,Is.GreaterThanOrEqualTo(-.025f),"Actual renderer bounds must also stay above the floor");
                }
                Assert.That(maxDelta,Is.GreaterThan(.1f));
            }
            finally { Object.DestroyImmediate(root);Object.DestroyImmediate(baked); }
        }
        [Test]
        public void RouteHasConstantSpeedAndFacesTravelDirection()
        {
            const float radius=3.2f,speed=.65f,dt=.01f;
            foreach(float time in new[]{0f,1f,7f,30f})
            {
                Vector3 a=FrankWalkPreview.RoutePosition(time,radius,speed),b=FrankWalkPreview.RoutePosition(time+dt,radius,speed);
                Assert.That(a.y,Is.Zero);Assert.That(a.magnitude,Is.EqualTo(radius).Within(.0001f));
                Assert.That((b-a).magnitude/dt,Is.EqualTo(speed).Within(.001f));
                Assert.That(Vector3.Dot((b-a).normalized,FrankWalkPreview.RouteRotation(time,radius,speed)*Vector3.forward),Is.GreaterThan(.999f));
            }
        }
    }
}
