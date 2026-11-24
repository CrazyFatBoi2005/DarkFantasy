using DarkFantasy.FranksConveyor;
using NUnit.Framework;
using DarkFantasy.Frank;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace DarkFantasy.EditorTests
{
    public sealed class FrankHuntTests
    {
        [Test]
        public void SkullLaunchKeepsTheHorizontalDirectionOfAnObliquePunch()
        {
            var stroke = new Vector3(.8f, -.25f, 1f);
            var launch = FrankGrabPose.StrikeLaunch(stroke, Vector3.forward);
            Assert.That(Vector3.Angle(Vector3.ProjectOnPlane(stroke, Vector3.up),
                Vector3.ProjectOnPlane(launch, Vector3.up)), Is.LessThan(.1f));
            Assert.That(launch.y, Is.GreaterThan(0f));
        }

        [Test]
        public void GrabHasTwoAnticipationFramesAndOneContactFrame()
        {
            Assert.That(FrankCharacter.StrikeTick(0), Is.Zero);
            Assert.That(FrankCharacter.StrikeTick(.24999), Is.EqualTo(1));
            Assert.That(FrankCharacter.StrikeTick(.250), Is.EqualTo(FrankCharacter.GrabFrame));
            Assert.That(FrankCharacter.StrikePoseFrame(3), Is.EqualTo(3));
            Assert.That(FrankCharacter.StrikePoseFrame(4), Is.EqualTo(4));
            Assert.That(FrankCharacter.StrikePoseFrame(6), Is.EqualTo(4));
            Assert.That(FrankCharacter.StrikePoseFrame(9), Is.EqualTo(5));
            Assert.That(FrankCharacter.StrikeTick(1.37499), Is.EqualTo(FrankCharacter.ImpactTick - 1));
            Assert.That(FrankCharacter.StrikePoseFrame(FrankCharacter.StrikeTick(1.375)), Is.EqualTo(FrankCharacter.FaceHitFrame));
            Assert.That(FrankCharacter.StrikePoseFrame(FrankCharacter.StrikeTick(3)), Is.EqualTo(FrankCharacter.FinalStrikeFrame));
        }

        [Test]
        public void WakeNeedsAnEscapeAndAnAudibleClueOrTheTrail()
        {
            Assert.That(FrankHunt.CanWake(false, false, 1f, .15f, true), Is.False);
            Assert.That(FrankHunt.CanWake(true, true, 1f, .15f, true), Is.False);
            Assert.That(FrankHunt.CanWake(true, false, .14f, .15f, false), Is.False);
            Assert.That(FrankHunt.CanWake(true, false, .15f, .15f, false), Is.True);
            Assert.That(FrankHunt.CanWake(true, false, 0f, .15f, true), Is.True);
        }

        [Test]
        public void AStrikeCannotReachASeparateFloor()
        {
            Assert.That(FrankHunt.InStrikeRange(new Vector3(1, .3f, .4f), 1.65f), Is.True);
            Assert.That(FrankHunt.InStrikeRange(new Vector3(0, 2.72f, 0), 1.65f), Is.False);
            Assert.That(FrankHunt.InStrikeRange(new Vector3(1.7f, 0, 0), 1.65f), Is.False);
        }

        [Test]
        public void AuthoredHouseConnectsTheBedroomStairsAndRoad()
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.OpenScene("Assets/Game/Scenes/FranksConveyor.unity", OpenSceneMode.Single);
            try
            {
                var level = Object.FindAnyObjectByType<ConveyorLevel>();
                Assert.That(level, Is.Not.Null);
                var settings = new SerializedObject(level);
                var home = ((BoxCollider)settings.FindProperty("houseInterior").objectReferenceValue).transform;
                var frank = ((GameObject)settings.FindProperty("frank").objectReferenceValue).transform;
                var front = ((GameObject)settings.FindProperty("frontDoor").objectReferenceValue).GetComponentInParent<DoorInteract>();
                var huntInScene = level.GetComponent<FrankHunt>();
                Assert.That(huntInScene, Is.Not.Null);
                var navigation = new SerializedObject(huntInScene).FindProperty("navigation").objectReferenceValue;
                Assert.That(navigation, Is.Not.Null);
                var test = new GameObject("Frank route test");
                var hunt = test.AddComponent<FrankHunt>();
                var testSettings = new SerializedObject(hunt);
                testSettings.FindProperty("navigation").objectReferenceValue = navigation;
                testSettings.ApplyModifiedPropertiesWithoutUndo();
                var bedroom = home.TransformPoint(new Vector3(-5.9f, 2.72f, 3.8f));
                var mainHall = home.TransformPoint(new Vector3(3.92f, 0, 0));
                var porch = home.TransformPoint(new Vector3(3.92f, 0, -6.25f));
                var yard = home.TransformPoint(new Vector3(3.92f, 0, 6.25f));
                var lower = home.TransformPoint(new Vector3(6.0f, -2.55f, -4.0f));
                hunt.Configure(frank, home, front, bedroom, 3.4f);
                try
                {
                    Assert.That(hunt.BuildNavigation(new Bounds(home.position, new Vector3(44, 23, 62))), Is.True);
                    AssertConnected(bedroom, mainHall);
                    AssertConnected(mainHall, lower);
                    AssertConnected(mainHall, porch);
                    AssertConnected(mainHall, yard);
                    var ground = (Collider)settings.FindProperty("chaseExteriorGround").objectReferenceValue;
                    Assert.That(ground.Raycast(new Ray(new Vector3(0f, 50f, -97f), Vector3.down), out var terrain, 100f), Is.True);
                    AssertConnected(porch, terrain.point);
                }
                finally { Object.DestroyImmediate(test); }
            }
            finally
            {
                if (previous.Length > 0 && !string.IsNullOrEmpty(previous[0].path))
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        private static void AssertConnected(Vector3 from, Vector3 to)
        {
            Assert.That(NavMesh.SamplePosition(from, out var start, 1.5f, NavMesh.AllAreas), Is.True, $"no surface near {from}");
            Assert.That(NavMesh.SamplePosition(to, out var end, 1.5f, NavMesh.AllAreas), Is.True, $"no surface near {to}");
            Assert.That(Mathf.Abs(to.y - end.position.y), Is.LessThan(.6f), $"wrong floor near {to}");
            var path = new NavMeshPath();
            Assert.That(NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path), Is.True);
            Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete), $"blocked route {start.position} to {end.position}");
        }
    }
}
