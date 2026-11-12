using System.Linq;
using DarkFantasy.Castle;
using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    /// <summary>Builds the tutorial into an empty scene and checks the authoring contract the hints system relies on.</summary>
    public class CastleBuilderTests
    {
        private GameObject root;
        private readonly PlayerCapabilities caps = PlayerCapabilities.Fallback;

        [OneTimeSetUp]
        public void Build()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            root = CastleTutorialBuilder.BuildForTest(caps);
        }

        [OneTimeTearDown]
        public void Cleanup() { if (root != null) Object.DestroyImmediate(root); }

        private static readonly TutorialStep[] CorridorSteps = { TutorialStep.Jump, TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton, TutorialStep.Stealth };

        [Test]
        public void EveryCorridorHasEveryObstacleWithTheFullSetOfAnchors()
        {
            for (int corridor = 0; corridor < CastleLayout.MaxCorridors; corridor++)
            {
                var corr = root.transform.Find(CastleLayout.CorridorName(corridor));
                Assert.IsNotNull(corr, "Corridor " + corridor);
                foreach (var step in CorridorSteps.Concat(new[] { TutorialStep.Secret, TutorialStep.InspectEquip }))
                {
                    var group = corr.Find(CastleLayout.ObstacleName(step));
                    Assert.IsNotNull(group, $"Corridor {corridor + 1}/Obstacle {step}");
                    foreach (string anchor in new[] { "Start", "End", "HintPerch", "HintText", "Barrier" })
                        Assert.IsNotNull(group.Find(anchor), $"Corridor {corridor + 1}/Obstacle {step}/{anchor}");
                    Assert.IsNotNull(group.GetComponent<TutorialObstacle>(), "obstacle component on " + group.name);
                }
            }
        }

        [Test]
        public void BarriersArePlainCollidersWithoutAnyVisual()
        {
            foreach (var obstacle in root.GetComponentsInChildren<TutorialObstacle>(true))
            {
                var barrier = obstacle.Barrier;
                Assert.IsNotNull(barrier, obstacle.name);
                Assert.IsNotNull(barrier.GetComponent<Collider>(), "Collider on the barrier of " + obstacle.name);
                Assert.IsNull(barrier.GetComponent<Renderer>(), "No barrier visuals of our own: " + obstacle.name);
            }
            foreach (var gate in root.GetComponentsInChildren<TutorialGate>(true))
            {
                Assert.IsNotNull(gate.Blocker.GetComponent<Collider>());
                Assert.IsNull(gate.Blocker.GetComponent<Renderer>(), "Gates have no visuals of their own");
            }
        }

        [Test]
        public void ControllerExposesAnchorsAndTheLinearOrderOfEveryCorridor()
        {
            var controller = root.GetComponentInChildren<CastleTutorialController>(true);
            Assert.IsNotNull(controller);
            for (int corridor = 0; corridor < CastleLayout.MaxCorridors; corridor++)
            {
                float lastZ = float.NegativeInfinity;
                foreach (var step in CorridorSteps)
                {
                    var start = controller.ObstacleStart(corridor, step); var end = controller.ObstacleEnd(corridor, step);
                    Assert.IsNotNull(start, $"{corridor}/{step} start"); Assert.IsNotNull(end, $"{corridor}/{step} end");
                    Assert.Greater(end.position.z, start.position.z, "End is past the start");
                    Assert.Greater(start.position.z, lastZ, "Obstacles follow each other in the agreed order");
                    lastZ = end.position.z;
                }
            }
            Assert.IsNull(controller.ObstacleStart(9, TutorialStep.Jump));
        }

        [Test]
        public void GeometryFollowsTheMeasuredCapabilities()
        {
            var jump = root.GetComponentsInChildren<JumpObstacle>(true)[0];
            var pit = jump.transform.Find("Pit Volume").GetComponent<TutorialVolume>();
            Assert.AreEqual(CastleDimensions.GapWidth(caps), pit.Size.z, .01f, "Pit width is the computed gap");
            var beam = root.transform.Find("Corridor 1/Obstacle Crouch/Low Beam");
            float bottom = beam.localPosition.y - beam.localScale.y * .5f;
            Assert.AreEqual(CastleDimensions.CrouchClearance(caps), bottom, .01f, "Beam underside is the computed clearance");
            var target = root.transform.Find("Corridor 1/Obstacle PickupThrow/Throw Target");
            var stone = root.transform.Find("Corridor 1/Obstacle PickupThrow/Marked Pedestal");
            Assert.IsNotNull(target); Assert.IsNotNull(stone);
            Assert.AreEqual(CastleDimensions.TargetHeight, target.localPosition.y, .01f);
        }

        [Test]
        public void CorridorsDoNotOverlapAndFeedTheSharedHall()
        {
            var centers = Enumerable.Range(0, CastleLayout.MaxCorridors).Select(i => root.transform.Find(CastleLayout.CorridorName(i) + "/Spawn").position.x).ToArray();
            for (int i = 1; i < centers.Length; i++) Assert.GreaterOrEqual(centers[i] - centers[i - 1], 9.9f, "Corridors are separated by walls and niches");
            var hall = root.transform.Find("Meeting Hall");
            Assert.IsNotNull(hall.Find("GroupDialogueAnchor"), "Marker the dialogue wiring looks for");
            Assert.IsNotNull(hall.Find("Meeting Hall Volume"));
            Assert.IsNotNull(root.transform.Find("Orb Room/Necromancer Orb"));
            Assert.IsNotNull(root.GetComponentInChildren<TutorialExitPortal>(true));
            Assert.AreEqual(1, root.GetComponentsInChildren<CastleTutorialController>(true).Length);
            Assert.AreEqual(2, root.GetComponentsInChildren<TutorialGate>(true).Length, "Hall gate and exit gate");
        }

        [Test]
        public void EveryVolumeAndReferenceIsAssigned()
        {
            foreach (var obstacle in root.GetComponentsInChildren<TutorialObstacle>(true))
            {
                var so = new UnityEditor.SerializedObject(obstacle);
                var property = so.GetIterator();
                bool enter = true;
                while (property.NextVisible(enter))
                {
                    enter = false;
                    if (property.propertyType != UnityEditor.SerializedPropertyType.ObjectReference || property.name == "m_Script") continue;
                    if (obstacle is PickupThrowObstacle && (property.name == "stone" || property.name == "tracker") && property.objectReferenceValue == null) continue;   // only when Item_Stone is missing
                    Assert.IsNotNull(property.objectReferenceValue, $"{obstacle.name}.{property.name} is not assigned");
                }
            }
        }

        [Test]
        public void TheControllerHasEveryCorridorSpawnAndObstacle()
        {
            var controller = root.GetComponentInChildren<CastleTutorialController>(true);
            var so = new UnityEditor.SerializedObject(controller);
            Assert.AreEqual(CastleLayout.MaxCorridors, so.FindProperty("corridorSpawns").arraySize);
            Assert.AreEqual(root.GetComponentsInChildren<TutorialObstacle>(true).Length, so.FindProperty("obstacles").arraySize);
            Assert.AreEqual(CastleLayout.MaxCorridors, so.FindProperty("displays").arraySize);
            Assert.IsNotNull(so.FindProperty("meetingHall").objectReferenceValue);
            Assert.IsNotNull(so.FindProperty("orbPoint").objectReferenceValue);
            Assert.AreEqual(CastleLayoutTag.CurrentVersion, root.GetComponent<CastleLayoutTag>().Version);
        }
    }
}
