#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UHPA.Contacts.Batched;
using UHPA.Gait;
using UHPA.Playground.Showcase;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests.Showcase
{
    public sealed class HighStairShowcaseTests
    {
        private Scene scene;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest]
        public IEnumerator HalfLegRisersUseStepToForWatcherMannequinAndSlowWatcher()
        {
            var setup = Type.GetType("UHPA.Playground.Editor.GaitShowcaseSceneSetup, UHPA.Playground.Showcase.Editor", true);
            scene = (Scene)setup.GetMethod("BuildTerrainScene", new[] { typeof(bool) }).Invoke(null, new object[] { true });
            var director = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<GaitShowcaseDirector>()).Single();
            director.ManualStepping = true;
            director.ConfigureWatcherOnly(false);
            director.Initialize();
            var bodies = director.Bodies.Where(body => body.StationIndex == 4).ToArray();
            Assert.That(bodies.Length, Is.EqualTo(3));
            // Replace only this temporary scene's high flight. The shipped stations remain unchanged.
            UnityEngine.Object.DestroyImmediate(director.transform.Find("Station 5 course").gameObject);
            foreach (var body in bodies)
            {
                float leg = body.LegReach;
                var course = TerrainCourse.Stairs(.5f * leg, .65f * leg, 8);
                body.ConfigureTerrain(course, body.BodyIndex == 2 ? .36f : .6f);
                var root = new GameObject(body.BodyName + " test-only half-leg flight").transform;
                SceneManager.MoveGameObjectToScene(root.gameObject, scene);
                void Box(Vector3 center, Vector3 size)
                {
                    var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    box.transform.SetParent(root);
                    box.transform.position = body.LaneOrigin + center;
                    box.transform.localScale = size;
                }
                for (int k = 1; k <= course.Steps; k++)
                    Box(new Vector3(0, k * course.Rise * .5f, (k - .5f) * course.Tread),
                        new Vector3(2f * leg, k * course.Rise, course.Tread));
                Box(new Vector3(0, course.Top * .5f, course.Run + 4f * leg), new Vector3(2f * leg, course.Top, 8f * leg));
                body.RestartLoop();
            }
            UnityEngine.Physics.SyncTransforms();
            var paired = new int[3];
            var descendingPaired = new int[3];
            var descendingPlants = new int[3];
            var descentTreads = new int[3];
            var tops = new bool[3];
            var returned = new bool[3];
            var previousPlanted = new bool[3, 2];
            var worst = new float[3];
            var hipsPrevious = new Vector3[3]; var hipsVelocity = new Vector3[3]; var hipsPeak = new float[3];
            using (var batch = new UHPASurfaceQueryBatch(scene.GetPhysicsScene(), 3 * UHPATerrainProbes.MaximumProbes))
            {
                for (int frame = 0; frame < 3000; frame++)
                {
                    batch.Clear();
                    foreach (var body in bodies) { body.MoveTerrain(1f / 60); body.CollectTerrain(batch); }
                    UnityEngine.Physics.SyncTransforms();
                    batch.Schedule(); batch.Complete();
                    foreach (var body in bodies) body.FeedTerrain(batch, 1f / 60);
                    yield return null;
                    for (int i = 0; i < bodies.Length; i++)
                    {
                        var body = bodies[i]; var state = body.GaitSource.State; var output = body.GaitSource.Output;
                        var course = body.Course;
                        Vector3 hips = body.Rig[UHPA.Anatomy.BoneRole.Hips].position;
                        Vector3 velocity = (hips - hipsPrevious[i]) * 60f;
                        if (frame > 60) hipsPeak[i] = Mathf.Max(hipsPeak[i], (velocity - hipsVelocity[i]).magnitude * 60f / 9.81f);
                        hipsPrevious[i] = hips; hipsVelocity[i] = velocity;
                        bool descending = state.PreviousInput.ActualVelocity.y < 0f
                            && state.PreviousInput.Grounded != 0 && state.Mode == UHPAGaitMode.Walk
                            && state.Transition == UHPAGaitTransition.Moving;
                        if (descending)
                        {
                            Assert.That(state.LeftFoot.Planted != 0 || state.RightFoot.Planted != 0, Is.True,
                                body.name + " no planted support while descending at frame " + frame);
                            Assert.That(state.LeftFoot.LandingUnsupported == 0 || state.RightFoot.LandingUnsupported == 0,
                                Is.True, body.name + " both stair landings rejected while descending at frame " + frame);
                        }
                        int Level(float3 p) => Mathf.RoundToInt((p.y - body.LaneOrigin.y) / course.Rise);
                        tops[i] |= body.transform.position.y >= body.LaneOrigin.y + course.Top - .001f;
                        returned[i] |= tops[i] && body.transform.position.z < body.LaneOrigin.z - body.LegReach;
                        for (int side = 0; side < 2; side++)
                        {
                            var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                            var other = side == 0 ? state.RightFoot : state.LeftFoot;
                            int level = Level(foot.ContactPosition);
                            if (!previousPlanted[i, side] && foot.Planted != 0 && level > 0 && level < course.Steps
                                && level == Level(other.ContactPosition)) { paired[i]++; if (descending && other.Planted != 0) descendingPaired[i]++; }
                            if (descending && !previousPlanted[i, side] && foot.Planted != 0
                                && level > 0 && level < course.Steps)
                            {
                                descendingPlants[i]++;
                                descentTreads[i] |= 1 << level;
                            }
                            previousPlanted[i, side] = foot.Planted != 0;
                            var data = body.Character.RigData.Body;
                            var limb = side == 0 ? data.LeftLeg : data.RightLeg;
                            var target = side == 0 ? output.LeftFoot : output.RightFoot;
                            var sole = math.mul(target.Rotation, math.inverse(limb.EndRotationInRoot));
                            for (int point = 0; point < 4; point++)
                            {
                                var p = target.Position + math.mul(sole, FootClearance.SoleOffset(limb,
                                    body.GaitSettings.FootLengthHeightFraction * data.Height, point));
                                float above = p.y - body.LaneOrigin.y - course.Height(p.x - body.LaneOrigin.x, p.z - body.LaneOrigin.z);
                                worst[i] = Mathf.Min(worst[i], above);
                            }
                        }
                        Assert.That(state.ResetCount, Is.Zero, body.name);
                    }
                    if (returned.All(done => done)) break;
                }
            }
            for (int i = 0; i < bodies.Length; i++)
            {
                Debug.Log($"[HighStairShowcase] {bodies[i].BodyName}: paired {paired[i]}, descent pairs {descendingPaired[i]}, descent plants {descendingPlants[i]}, descent tread mask {descentTreads[i]}, top {tops[i]}, returned {returned[i]}, sole {worst[i] / bodies[i].LegReach:F5} L, hips {hipsPeak[i]:F2} g");
                Assert.That(hipsPeak[i], Is.LessThanOrEqualTo(35f), bodies[i].name + " high-stair hips acceleration");
                Assert.That(paired[i], Is.GreaterThanOrEqualTo(2), bodies[i].name + " no step-to landings");
                Assert.That(descendingPaired[i], Is.GreaterThanOrEqualTo(bodies[i].Course.Steps - 1), bodies[i].name + " no descending step-to pairs");
                Assert.That(descendingPlants[i], Is.GreaterThanOrEqualTo(2 * (bodies[i].Course.Steps - 1)), bodies[i].name + " too few plants on descent");
                int visited = 0;
                for (int mask = descentTreads[i]; mask != 0; mask >>= 1) visited += mask & 1;
                Assert.That(visited, Is.GreaterThanOrEqualTo(3), bodies[i].name + " did not plant on successive descending treads");
                Assert.That(tops[i] && returned[i], Is.True, bodies[i].name + " incomplete route");
                Assert.That(worst[i], Is.GreaterThanOrEqualTo(-.003f * bodies[i].LegReach), bodies[i].name + " sole penetration");
            }
        }
    }
}
#endif
