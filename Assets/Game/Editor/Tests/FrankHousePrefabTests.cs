using System.Linq;
using DarkFantasy.EditorTools;
using DarkFantasy.FranksConveyor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace DarkFantasy.EditorTests
{
    public sealed class FrankHousePrefabTests
    {
        [Test]
        public void BasementCutKeepsExteriorWindingUvAndSubmeshes()
        {
            var source=new Mesh {vertices=new[]{new Vector3(-2,0,-2),new Vector3(-2,0,2),new Vector3(2,0,2),new Vector3(2,0,-2)},
                uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right},colors=Enumerable.Repeat(Color.red,4).ToArray()};
            source.subMeshCount=2;source.SetTriangles(new[]{0,1,2},0);source.SetTriangles(new[]{0,2,3},1);source.RecalculateNormals();
            var cut=FrankHousePrefabIntegration.CutGround(source,new Rect(-.5f,-.5f,1,1));
            try
            {
                Assert.That(cut.subMeshCount,Is.EqualTo(2));float area=0;var v=cut.vertices;
                foreach(int sub in new[]{0,1})
                {
                    var tris=cut.GetTriangles(sub);
                    for(int i=0;i<tris.Length;i+=3)
                    {
                        var a=v[tris[i]];var b=v[tris[i+1]];var c=v[tris[i+2]];
                        var cross=Vector3.Cross(b-a,c-a);Assert.That(cross.y,Is.GreaterThan(0));area+=cross.magnitude*.5f;
                        var centre=(a+b+c)/3;Assert.That(Mathf.Abs(centre.x)<.5f&&Mathf.Abs(centre.z)<.5f,Is.False);
                    }
                }
                Assert.That(area,Is.EqualTo(15).Within(.0001f));
                for(int i=0;i<v.Length;i++)
                {
                    Assert.That(cut.uv[i].x,Is.EqualTo((v[i].x+2)/4).Within(.0001f));
                    Assert.That(cut.uv[i].y,Is.EqualTo((v[i].z+2)/4).Within(.0001f));
                    Assert.That(cut.colors[i],Is.EqualTo(Color.red));
                }
            }
            finally {Object.DestroyImmediate(source);Object.DestroyImmediate(cut);}
        }
        [Test]
        public void StonePerimeterReturnHasPersistentCollisionWithoutGaps()
        {
            var scene=EditorSceneManager.OpenPreviewScene(FrankHousePrefabIntegration.FarmScene);
            try
            {
                var root=scene.GetRootGameObjects().Single(g=>g.name=="House perimeter | joined stone returns");
                var walls=root.GetComponentsInChildren<MeshCollider>();Assert.That(walls.Length,Is.EqualTo(13));
                foreach(var wall in walls)Assert.That(AssetDatabase.Contains(wall.sharedMesh),Is.True);
                var ladder=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<HouseWindowLadder>()).Single();
                var bounds=ladder.GetComponent<BoxCollider>().bounds;
                Assert.That(bounds.min.z,Is.GreaterThan(.02f),"Ladder must be behind the courtyard's front return.");
                Assert.That(bounds.max.x,Is.LessThan(11.4f),"Ladder must be inside the east courtyard boundary.");
                var corner=new Vector3(11.9f,7,-.45f);
                foreach(var pair in new[]{new[]{new Vector3(11.9f,7,15.45f),corner},new[]{corner,new Vector3(5.1884f,7,-.45f)}})
                for(float t=.02f;t<1;t+=.04f)
                {
                    var point=Vector3.Lerp(pair[0],pair[1],t);
                    Assert.That(walls.Any(w=>w.GetComponent<Renderer>().bounds.Contains(point)),Is.True,point.ToString());
                }
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [TestCase(FrankHousePrefabIntegration.HouseScene)]
        [TestCase(FrankHousePrefabIntegration.FarmScene)]
        public void SavedScenesUseSameHouseAndPersistentGeometry(string path)
        {
            var scene=EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var houses=scene.GetRootGameObjects().Where(g=>PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g)==FrankHousePrefabIntegration.PrefabPath).ToArray();
                Assert.That(houses.Length,Is.EqualTo(1));var house=houses[0];
                var doors=house.GetComponentsInChildren<DoorInteract>(true);
                Assert.That(doors.Length,Is.EqualTo(13));
                const string doorArt="Assets/Game/Art/FranksFarmArchitecture/";
                foreach(var door in doors)
                {
                    string style=door.name=="Entry wall | door" ? "FrankHouseEntranceDoor" :
                        door.name=="Yard wall | door" ? "FrankHouseYardDoor" : "FrankHouseInteriorDoor";
                    Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(door),Is.EqualTo(doorArt+style+".prefab"),door.name);
                    var source=PrefabUtility.GetCorrespondingObjectFromOriginalSource(door);
                    Assert.That(AssetDatabase.GetAssetPath(source),Is.EqualTo(doorArt+"FrankHouseGreyboxDoor.prefab"),door.name);
                }
                Assert.That(house.GetComponentsInChildren<Camera>(true),Is.Empty);
                Assert.That(house.GetComponentInChildren<Unity.Netcode.NetworkManager>(true),Is.Null);
                Assert.That(house.transform.Find("House | furnished rooms R1"),Is.Not.Null);
                Assert.That(house.transform.Find("Outer route/Vertical ladder into office"),Is.Not.Null);
                foreach(var filter in house.GetComponentsInChildren<MeshFilter>(true))
                {if(filter.GetComponent<DarkFantasy.Rendering.AnimatedBillboard>())continue;Assert.That(filter.sharedMesh,Is.Not.Null,filter.name);Assert.That(AssetDatabase.Contains(filter.sharedMesh),Is.True,filter.name);}
                foreach(var t in house.GetComponentsInChildren<Transform>(true))Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject),Is.Zero,t.name);
                if(path==FrankHousePrefabIntegration.HouseScene)
                {
                    var play=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<FrankHousePlaytest>()).Single();
                    var settings=new SerializedObject(play);
                    Assert.That(settings.FindProperty("house").objectReferenceValue,Is.EqualTo(house.transform));
                    Assert.That(settings.FindProperty("approachPaving").objectReferenceValue,Is.Not.Null);
                }
                if(path==FrankHousePrefabIntegration.FarmScene)
                {
                    Assert.That(scene.GetRootGameObjects().Any(g=>g.name=="02 | Compact house shell"||g.name=="03 | Rooms and story props"),Is.False);
                    Assert.That(house.transform.position,Is.EqualTo(new Vector3(-4.0716f,6,5.0752f)));
                    var level=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ConveyorLevel>(true)).Single();var settings=new SerializedObject(level);
                    foreach(var field in new[]{"frontDoor","key","windowLight","windowFire","frankWakePoint","houseInterior"})Assert.That(settings.FindProperty(field).objectReferenceValue,Is.Not.Null,field);
                    var key=(GameObject)settings.FindProperty("key").objectReferenceValue;
                    Assert.That(key.GetComponent<ConveyorInteraction>().Action,Is.EqualTo(FarmAction.Key));
                    var door=(GameObject)settings.FindProperty("frontDoor").objectReferenceValue;
                    Assert.That(door.GetComponent<ConveyorInteraction>().Action,Is.EqualTo(FarmAction.Exit));
                    Assert.That(door.GetComponentInParent<DoorInteract>(),Is.Not.Null);
                    Assert.That(new SerializedObject(door.GetComponentInParent<DoorInteract>()).FindProperty("storyDriven").boolValue,Is.True);
                }
            }
            finally {EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
