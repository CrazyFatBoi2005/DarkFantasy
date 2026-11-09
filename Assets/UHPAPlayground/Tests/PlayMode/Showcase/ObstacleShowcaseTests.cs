#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Gait;
using UHPA.Playground.Showcase;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests.Showcase
{
    public sealed class ObstacleShowcaseTests
    {
        private Scene temporaryScene;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (temporaryScene.IsValid() && temporaryScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(temporaryScene);
            temporaryScene = default;
        }

        private static float ActualAnkleDorsiflexion(GaitShowcaseLoop body, bool left)
        {
            var leg = left ? body.Character.RigData.Body.LeftLeg : body.Character.RigData.Body.RightLeg;
            var ankle = body.Rig[left ? BoneRole.LeftFoot : BoneRole.RightFoot];
            var knee = body.Rig[left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg];
            float3 shin = math.mul(math.inverse((quaternion)ankle.rotation),
                math.normalizesafe((float3)(knee.position - ankle.position)));
            float3 bindShin = math.mul(math.inverse(leg.EndRotationInRoot), new float3(0f, 1f, 0f));
            float3 lateral = math.mul(math.inverse(leg.EndRotationInRoot), new float3(1f, 0f, 0f));
            float3 from = math.normalizesafe(bindShin - lateral * math.dot(bindShin, lateral));
            float3 to = math.normalizesafe(shin - lateral * math.dot(shin, lateral));
            return math.degrees(math.atan2(math.dot(math.cross(from, to), lateral), math.dot(from, to)));
        }

        [UnityTest]
        public IEnumerator ThreeBodiesCrossLowObstaclesAndStopAtBothHighEnds()
        {
            var setup = Type.GetType("UHPA.Playground.Editor.GaitShowcaseSceneSetup, UHPA.Playground.Showcase.Editor", true);
            temporaryScene = (Scene)setup.GetMethod("BuildTerrainScene", new[] { typeof(bool) }).Invoke(null, new object[] { true });
            GaitShowcaseDirector director = null;
            foreach (var root in temporaryScene.GetRootGameObjects())
            {
                director = root.GetComponentInChildren<GaitShowcaseDirector>();
                if (director != null) break;
            }
            Assert.That(director, Is.Not.Null);
            director.ConfigureWatcherOnly(false);
            director.ManualStepping = true;
            director.Initialize();
            var bodies = new List<GaitShowcaseLoop>();
            foreach (var body in director.Bodies)
                if (body.StationIndex == GaitShowcaseDirector.ObstacleStation) bodies.Add(body);
            Assert.That(bodies.Count, Is.EqualTo(3));
            var lowest = new float[3];
            var ankleMin = new[] { float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity };
            var ankleMax = new[] { float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity };
            var ankleMinWhere = new string[3]; var ankleMaxWhere = new string[3];
            var kneeTurn = new float[3]; var kneeTurnWhere = new string[3];
            var previousBend = new Vector3[3, 2];
            var crossed = new bool[3, 3, 2, ObstacleCourse.LowCount];
            var previousZ = new float[3, 2];
            for (int i = 0; i < bodies.Count; i++)
            {
                Assert.That(bodies[i].Failure, Is.Null);
                Assert.That(bodies[i].IsObstacle, Is.True);
                Assert.That(director.StationSpacing * .5f,
                    Is.GreaterThan(bodies[i].Obstacles.HighFront + bodies[i].Obstacles.BlockingDepth),
                    bodies[i].name + " obstacle course extends outside its floor");
                for (int side = 0; side < 2; side++) previousZ[i, side] = bodies[i].Obstacles.Start;
            }
            bool completed = false;
            const float dt = 1f / 60f;
            for (int frame = 0; frame < 12000; frame++)
            {
                director.Tick(dt);
                yield return null; // Renderers and evaluated bone transforms must follow each graph tick.
                completed = true;
                for (int i = 0; i < bodies.Count; i++)
                {
                    var body = bodies[i]; var state = body.GaitSource.State; var data = body.Character.RigData.Body;
                    Assert.That(state.ResetCount, Is.Zero, body.name + " gait reset");
                    Assert.That(state.NonFiniteInputCount, Is.Zero, body.name + " nonfinite pose");
                    float rootZ = body.transform.position.z - body.LaneOrigin.z;
                    Assert.That(rootZ, Is.LessThan(body.Obstacles.HighFront), body.name + " passed through high box");
                    Assert.That(rootZ, Is.GreaterThan(body.Obstacles.WallFront), body.name + " passed through wall");
                    for (int side = 0; side < 2; side++)
                    {
                        var footState = side == 0 ? state.LeftFoot : state.RightFoot;
                        if (footState.Planted != 0)
                            Assert.That(Mathf.Abs(footState.ContactPosition.y - body.LaneOrigin.y), Is.LessThanOrEqualTo(.003f * body.LegReach),
                                $"{body.name} frame {frame} foot {side} planted on an obstacle top");
                        var leg = side == 0 ? data.LeftLeg : data.RightLeg;
                        var bone = body.Rig[side == 0 ? BoneRole.LeftFoot : BoneRole.RightFoot];
                        float ankle = ActualAnkleDorsiflexion(body, side == 0);
                        string where = $"frame {frame}, pass {body.ObstaclePass}, {(side == 0 ? "left" : "right")}";
                        if (ankle < ankleMin[i]) { ankleMin[i] = ankle; ankleMinWhere[i] = where; }
                        if (ankle > ankleMax[i]) { ankleMax[i] = ankle; ankleMaxWhere[i] = where; }
                        // Reuse the established evaluated-knee guard. Nearly straight knees have no
                        // stable bend direction and are excluded by the shared helper (under 15 deg).
                        Vector3 bend = MantleShowcaseTests.KneeBendDirection(body.Rig, side == 0);
                        if (bend != Vector3.zero && previousBend[i, side] != Vector3.zero)
                        {
                            float turn = Vector3.Angle(previousBend[i, side], bend);
                            if (turn > kneeTurn[i]) { kneeTurn[i] = turn; kneeTurnWhere[i] = where; }
                        }
                        previousBend[i, side] = bend;
                        float z = bone.position.z - body.LaneOrigin.z;
                        int mode = body.ObstacleTravelMode;
                        for (int k = 0; k < ObstacleCourse.LowCount; k++)
                        {
                            float centre = body.Obstacles.LowCenter(k);
                            if ((previousZ[i, side] - centre) * (z - centre) <= 0f
                                && Mathf.Abs(z - previousZ[i, side]) > 1e-5f)
                                crossed[i, mode, side, k] = true;
                        }
                        previousZ[i, side] = z;
                        quaternion sole = math.mul((quaternion)bone.rotation, math.inverse(leg.EndRotationInRoot));
                        for (int point = 0; point < 4; point++)
                        {
                            float3 world = (float3)bone.position + math.mul(sole,
                                FootClearance.SoleOffset(leg, body.Settings.FootLengthHeightFraction * data.Height, point));
                            // Independent physics read in a test, never in the runtime controller.
                            Vector3 origin = new Vector3(world.x, body.LaneOrigin.y + 2f * body.BodyHeight, world.z);
                            if (temporaryScene.GetPhysicsScene().Raycast(origin, Vector3.down, out var hit,
                                4f * body.BodyHeight, ~0, QueryTriggerInteraction.Ignore))
                                lowest[i] = Mathf.Min(lowest[i], world.y - hit.point.y);
                        }
                    }
                    completed &= body.ObstacleStops >= 3;
                }
                if (completed) break;
            }
            for (int i = 0; i < bodies.Count; i++)
                Debug.Log($"[ObstacleShowcase] {bodies[i].name}: stops {bodies[i].ObstacleStops}, pass {bodies[i].ObstaclePass}, lowest evaluated sole {lowest[i] / bodies[i].LegReach:F5} L, actual ankle [{ankleMin[i]:F2}, {ankleMax[i]:F2}] deg ({ankleMinWhere[i]}; {ankleMaxWhere[i]}), knee direction turn {kneeTurn[i]:F2} deg ({kneeTurnWhere[i]})");
            Assert.That(completed, Is.True, "All bodies must finish walk, slow walk and run passes including three sensed stopping steps.");
            for (int i = 0; i < bodies.Count; i++)
            {
                var body = bodies[i];
                Assert.That(ankleMax[i], Is.LessThanOrEqualTo(body.Settings.AnkleDorsiflexionDegrees + 6f),
                    $"{body.name} actual ankle dorsiflexion {ankleMax[i]:F2} deg ({ankleMaxWhere[i]})");
                Assert.That(ankleMin[i], Is.GreaterThanOrEqualTo(-50f),
                    $"{body.name} actual ankle plantarflexion {ankleMin[i]:F2} deg ({ankleMinWhere[i]})");
                Assert.That(kneeTurn[i], Is.LessThan(30f),
                    $"{body.name} evaluated knee bend direction flips {kneeTurn[i]:F2} deg ({kneeTurnWhere[i]})");
                Assert.That(body.LastObstacleBlock.Blocked, Is.Not.Zero);
                Assert.That(body.LastObstacleBlock.Reason, Is.EqualTo(UHPATerrainBlockedReason.ObstacleTooHigh));
                Assert.That(lowest[i], Is.GreaterThanOrEqualTo(-.003f * body.LegReach), body.name + " evaluated sole penetrated obstacle");
                for (int mode = 0; mode < 3; mode++)
                    for (int side = 0; side < 2; side++)
                        for (int k = 0; k < ObstacleCourse.LowCount; k++)
                            Assert.That(crossed[i, mode, side, k], Is.True, $"{body.name} mode {mode} foot {side} never crossed low obstacle {k}");
            }
        }
    }
}
#endif
