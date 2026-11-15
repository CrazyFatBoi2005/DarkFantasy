using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Paths;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class FarmArrivalRegressionTests
    {
        [Test] public void WagonFollowsThePaintedRoadPastThePortalWithoutRoadGeometry()
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/FranksConveyor.unity");
            try
            {
                var roots=scene.GetRootGameObjects();
                var path=roots.SelectMany(g=>g.GetComponentsInChildren<WaypointPath>()).Single(p=>p.name=="Main approach");
                var wagon=roots.SelectMany(g=>g.GetComponentsInChildren<FarmRoadWagon>()).Single();
                var data=new SerializedObject(wagon);
                var route=data.FindProperty("route");
                Assert.That(path.Points[0].position.z,Is.LessThan(-160));
                Assert.That(path.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh,Is.False);
                var mask=path.GroundColliders.Single().GetComponent<GroundPathMask>();
                Vector3 tail=route.GetArrayElementAtIndex(route.arraySize-1).vector3Value;
                Assert.That(tail.z,Is.EqualTo(path.Points[0].position.z).Within(.02));
                Assert.That(tail.x,Is.EqualTo(path.Points[0].position.x).Within(.02));
                Assert.That(tail.z,Is.GreaterThan(mask.WorldBounds.y));
                var vehicle=(Transform)data.FindProperty("vehicle").objectReferenceValue;
                Assert.That(data.FindProperty("draughtHorse").objectReferenceValue,Is.Not.Null);
                Assert.That(vehicle.Find("Draught horse").localPosition.z,Is.GreaterThan(1.75));
                Assert.That(data.FindProperty("horseLegs").arraySize,Is.EqualTo(4));
                Assert.That(data.FindProperty("horseShins").arraySize,Is.EqualTo(4));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test] public void OppositeHorseLegsTrotTogetherAndEachStepRepeatsByDistance()
        {
            for (int i=0;i<4;i++)
            {
                float x=FarmRoadWagon.HoofAngles(.35f,i).x;
                Assert.That(Mathf.Abs(x),Is.GreaterThan(10f));
                Assert.That(FarmRoadWagon.HoofAngles(.35f,3-i).x,Is.EqualTo(x).Within(.001f));
                Assert.That(FarmRoadWagon.HoofAngles(.35f+2.55f,i).x,Is.EqualTo(x).Within(.001f));
            }
        }
    }
}
