using System.Collections.Generic;
using System.Linq;
using DarkFantasy.EditorTools;
using DarkFantasy.Paths;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTests
{
    public sealed class RouteClearanceTests
    {
        private Scene scene;

        [SetUp]
        public void CreateScene() => scene = SceneManager.CreateScene("Route clearance test",
            new CreateSceneParameters(LocalPhysicsMode.Physics3D));

        [TearDown]
        public void CloseScene() => EditorSceneManager.CloseScene(scene, true);

        [Test]
        public void SamplingKeepsCornersAndRefusesToTruncateRequestedCoverage()
        {
            var points = new[] { Vector3.zero, Vector3.right, Vector3.right + Vector3.forward };
            Assert.IsTrue(RouteClearanceGeometry.TrySample(points, .3f, 20, out var samples));
            Assert.Contains(points[1], samples);
            Assert.AreEqual(points[2], samples.Last());
            for (int i = 1; i < samples.Count; i++)
                Assert.LessOrEqual(Vector3.Distance(samples[i - 1], samples[i]), .3001f);
            Assert.IsFalse(RouteClearanceGeometry.TrySample(points, .3f, 3, out _));
        }

        [Test]
        public void ReportsCargoAndBodySeparatelyAndIgnoresTriggers()
        {
            var floor = MakeBox("Floor", new Vector3(0, -.1f, 0), new Vector3(6, .2f, 8));
            var wall = MakeBox("Narrow railing", new Vector3(.54f, .7f, -.6f), new Vector3(.15f, 1.4f, .9f));
            var lintel = MakeBox("Low lintel", new Vector3(0, 1.7f, .8f), new Vector3(1.5f, .55f, .3f));
            var trigger = MakeBox("Trigger", new Vector3(0, .75f, -2), new Vector3(2, 1.5f, .3f));
            trigger.isTrigger = true;
            var settings = new RouteClearanceSettings(.36f, 1.7f, new Vector3(1.15f, .45f, .6f));
            var samples = Check(settings, floor, new[] { Vector3.back * 2.5f, Vector3.forward * 2.5f })[0];

            Assert.IsTrue(samples.Any(sample => sample.CargoObstacle == wall &&
                (sample.Issues & RouteClearanceIssue.BodyBlocked) == 0));
            Assert.IsTrue(samples.Any(sample => sample.BodyObstacle == lintel));
            Assert.IsTrue(samples.Any(sample => sample.Position.z < -1.8f && sample.Issues == RouteClearanceIssue.None));
            Assert.IsFalse(samples.Any(sample => sample.BodyObstacle == trigger || sample.CargoObstacle == trigger));
        }

        [Test]
        public void SeparatesSlopesFromMissingGroundAndDoesNotBlockOnAWalkableRamp()
        {
            var ramp = MakeBox("Ramp", Vector3.zero, new Vector3(3, .2f, 3));
            ramp.transform.rotation = Quaternion.Euler(0, 0, 20);
            var steep = MakeBox("Steep", Vector3.forward * 4, new Vector3(3, .2f, 3));
            steep.transform.rotation = Quaternion.Euler(0, 0, 58);

            var sections = new List<Vector3[]>
            {
                new[] { Vector3.left * .5f, Vector3.right * .5f },
                new[] { Vector3.forward * 4 - Vector3.right * .3f, Vector3.forward * 4 + Vector3.right * .3f },
                new[] { Vector3.right * 8, Vector3.right * 9 }
            };
            var probe = new RouteClearanceProbe(scene, new RouteClearanceSettings(), new[] { ramp, steep });
            Assert.IsTrue(probe.TryCheck(sections, out var result, out string error), error);

            Assert.IsTrue(result[0].All(sample => sample.Issues == RouteClearanceIssue.None));
            Assert.IsTrue(result[1].All(sample => (sample.Issues & RouteClearanceIssue.Steep) != 0));
            Assert.IsTrue(result[2].All(sample => sample.Issues == RouteClearanceIssue.MissingGround));
        }

        [Test]
        public void ChecksTheExistingWaypointBranchAndLeavesTheRouteUnchanged()
        {
            var floor = MakeBox("Floor", new Vector3(0, -.1f, 0), new Vector3(10, .2f, 10));
            var blocker = MakeBox("Branch obstacle", new Vector3(1.5f, .5f, 0), Vector3.one);
            var root = new GameObject("Waypoint path");
            SceneManager.MoveGameObjectToScene(root, scene);
            var path = root.AddComponent<WaypointPath>();
            WaypointPathEditor.AddPoint(path);
            WaypointPathEditor.AddPoint(path);
            WaypointPathEditor.AddPoint(path);
            path.Points[0].position = Vector3.back * 2;
            path.Points[1].position = Vector3.zero;
            path.Points[2].position = Vector3.forward * 2;
            Transform branch = RoutePointEditor.StartBranch(path, path.Points, path.Branches, path.Points[1],
                Vector3.forward, 3, false);
            branch.position = Vector3.right * 3;
            Assert.IsTrue(WaypointPathEditor.TrySampleRoutes(path, out var curves, out _, out string error), error);

            var probe = new RouteClearanceProbe(scene, new RouteClearanceSettings(), new[] { floor });
            Assert.IsTrue(probe.TryCheck(curves, out var result, out error), error);

            Assert.AreEqual(2, result.Count);
            Assert.IsTrue(result[0].All(sample => sample.Issues == RouteClearanceIssue.None));
            Assert.IsTrue(result[1].Any(sample => sample.BodyObstacle == blocker));
            Assert.AreEqual(Vector3.right * 3, branch.position);
            Assert.AreEqual(3, path.Points.Count);
            Assert.AreEqual(1, path.Branches.Count);
        }

        private List<RouteClearanceSample[]> Check(RouteClearanceSettings settings, Collider floor, Vector3[] route)
        {
            var probe = new RouteClearanceProbe(scene, settings, new[] { floor });
            Assert.IsTrue(probe.TryCheck(new[] { route }, out var result, out string error), error);
            return result;
        }

        private BoxCollider MakeBox(string name, Vector3 center, Vector3 size)
        {
            var box = new GameObject(name, typeof(BoxCollider));
            SceneManager.MoveGameObjectToScene(box, scene);
            box.transform.position = center;
            var collider = box.GetComponent<BoxCollider>();
            collider.size = size;
            return collider;
        }
    }
}
