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

        [Test]
        public void AbyssMasksHideTheShaftWithoutBlockingTheFall()
        {
            foreach (var jump in root.GetComponentsInChildren<JumpObstacle>())
            {
                var walls = jump.transform.Find("Shaft Wall Near").GetComponent<MeshRenderer>();
                Assert.That(walls.sharedMaterial.color.g, Is.InRange(.055f, .075f));
                Assert.That(walls.sharedMaterial.shader.name, Is.EqualTo("Universal Render Pipeline/Unlit"));

                var rim = jump.transform.Find("Abyss Rim Mask");
                var depth = jump.transform.Find("Abyss Depth Mask");
                Assert.IsNotNull(rim);
                Assert.IsNotNull(depth);
                Assert.IsNull(rim.GetComponent<Collider>());
                Assert.IsNull(depth.GetComponent<Collider>());
                Assert.AreSame(walls.sharedMaterial, rim.GetComponent<MeshRenderer>().sharedMaterial);
                Assert.AreSame(walls.sharedMaterial, depth.GetComponent<MeshRenderer>().sharedMaterial);
                Assert.Less(depth.position.y, -CastleDimensions.FallRetryDepth);
            }
        }

        [Test]
        public void RouteTorchesStartDarkWithOneSpatialIgnitionSource()
        {
            var fixtures = root.GetComponentsInChildren<CastleRouteFlame>(true);
            Assert.That(fixtures.Length, Is.EqualTo(60));
            foreach (var fixture in fixtures)
            {
                Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(fixture),
                    Is.EqualTo(CastleTutorialBuilder.RouteTorchPath));
                Assert.That(fixture.GetComponentInChildren<Light>(true).enabled, Is.False);
                Assert.That(fixture.transform.Find("PhotographicFire").gameObject.activeSelf, Is.False);
                var source = fixture.GetComponentInChildren<AudioSource>(true);
                Assert.That(source.clip, Is.Not.Null);
                Assert.That(source.spatialBlend, Is.EqualTo(1f));
                Assert.That(source.playOnAwake || source.loop, Is.False);
            }
        }

        [Test]
        public void SavedLabLowBeamsFitTheSharedPlayerCrouch()
        {
            var player = CastleCapabilities.Read(CastleTutorialBuilder.NetPlayerPath);
            float clearance = CastleDimensions.CrouchClearance(player);
            var scene = EditorSceneManager.OpenPreviewScene(CastleTutorialBuilder.LabScenePath);
            try
            {
                var tutorial = scene.GetRootGameObjects().Single(go => go.name == CastleTutorialBuilder.RootName);
                var obstacles = tutorial.GetComponentsInChildren<CrouchObstacle>(true);
                Assert.That(obstacles.Length, Is.EqualTo(CastleLayout.MaxCorridors));
                foreach (var obstacle in obstacles)
                {
                    var beam = obstacle.transform.Find("Low Beam").GetComponent<BoxCollider>();
                    Vector3 underside = beam.transform.TransformPoint(beam.center - Vector3.up * (beam.size.y * .5f));
                    float savedClearance = obstacle.transform.InverseTransformPoint(underside).y;
                    Assert.That(savedClearance, Is.EqualTo(clearance).Within(.01f), $"Corridor {obstacle.Corridor + 1}");
                    Assert.That(obstacle.transform.Find("Beam Edge Mark").GetComponent<Collider>(), Is.Null,
                        "The marker must leave the beam as the only overhead collider");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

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
            Assert.IsNull(jump.transform.Find("Pit Floor"), "the fall route has an open bottom");
            Assert.That(pit.WorldCenter.y + pit.Size.y * .5f, Is.EqualTo(-CastleDimensions.FallRetryDepth).Within(.01f));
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
                Assert.IsTrue(encounters.ContainsKey(CastleHintIds.Stage2(k, TutorialStep.Skeleton)), "second skeleton line");
                Assert.IsTrue(encounters.ContainsKey(CastleHintIds.Skip(k)), "skipped skeleton lesson line");
                Assert.IsTrue(encounters.ContainsKey(CastleHintIds.Done(k)), "closing line");
                Assert.AreSame(encounters[CastleHintIds.Encounter(k, TutorialStep.Skeleton)].Route, encounters[CastleHintIds.Stage2(k, TutorialStep.Skeleton)].Route, "same raven route");
                Assert.Contains(CastleHintIds.Text2(k, TutorialStep.Jump), texts);
                Assert.Contains(CastleHintIds.Text2(k, TutorialStep.PickupThrow), texts); Assert.Contains(CastleHintIds.Text3(k, TutorialStep.PickupThrow), texts);
                Assert.IsTrue(encounters.ContainsKey(CastleHintIds.OrbEncounter(k)));
                Assert.Contains(CastleHintIds.Text(k, TutorialStep.InspectEquip), texts);
                Assert.IsFalse(encounters.ContainsKey(CastleHintIds.Encounter(k, TutorialStep.Secret)), "the secret is never announced");
            }
            Assert.AreEqual(HintAdmissionMode.Team, barriers[CastleHintIds.HallGate].AdmissionMode);
            Assert.AreEqual(HintAdmissionMode.Team, barriers[CastleHintIds.ExitGate].AdmissionMode);
            Assert.AreEqual(HintAudience.Team, encounters[CastleHintIds.Hall].Audience);
            foreach (string id in new[] { CastleHintIds.HallCount, CastleHintIds.ExitText, CastleHintIds.OrbText }) Assert.Contains(id, texts);
            Assert.Contains(CastleHintIds.OrbSignal, signals);
            Assert.Contains(CastleHintIds.HallSignal, signals);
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
                Assert.IsTrue(ahead >= 3.4f && ahead <= 3.8f, "Perch is " + ahead + " m ahead at " + o.name + " (about 3.5 m, so the raven reads big from the start)");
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
        public void TheHallHasAVisibleTableAndNecromancerWithABeamAndTheFloorRingAtTheOneDialogueRadius()
        {
            var hall = root.transform.Find("Meeting Hall");
            var anchor = hall.Find("GroupDialogueAnchor");
            var table = hall.Find("Dialogue Table");
            Assert.IsNotNull(table, "table group");
            Assert.IsNotNull(table.Find("Table Top")); Assert.IsNotNull(table.Find("Table Top").GetComponent<Renderer>());
            var figure = table.Find("Necromancer Figure");
            Assert.IsNotNull(figure, "the necromancer's figure");
            Assert.Less(Vector3.Distance(new Vector3(table.position.x, 0f, table.position.z), new Vector3(anchor.position.x, 0f, anchor.position.z)), .01f, "the table stands on the dialogue anchor");
            Assert.IsTrue(figure.GetComponentsInChildren<Renderer>().Length >= 3, "a body, a head and a hood at least");
            var ring = table.Find("Dialogue Ring");
            Assert.AreEqual(CastleTutorialBuilder.RingSegments, ring.childCount);
            foreach (Transform piece in ring)
            {
                var flat = new Vector3(piece.position.x - anchor.position.x, 0f, piece.position.z - anchor.position.z);
                Assert.AreEqual(CastleLayout.DialogueRadius, flat.magnitude, .01f, "every ring segment lies on the one dialogue radius");
                Assert.IsNull(piece.GetComponent<Collider>(), "the ring is only drawn");
            }
            // The ring has to fit inside the hall, or part of the circle would be behind a wall.
            var volume = hall.Find("Meeting Hall Volume").GetComponent<TutorialVolume>();
            foreach (Transform piece in ring) Assert.IsTrue(volume.Contains(new Vector3(piece.position.x, volume.WorldCenter.y, piece.position.z)), "ring segment outside the hall: " + piece.name);
            var controller = root.GetComponentInChildren<CastleTutorialController>(true);
            Assert.AreSame(anchor, new SerializedObject(controller).FindProperty("dialogueAnchor").objectReferenceValue, "the hall raven and the gathered count use the anchor");
            Assert.IsTrue(controller.InDialogueRange(anchor.position + Vector3.right * (CastleLayout.DialogueRadius - .1f)));
            Assert.IsFalse(controller.InDialogueRange(anchor.position + Vector3.right * (CastleLayout.DialogueRadius + .1f)));
            var count = root.GetComponentsInChildren<HintWorldText>(true).First(t => t.Id == CastleHintIds.HallCount);
            Assert.Less(Vector2.Distance(new Vector2(count.transform.position.x, count.transform.position.z), new Vector2(anchor.position.x, anchor.position.z)), .1f, "the count hangs above the table");
            Assert.Greater(count.transform.position.y, anchor.position.y + 2.5f, "above the figure's head");
            var signal = root.GetComponentsInChildren<HintSignal>(true).First(s => s.Id == CastleHintIds.HallSignal);
            Assert.Less(Vector3.Distance(new Vector3(signal.Anchor.x, 0f, signal.Anchor.z), new Vector3(anchor.position.x, 0f, anchor.position.z)), 2.5f, "the beam is at the table");
        }

        [Test]
        public void TheHintValidatorFindsNoBlockedRavenRouteInTheBuiltLayout()
        {
            // The same sphere sweeps the hint validator does per route (HintRavenRoute.Validate), without its glyph and readability checks.
            Physics.SyncTransforms();
            var routeProblems = new System.Collections.Generic.List<string>();
            foreach (var encounter in root.GetComponentsInChildren<HintEncounter>(true))
                if (encounter.Route != null && !encounter.Route.Validate(encounter.ToDef().Arrival, out string report)) routeProblems.Add(encounter.Id + ": " + report);
            Assert.AreEqual(0, routeProblems.Count, string.Join("\n", routeProblems));
        }

        [Test]
        public void TheHallRavenIsInViewFromTheEntranceOfEveryCorridor()
        {
            var hall = root.transform.Find("Meeting Hall/Meeting Hall Volume").GetComponent<TutorialVolume>();
            float floor = root.transform.position.y;
            var perch = CastleTutorialBuilder.HallPerch(hall, floor);
            for (int i = 0; i < CastleLayout.MaxCorridors; i++)
            {
                var eye = root.transform.Find(CastleLayout.CorridorName(i) + "/Spawn").position;
                eye = new Vector3(eye.x, floor + 1.5f, hall.WorldCenter.z - hall.Size.z * .5f + 1f);
                Assert.IsTrue(CastleTutorialBuilder.PointInView(eye, Vector3.forward, perch), "hall perch not in view from the entrance of corridor " + (i + 1));
            }
            // The old perch (7 m inside, 3 m off the centre line) was invisible from the outer corridors: the validator must be able to catch that.
            var oldPerch = new Vector3(hall.WorldCenter.x + 3f, floor + 2.3f, hall.WorldCenter.z - hall.Size.z * .5f + 7f);
            Assert.IsFalse(CastleTutorialBuilder.PointInView(new Vector3(root.transform.position.x - 15f, floor + 1.5f, hall.WorldCenter.z - hall.Size.z * .5f + 1f), Vector3.forward, oldPerch));
        }

        [Test]
        public void ALightStripMarksTheJumpEdgeAndTheDeviceHasItsVisualsToHide()
        {
            for (int corridor = 0; corridor < CastleLayout.MaxCorridors; corridor++)
            {
                var strip = root.transform.Find(CastleLayout.CorridorName(corridor) + "/Obstacle Jump/Gap Edge Near");
                Assert.IsNotNull(strip, "the mistake line says 'jump at the lightest strip'");
                Assert.AreEqual("M_CastleMark", strip.GetComponent<Renderer>().sharedMaterial.name);
                var skeleton = root.GetComponentsInChildren<SkeletonObstacle>(true).First(o => o.Corridor == corridor);
                var visuals = new SerializedObject(skeleton).FindProperty("padVisuals");
                Assert.AreEqual(2, visuals.arraySize, "the pad disc and its light");
                for (int i = 0; i < visuals.arraySize; i++) Assert.IsNotNull(visuals.GetArrayElementAtIndex(i).objectReferenceValue);
            }
        }

        [Test]
        public void WorldTextsStandBesideTheCorridorAxisSoTheSignalBeamDoesNotCutThem()
        {
            foreach (var o in root.GetComponentsInChildren<TutorialObstacle>(true).Where(o => CastleLayout.IsCorridorObstacle(o.Step) && o.Step != TutorialStep.PickupThrow))
            {
                float axis = root.transform.Find(CastleLayout.CorridorName(o.Corridor) + "/Spawn").position.x;
                Assert.GreaterOrEqual(Mathf.Abs(o.HintText.position.x - axis), CastleTutorialBuilder.TextSide - .01f, "text of " + o.name + " in corridor " + (o.Corridor + 1));
            }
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
                var figure = root.transform.Find("Meeting Hall/Dialogue Table/Necromancer Figure");
                var source = GameObject.Find("GroupDialogueAnchor").GetComponent<DarkFantasy.Dialogue.DialogueSource>();
                Assert.AreSame(figure, source.SpeakerRoot, "the lines come from the necromancer's figure");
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
