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
                var horse = (Animator)data.FindProperty("riggedHorse").objectReferenceValue;
                var walk = (AnimationClip)data.FindProperty("riggedWalk").objectReferenceValue;
                Assert.That(horse, Is.Not.Null);
                Assert.That(horse.transform.IsChildOf(vehicle.Find("Draught horse")));
                Assert.That(walk.frameRate, Is.EqualTo(8));
                var draughtLeg = horse.GetComponentsInChildren<Transform>(true).Single(t => t.name == "frontleg0");
                wagon.ApplyVisual(44f, out var wagonPoint, out _);
                var drivenPose = draughtLeg.localRotation;
                wagon.ApplyVisual(44.7f, out var nextWagonPoint, out _);
                Assert.That(Vector3.Distance(wagonPoint, nextWagonPoint), Is.GreaterThan(.4f));
                Assert.That(Quaternion.Angle(drivenPose, draughtLeg.localRotation), Is.GreaterThan(1f));
                var pale = roots.SelectMany(g => g.GetComponentsInChildren<FarmRoamingHorse>()).Single();
                Assert.That(pale.transform.GetChild(0).localScale.x, Is.EqualTo(1.28f).Within(.001f));
                var coupling = vehicle.Find("Wagon coupling | shafts and breast harness");
                Assert.That(coupling, Is.Not.Null);
                foreach (string side in new[] { "Left ", "Right " })
                {
                    var shaft = coupling.Find(side + "shaft extension");
                    var loopPart = coupling.Find(side + "shaft loop");
                    var shaftStart = shaft.localPosition - shaft.localRotation * Vector3.forward * (shaft.localScale.z / 2);
                    Assert.That(shaftStart.y, Is.GreaterThan(.60f), side + "shaft must clear the road");
                    var shaftEnd = shaft.localPosition + shaft.localRotation * Vector3.forward * (shaft.localScale.z / 2);
                    var loopStart = loopPart.localPosition - loopPart.localRotation * Vector3.forward * (loopPart.localScale.z / 2);
                    Assert.That(Vector3.Distance(shaftEnd, loopStart), Is.LessThan(.04f),
                        side + "shaft must meet the leather loop");
                }
                var paleData = new SerializedObject(pale);
                Assert.That(paleData.FindProperty("walk").objectReferenceValue, Is.SameAs(walk));
                var loop = paleData.FindProperty("route");
                var first = loop.GetArrayElementAtIndex(0).vector3Value;
                Assert.That(loop.arraySize, Is.GreaterThan(8));
                Assert.That(loop.GetArrayElementAtIndex(loop.arraySize - 1).vector3Value, Is.EqualTo(first));
                for (int i = 0; i < loop.arraySize; i++)
                    Assert.That(loop.GetArrayElementAtIndex(i).vector3Value.z, Is.LessThan(-7f));
                var paleRig = (Animator)paleData.FindProperty("horse").objectReferenceValue;
                var leg = paleRig.GetComponentsInChildren<Transform>().Single(t => t.name == "frontleg0");
                pale.ApplyTime(0);
                var initialPose = leg.localRotation;
                pale.ApplyTime(.68);
                Assert.That(Quaternion.Angle(initialPose, leg.localRotation), Is.GreaterThan(1f));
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
