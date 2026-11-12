using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class MeadowRouteExclusionTests
    {
        [Test]
        public void RouteRebuildClearsNewPositionAndRestoresPreviousGrass()
        {
            string folder="Assets/__MeadowRouteTest_"+System.Guid.NewGuid().ToString("N");
            UnityEditor.AssetDatabase.CreateFolder("Assets",folder.Substring(7));
            var previous=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            bool additive=false;
            var scene=UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,additive?UnityEditor.SceneManagement.NewSceneMode.Additive:UnityEditor.SceneManagement.NewSceneMode.Single);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
            string maskFolder=null;
            try
            {
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene,folder+"/Test.unity");
                maskFolder="Assets/Game/Art/PathMasks/"+UnityEditor.AssetDatabase.AssetPathToGUID(scene.path);
                var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.transform.localScale=new Vector3(20,.1f,20);
                var material=new Material(Shader.Find("DarkFantasy/Ground Road R1"));
                UnityEditor.AssetDatabase.CreateAsset(material,folder+"/Ground.mat");
                ground.GetComponent<Renderer>().sharedMaterial=material;
                var mask=ground.AddComponent<DarkFantasy.Paths.GroundPathMask>();
                var path=new GameObject("route").AddComponent<DarkFantasy.Paths.WaypointPath>();
                WaypointPathEditor.AddPoint(path);WaypointPathEditor.AddPoint(path);
                path.Points[0].position=new Vector3(0,0,-8);path.Points[1].position=new Vector3(0,0,8);
                var settings=new UnityEditor.SerializedObject(path);
                settings.FindProperty("groundColliders").arraySize=1;
                settings.FindProperty("groundColliders").GetArrayElementAtIndex(0).objectReferenceValue=ground.GetComponent<Collider>();
                settings.ApplyModifiedProperties();
                var grass=new GameObject("grass",typeof(MeshFilter),typeof(MeshRenderer));
                var source=MeadowCardPass.Cards(grass.transform,new System.Collections.Generic.List<Vector3>{Vector3.zero,new Vector3(5,0,0)},new System.Random(3));
                UnityEditor.AssetDatabase.CreateAsset(source,folder+"/Source.asset");
                var filtered=Object.Instantiate(source);UnityEditor.AssetDatabase.CreateAsset(filtered,folder+"/Visible.asset");
                var layer=grass.AddComponent<DarkFantasy.Paths.MeadowRouteExclusion>();
                layer.Configure(mask,new[]{new DarkFantasy.Paths.MeadowRouteExclusion.Chunk{source=source,filtered=filtered,target=grass.GetComponent<MeshFilter>()}});
                var decoration=GameObject.CreatePrimitive(PrimitiveType.Cube);
                decoration.transform.localScale=Vector3.one*.2f;
                var decorationRenderer=decoration.GetComponent<MeshRenderer>();
                layer.SetDecorations(new[]{new DarkFantasy.Paths.MeadowRouteExclusion.Decoration{target=decorationRenderer,originallyEnabled=true}});
                Assert.IsTrue(WaypointPathEditor.BuildAndSave(path,"",out var error),error);
                Assert.IsFalse(decorationRenderer.enabled);
                Assert.That(filtered.triangles[0],Is.GreaterThanOrEqualTo(8));
                foreach(var point in path.Points)point.position+=Vector3.right*5;
                Assert.IsTrue(WaypointPathEditor.BuildAndSave(path,"",out error),error);
                Assert.That(filtered.triangles[0],Is.LessThan(8));
                Assert.IsTrue(decorationRenderer.enabled);
                Assert.AreEqual(12,filtered.triangles.Length);
                path.enabled=false;
                Assert.IsTrue(WaypointPathEditor.BuildAndSave(path,"",out error),error);
                Assert.AreEqual(24,filtered.triangles.Length);
            }
            finally
            {
                if(additive) { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene,true);UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous); }
                else UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,UnityEditor.SceneManagement.NewSceneMode.Single);
                if(maskFolder!=null)UnityEditor.AssetDatabase.DeleteAsset(maskFolder);
                UnityEditor.AssetDatabase.DeleteAsset(folder);
            }
        }

        [Test]
        public void MovingPathRestoresOldTuftWithoutChangingCandidateMesh()
        {
            var owner=new GameObject("meadow test");
            Mesh source=null;
            try
            {
                source=MeadowCardPass.Cards(owner.transform,new System.Collections.Generic.List<Vector3>{Vector3.zero,new Vector3(5,0,0)},new System.Random(3));
                var original=source.triangles;
                var first=MeadowRouteExclusionBuilder.Filter(source,Matrix4x4.identity,p=>p.x<2);
                var moved=MeadowRouteExclusionBuilder.Filter(source,Matrix4x4.identity,p=>p.x>3);
                Assert.AreEqual(12,first.Length);
                Assert.AreEqual(12,moved.Length);
                Assert.That(first[0],Is.GreaterThanOrEqualTo(8));
                Assert.That(moved[0],Is.LessThan(8));
                CollectionAssert.AreEqual(original,source.triangles);
                Assert.AreEqual(24,MeadowRouteExclusionBuilder.Filter(source,Matrix4x4.identity,_=>false).Length);
            }
            finally{if(source)Object.DestroyImmediate(source);Object.DestroyImmediate(owner);}
        }
    }
}
