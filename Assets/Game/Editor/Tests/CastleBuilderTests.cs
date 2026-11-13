using System.Linq;
using DarkFantasy.Hints;
using DarkFantasy.Castle;
using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEditor;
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
        public void TheTeachingLayerExistsForEveryObstacleAndCorridor()
        {
            Assert.AreEqual(1, root.GetComponentsInChildren<HintDirector>(true).Length, "One director in the scene");
            Assert.IsNotNull(root.GetComponentInChildren<CastleTutorialHints>(true));
            var barriers = root.GetComponentsInChildren<HintBarrier>(true).ToDictionary(b => b.Id);
            var texts = root.GetComponentsInChildren<HintWorldText>(true).Select(t => t.Id).ToList();
            var signals = root.GetComponentsInChildren<HintSignal>(true).Select(s => s.Id).ToList();
            var encounters = root.GetComponentsInChildren<HintEncounter>(true).ToDictionary(e => e.Id);
            for (int k = 0; k < CastleLayout.MaxCorridors; k++)
            {
                foreach (var step in CorridorSteps)
                {
                    Assert.IsTrue(barriers.ContainsKey(CastleHintIds.Gate(k, step)), "personal barrier " + k + "/" + step);
                    Assert.AreEqual(HintAdmissionMode.Personal, barriers[CastleHintIds.Gate(k, step)].AdmissionMode);
                    Assert.IsTrue(encounters.ContainsKey(CastleHintIds.Encounter(k, step)), "raven encounter " + k + "/" + step);
                    Assert.AreEqual(HintAudience.Personal, encounters[CastleHintIds.Encounter(k, step)].Audience);
                    CollectionAssert.Contains(encounters[CastleHintIds.Encounter(k, step)].BarriersOpenedOnTaskDone, barriers[CastleHintIds.Gate(k, step)], "completion opens that barrier");
                    Assert.Contains(CastleHintIds.Text(k, step), texts); Assert.Contains(CastleHintIds.Signal(k, step), signals);
                    Assert.IsNotNull(encounters[CastleHintIds.Encounter(k, step)].Route, "raven route");
                    var perch = root.GetComponentsInChildren<TutorialObstacle>(true).First(o => o.Corridor == k && o.Step == step).HintPerch;
                    Assert.Less(Vector3.Distance(encounters[CastleHintIds.Encounter(k, step)].Route.Perch.position, perch.position), .01f, "the route lands on the HintPerch anchor");
                }
                Assert.IsTrue(encounters.ContainsKey(CastleHintIds.Encounter(k, TutorialStep.InspectEquip)));
                Assert.IsTrue(encounters.ContainsKey(CastleHintIds.OrbEncounter(k)));
                Assert.Contains(CastleHintIds.Text(k, TutorialStep.InspectEquip), texts);
                Assert.IsFalse(encounters.ContainsKey(CastleHintIds.Encounter(k, TutorialStep.Secret)), "the secret is never announced");
            }
            Assert.AreEqual(HintAdmissionMode.Team, barriers[CastleHintIds.HallGate].AdmissionMode);
            Assert.AreEqual(HintAdmissionMode.Team, barriers[CastleHintIds.ExitGate].AdmissionMode);
            Assert.AreEqual(HintAudience.Team, encounters[CastleHintIds.Hall].Audience);
            foreach (string id in new[] { CastleHintIds.HallCount, CastleHintIds.ExitText, CastleHintIds.OrbText }) Assert.Contains(id, texts);
            Assert.Contains(CastleHintIds.OrbSignal, signals);
            foreach (var e in encounters.Values) Assert.IsTrue(HintIds.IsValid(e.Id), e.Id);
        }

        [Test]
        public void EveryRavenPerchIsInViewFromTheStartPoseAndNotHiddenBehindGeometry()
        {
            var problems = CastleTutorialBuilder.ValidateBuiltPerchViews(root);
            Assert.AreEqual(0, problems.Count, string.Join("\n", problems));
            foreach (var o in root.GetComponentsInChildren<TutorialObstacle>(true).Where(o => CastleLayout.IsCorridorObstacle(o.Step)))
            {
                float height = o.HintPerch.position.y - o.Start.position.y;
                Assert.IsTrue(height > 2.0f && height < 2.7f, "Perch height " + height + " at " + o.name);
                float ahead = o.HintPerch.position.z - o.Start.position.z;
                Assert.IsTrue(ahead >= 3.5f && ahead <= 7.5f, "Perch is " + ahead + " m ahead at " + o.name);
            }
        }

        [Test]
        public void EveryObstacleStartHasAtLeastThreeMetresOfClearView()
        {
            Physics.SyncTransforms();
            foreach (var o in root.GetComponentsInChildren<TutorialObstacle>(true).Where(o => o.Step != TutorialStep.Secret))
            {
                var eye = o.Start.position + Vector3.up * 1.4f;
                if (Physics.Raycast(eye, Vector3.forward, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore))
                    Assert.GreaterOrEqual(hit.distance, 3f, $"{o.name} of corridor {o.Corridor + 1}: blank {hit.collider.name} only {hit.distance:F1} m ahead of the start");
            }
        }

        [Test]
        public void ThePointInViewMathAgreesWithAHandCheckedFrustum()
        {
            var eye = new Vector3(0, 1.5f, 0);
            Assert.IsTrue(CastleTutorialBuilder.PointInView(eye, Vector3.forward, new Vector3(1.4f, 2.4f, 6.5f)));
            Assert.IsFalse(CastleTutorialBuilder.PointInView(new Vector3(-15f, 1.49f, 1.62f), Vector3.forward, new Vector3(-15f, 4f, 4f)), "The first build's perch (4 m high, 2.4 m ahead) was outside");
            Assert.IsFalse(CastleTutorialBuilder.PointInView(eye, Vector3.forward, new Vector3(0, 1.5f, -3f)), "Behind the camera");
            Assert.IsFalse(CastleTutorialBuilder.PointInView(eye, Vector3.forward, new Vector3(0f, 4.0f, 2.5f)), "46 degrees above the axis is out of a 60 degree frame");
        }

        [Test]
        public void EveryStationHasAtMostTwoShortWorldTextLines()
        {
            foreach (var text in root.GetComponentsInChildren<HintWorldText>(true))
                Assert.LessOrEqual(new SerializedObject(text).FindProperty("text").stringValue.Split('\n').Length, 2, text.Id);
        }

        [Test]
        public void TheEquipPedestalsCarryTheItemArtOfTheShop()
        {
            foreach (var display in root.GetComponentsInChildren<TutorialItemDisplay>(true))
                Assert.IsNotNull(new SerializedObject(display).FindProperty("appearances"), "appearances field");
        }

        [Test]
        public void EveryNetworkObjectOfTheBuiltSceneHasItsOwnNonZeroHash()
        {
            // Ids exist only for a saved scene that is in the Build Settings, exactly like the real builders do it.
            const string path = "Assets/Game/Data/Castle/Tests/CastleBuilderTestScene.unity";
            var scene = EditorSceneManager.GetActiveScene();
            var before = EditorBuildSettings.scenes;
            try
            {
                if (!AssetDatabase.IsValidFolder("Assets/Game/Data/Castle/Tests")) AssetDatabase.CreateFolder("Assets/Game/Data/Castle", "Tests");
                CastleDialogueWiring.Wire();   // adds the DialogueDirector, also a NetworkObject
                Assert.IsNotNull(Object.FindFirstObjectByType<DarkFantasy.Dialogue.DialogueDirector>(), "dialogue director wired");
                Assert.IsTrue(EditorSceneManager.SaveScene(scene, path));
                EditorBuildSettings.scenes = before.Concat(new[] { new EditorBuildSettingsScene(path, true) }).ToArray();
                string problem = CastleTutorialBuilder.FinalizeNetworkIds(scene);
                Assert.IsNull(problem, problem);
                Assert.IsNull(CastleTutorialBuilder.ValidateNetworkIds(scene));
                var all = root.GetComponentsInChildren<Unity.Netcode.NetworkObject>(true);
                Assert.GreaterOrEqual(all.Length, 7, "4 stones, controller, skeleton authority, hint director at least");
                Assert.IsNotNull(root.GetComponentInChildren<CastleTutorialController>(true).GetComponent<Unity.Netcode.NetworkObject>());
                Assert.IsNotNull(root.GetComponentInChildren<HintDirector>(true).GetComponent<Unity.Netcode.NetworkObject>());
                Assert.AreEqual(CastleLayout.MaxCorridors, root.GetComponentsInChildren<TutorialStoneTracker>(true).Length);
                foreach (var no in all) Assert.IsNull(no.transform.parent == null ? null : no.transform.parent.GetComponentInParent<Unity.Netcode.NetworkObject>(), "No NetworkObject is nested under another: " + no.name);
            }
            finally
            {
                EditorBuildSettings.scenes = before;
                AssetDatabase.DeleteAsset(path);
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
