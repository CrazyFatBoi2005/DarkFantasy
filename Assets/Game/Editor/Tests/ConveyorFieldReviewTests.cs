using System;
using System.Linq;
using System.Reflection;
using DarkFantasy.FranksConveyor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class ConveyorFieldReviewTests
    {
        private const string SceneFile = "Assets/Game/Scenes/FranksConveyor.unity";
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static T[] Objects<T>(Scene scene) where T : Component
            => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>()).ToArray();

        [Test]
        public void WellAndPorchRemoveOnlyTheGroundInTheirFootprints()
        {
            var scene=EditorSceneManager.OpenPreviewScene(SceneFile);
            try
            {
                var terrain=Objects<MeshCollider>(scene).Single(c=>c.name=="Relief | Continuous authoritative terrain");
                var shaft=Objects<MeshCollider>(scene).Single(c=>c.name=="Stone-lined shaft | below grade");
                var deck=Objects<BoxCollider>(scene).Single(c=>c.name=="Covered porch deck");
                Physics.SyncTransforms();
                Ray Down(float x,float z)=>new(new Vector3(x,8f,z),Vector3.down);
                Assert.That(terrain.Raycast(Down(31.46f,10.58f),out var ground,2.5f),Is.False);
                Assert.That(shaft.Raycast(Down(31.46f,10.58f),out var floor,9f),Is.True);
                Assert.That(floor.point.y,Is.EqualTo(1f).Within(.04f));
                Assert.That(terrain.Raycast(Down(33.06f,10.58f),out ground,2.5f),Is.True);
                Assert.That(terrain.Raycast(Down(.62f,-2.21f),out ground,2.5f),Is.False);
                Assert.That(deck.Raycast(Down(.62f,-2.21f),out var surface,2.5f),Is.True);
                Assert.That(surface.point.y,Is.EqualTo(6f).Within(.025f));
                Assert.That(terrain.sharedMesh,Is.SameAs(terrain.GetComponent<MeshFilter>().sharedMesh));

                var oldApproach = scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MeshRenderer>(true))
                    .Single(r=>r.name=="Front approach" && r.transform.parent.name=="Shell");
                Assert.That(oldApproach.gameObject.activeInHierarchy, Is.False);
                for (float x=-1.3f; x<2.8f; x+=.25f)
                {
                    Assert.That(terrain.Raycast(Down(x,-2.64f),out var approach,2.5f),Is.True);
                    Assert.That(approach.point.y,Is.EqualTo(surface.point.y).Within(.08f));
                    Assert.That(deck.Raycast(Down(x,-2.20f),out _,2.5f),Is.True);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void WestBankBouldersHaveTheirVisibleSolidMeshesAndRealTerrainContact()
        {
            var scene=EditorSceneManager.OpenPreviewScene(SceneFile);
            try
            {
                var terrain=Objects<MeshCollider>(scene).Single(c=>c.name=="Relief | Continuous authoritative terrain");
                var rocks=Objects<MeshCollider>(scene).Where(c=>c.name=="Solid bank boulder").ToArray();
                Assert.That(rocks.Length,Is.EqualTo(23));
                foreach (var rock in rocks)
                {
                    var bounds=rock.bounds;
                    Assert.That(rock.sharedMesh,Is.SameAs(rock.GetComponent<MeshFilter>().sharedMesh));
                    Assert.That(rock.isTrigger,Is.False);
                    Assert.That(terrain.Raycast(new Ray(bounds.center+Vector3.up*10f,Vector3.down),out var support,30f),Is.True);
                    Assert.That(bounds.min.y,Is.LessThan(support.point.y+.16f),rock.transform.position.ToString());
                    Assert.That(bounds.max.y,Is.GreaterThan(support.point.y+2f));
                }

                // Sample uninterrupted cross-sections through the visible rocks at player body height.
                for (float z=-30f; z<=30f; z+=.25f)
                {
                    Assert.That(terrain.Raycast(new Ray(new Vector3(-28f,35f,z),Vector3.down),out var support,64f),Is.True);
                    var across = new Ray(new Vector3(-20f,support.point.y+.6f,z),Vector3.left);
                    Assert.That(rocks.Any(rock=>rock.Raycast(across,out _,20f)), Is.True, $"Gap in bank at z={z:F2}");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void OnlyHealthyEnclosurePostsAreRegisteredAndFrankGroundMarkersShareHuntOffset()
        {
            var scene=EditorSceneManager.OpenPreviewScene(SceneFile);
            try
            {
                var round=Objects<FarmSheepRound>(scene).Single();
                var data=new SerializedObject(round);
                var enclosure=(BoxCollider)data.FindProperty("healthyEnclosure").objectReferenceValue;
                var list=data.FindProperty("healthyTiePosts");
                var posts=Enumerable.Range(0,list.arraySize).Select(i=>(BoxCollider)list.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                Assert.That(posts.Length,Is.EqualTo(20));
                Assert.That(posts.Distinct().Count(),Is.EqualTo(posts.Length));
                foreach(var post in posts)
                {
                    Assert.That(post.name,Is.EqualTo("FencePost"));
                    Assert.That(enclosure.bounds.SqrDistance(post.bounds.center),Is.LessThan(.01f));
                }
                var offset=typeof(FarmSheepRound).GetMethod("FrankActorPosition",BindingFlags.NonPublic|BindingFlags.Static);
                foreach(var ground in new[]{new Vector3(.65f,6f,1.28f),new Vector3(-15.32f,-5.98f,78.35f)})
                    Assert.That((Vector3)offset.Invoke(null,new object[]{ground}),Is.EqualTo(ground+Vector3.up*.5f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void LeadTransfersAHorizontalShoveWhichDecaysWithoutAFall()
        {
            var root=new GameObject("Isolated sheep contact proof");
            root.transform.position=new Vector3(390,80,390);
            try
            {
                GameObject Make(string name,Vector3 local)
                {
                    var go=new GameObject(name);go.transform.SetParent(root.transform,false);go.transform.localPosition=local;return go;
                }
                var floor=Make("Floor",new Vector3(0,-.1f,0)).AddComponent<BoxCollider>();
                floor.size=new Vector3(10,.2f,10);
                FarmSheepActor Sheep(float z)
                {
                    var body=Make("Sheep",new Vector3(0,.025f,z));
                    var collider=body.AddComponent<CapsuleCollider>();
                    collider.center=Vector3.up*.52f;collider.height=1f;collider.radius=.28f;
                    return body.AddComponent<FarmSheepActor>();
                }
                var first=Sheep(0);var second=Sheep(.66f);
                var leader=Make("Leader",new Vector3(0,.03f,4)).transform;
                typeof(FarmSheepActor).GetProperty("CanAcceptShove",Instance).SetValue(second,true);
                var update=typeof(FarmSheepActor).GetMethod("AdvanceShove",Instance);
                var before=second.transform.position;
                Physics.SyncTransforms();
                first.Follow(leader,floor,.04f);
                for(int i=0;i<12;i++)update.Invoke(second,new object[]{floor,.04f});
                var after=second.transform.position;
                Assert.That(Vector3.Distance(before,after),Is.GreaterThan(.12f));
                Assert.That(after.y,Is.EqualTo(before.y).Within(.02f));
                for(int i=0;i<80;i++)update.Invoke(second,new object[]{floor,.04f});
                var stopped=second.transform.position;
                for(int i=0;i<10;i++)update.Invoke(second,new object[]{floor,.04f});
                Assert.That(second.transform.position,Is.EqualTo(stopped));
                Assert.That(Vector3.Angle(second.transform.up,Vector3.up),Is.LessThan(.1f));
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
