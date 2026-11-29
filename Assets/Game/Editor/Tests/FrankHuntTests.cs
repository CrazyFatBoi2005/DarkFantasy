using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DarkFantasy.FranksConveyor;
using NUnit.Framework;
using DarkFantasy.Frank;
using DarkFantasy.Stealth;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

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

        [TestCase(1f, 102d)]
        [TestCase(2.5f, 102.5d)]
        [TestCase(4f, 103d)]
        public void RoomVoiceDecisionTakesBetweenTwoAndThreeSeconds(float delay, double expected)
        {
            Assert.That(FrankHunt.RoomVoiceDecisionTime(100d, delay), Is.EqualTo(expected));
        }

        [Test]
        public void RoomVoicePointsToTheRoomFromOutsideAndToTheSpeakerFromInside()
        {
            var room = new Vector3(6f, 2.72f, 0f);
            var speaker = new Vector3(7f, 2.72f, 1f);
            Assert.That(FrankHunt.RoomVoiceDestination(false, room, speaker), Is.EqualTo(room));
            Assert.That(FrankHunt.RoomVoiceDestination(true, room, speaker), Is.EqualTo(speaker));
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
                var front = ((GameObject)settings.FindProperty("frontDoor").objectReferenceValue).GetComponentInParent<DoorInteract>();
                var huntInScene = level.GetComponent<FrankHunt>();
                Assert.That(huntInScene, Is.Not.Null);
                var navigation = new SerializedObject(huntInScene).FindProperty("navigation").objectReferenceValue;
                Assert.That(navigation, Is.Not.Null);
                var test = new GameObject("Frank route test");
                var hunt = test.AddComponent<FrankHunt>();
                var listener = new GameObject("Test listener");
                listener.transform.SetParent(test.transform);
                var vision = listener.AddComponent<NpcVision>();
                var testSettings = new SerializedObject(hunt);
                testSettings.FindProperty("navigation").objectReferenceValue = navigation;
                testSettings.ApplyModifiedPropertiesWithoutUndo();
                var bedroom = home.TransformPoint(new Vector3(-5.9f, 2.72f, 3.8f));
                var mainHall = home.TransformPoint(new Vector3(3.92f, 0, 0));
                var porch = home.TransformPoint(new Vector3(3.92f, 0, -6.25f));
                var yard = home.TransformPoint(new Vector3(3.92f, 0, 6.25f));
                var lower = home.TransformPoint(new Vector3(6.0f, -2.55f, -4.0f));
                hunt.Configure(listener.transform, home, front, bedroom, 3.4f);
                HuntField("vision").SetValue(hunt, vision);
                try
                {
                    Assert.That(hunt.BuildNavigation(new Bounds(home.position, new Vector3(44, 23, 62))), Is.True);
                    AssertConnected(bedroom, mainHall);
                    AssertConnected(mainHall, lower);
                    AssertConnected(mainHall, porch);
                    AssertConnected(mainHall, yard);
                    var authoredRooms = new SerializedObject(huntInScene).FindProperty("houseRooms");
                    Assert.That(authoredRooms.arraySize, Is.GreaterThan(10));
                    var rooms = new FrankHuntRoom[authoredRooms.arraySize];
                    for (int i = 0; i < authoredRooms.arraySize; i++)
                    {
                        var room = (FrankHuntRoom)authoredRooms.GetArrayElementAtIndex(i).objectReferenceValue;
                        Assert.That(room, Is.Not.Null);
                        rooms[i] = room;
                        var probe = room.InvestigationPoint.position;
                        Assert.That(room.Contains(probe + Vector3.up * .03f), Is.True, room.name);
                        AssertConnected(mainHall, probe);
                    }
                    AssertVoiceSchedulesInvestigation(hunt, vision, home, rooms, mainHall);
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

        private static void AssertVoiceSchedulesInvestigation(FrankHunt hunt, NpcVision vision, Transform home,
            FrankHuntRoom[] rooms, Vector3 otherRoom)
        {
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            var hear = typeof(FrankHunt).GetMethod("HearHouseVoice", instance);
            var tick = typeof(FrankHunt).GetMethod("TickAt", instance);
            var destination = HuntField("destination");
            var office = rooms.Single(room => room.name == "Office");
            var roomArrival = office.InvestigationPoint.position;
            var speaker = home.TransformPoint(new Vector3(6.40f, 2.76f, -2.62f));
            Assert.That(office.Contains(speaker), Is.True);
            AssertConnected(roomArrival, speaker);
            hunt.SetRooms(rooms, Array.Empty<Transform>());

            foreach (bool alreadyInRoom in new[] { false, true })
            {
                vision.transform.position = (alreadyInRoom ? roomArrival : otherRoom) + Vector3.up * .50f;
                Assert.That(hunt.BeginAwakePatrol(), Is.True);
                var position = hunt.Position;
                var previousDestination = (Vector3)destination.GetValue(hunt);
                hear.Invoke(hunt, new object[] { speaker, 100d });
                UpdateAt(101.999d);
                Assert.That(hunt.Stage, Is.EqualTo(FrankHuntStage.Patrol));
                UpdateAt(102.499d);
                Assert.That(hunt.Position, Is.EqualTo(position));
                Assert.That(destination.GetValue(hunt), Is.EqualTo(previousDestination));

                UpdateAt(102.5d);
                Assert.That(hunt.Stage, Is.EqualTo(FrankHuntStage.Investigating));
                Assert.That(destination.GetValue(hunt), Is.EqualTo(alreadyInRoom ? speaker : roomArrival));
                if (!alreadyInRoom) AssertVisualPriority();
            }

            void UpdateAt(double now, params Transform[] members) =>
                tick.Invoke(hunt, new object[]
                {
                    now, members, (Predicate<Transform>)(_ => true), (Predicate<Transform>)(_ => true),
                    (Action<Transform>)(_ => { }), (Action<Transform>)(_ => { })
                });

            void AssertVisualPriority()
            {
                var decoy = new GameObject("Test sighting");
                decoy.transform.SetParent(vision.transform.parent);
                var target = decoy.AddComponent<StealthTarget>();
                decoy.transform.position = hunt.Position - Vector3.up * .50f + Vector3.forward * 2.6f;
                using var settings = new SerializedObject(vision);
                settings.FindProperty("obstructionMask").intValue = 0;
                settings.ApplyModifiedPropertiesWithoutUndo();
                vision.transform.rotation = Quaternion.identity;
                Assert.That(vision.CanSee(target), Is.True);
                var memory = new DetectionMemory();
                memory.Observe(true, false);
                memory.Advance(1f, false, target.transform.position, 5f, 1f);
                ((IDictionary<StealthTarget, DetectionMemory>)vision.Memories).Add(target, memory);

                UpdateAt(102.51d, decoy.transform);
                Assert.That(destination.GetValue(hunt), Is.EqualTo(roomArrival), "A suspicious glimpse cannot bypass the room.");
                memory.Advance(5f, false, target.transform.position, 5f, 1f);
                UpdateAt(102.52d, decoy.transform);
                Assert.That(hunt.Stage, Is.EqualTo(FrankHuntStage.Pursuing));
                Assert.That(destination.GetValue(hunt), Is.EqualTo(target.transform.position));
            }
        }

        private static FieldInfo HuntField(string name) =>
            typeof(FrankHunt).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);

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
