#if UNITY_EDITOR
using System;
using System.Collections;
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
    public sealed class ObstacleContinuityShowcaseTests
    {
        private Scene temporaryScene;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (temporaryScene.IsValid() && temporaryScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(temporaryScene);
            temporaryScene = default;
        }

        private static bool SameGeometry(in UHPAFootGaitState a, in UHPAFootGaitState b)
            => a.Planted == 0 && b.Planted == 0 && a.Obstacle.Valid != 0 && b.Obstacle.Valid != 0
                && b.SwingProgress > a.SwingProgress
                && math.all(a.Obstacle.Near == b.Obstacle.Near) && math.all(a.Obstacle.Far == b.Obstacle.Far)
                && a.Obstacle.Height == b.Obstacle.Height
                && math.all(a.LiftoffPoint == b.LiftoffPoint) && math.all(a.LandingTarget == b.LandingTarget)
                && a.ObstacleLeading == b.ObstacleLeading && a.ObstacleTrailing == b.ObstacleTrailing;

        [UnityTest]
        public IEnumerator DefaultShowcaseCrossesTheCurbWithoutResetAndReusesAcceptedCurves()
        {
            var setup = Type.GetType("UHPA.Playground.Editor.GaitShowcaseSceneSetup, UHPA.Playground.Showcase.Editor", true);
            temporaryScene = (Scene)setup.GetMethod("BuildTerrainScene", new[] { typeof(bool) })
                .Invoke(null, new object[] { true });
            GaitShowcaseDirector director = null;
            foreach (var root in temporaryScene.GetRootGameObjects())
            {
                director = root.GetComponentInChildren<GaitShowcaseDirector>();
                if (director != null) break;
            }
            Assert.That(director, Is.Not.Null);
            director.ConfigureWatcherOnly(true);
            director.ManualStepping = true;
            director.Initialize();
            Assert.That(director.Bodies.Length, Is.EqualTo(GaitShowcaseDirector.TerrainStationCount),
                "Keep every station ticking with the normal one-Watcher configuration.");
            GaitShowcaseLoop watcher = null;
            foreach (var body in director.Bodies)
            {
                Assert.That(body.BodyIndex, Is.Zero);
                Assert.That(body.Failure, Is.Null);
                if (body.StationIndex == GaitShowcaseDirector.ObstacleStation) watcher = body;
            }
            Assert.That(watcher, Is.Not.Null);
            var crossed = new bool[2];
            var previousZ = new[] { watcher.Obstacles.Start, watcher.Obstacles.Start };
            var previousFeet = new UHPAFootGaitState[2];
            var previousRevisions = new int[2];
            bool havePrevious = false, observedCurb = false;
            int sameGeometryFrames = 0, reusedGeometryFrames = 0;
            float lowest = 0f;
            for (int frame = 0; frame < 240; frame++)
            {
                director.Tick(1f / 60f);
                yield return null;
                var state = watcher.GaitSource.State;
                Assert.That(state.ResetCount, Is.Zero, $"curb frame {frame}");
                Assert.That(state.NonFiniteInputCount, Is.Zero, $"curb frame {frame}");
                var data = watcher.Character.RigData.Body;
                for (int side = 0; side < 2; side++)
                {
                    var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                    float centre = watcher.Obstacles.LowCenter(0);
                    float near = centre - watcher.Obstacles.LowDepth(0) * .5f;
                    float far = centre + watcher.Obstacles.LowDepth(0) * .5f;
                    if (foot.Obstacle.Valid != 0
                        && foot.Obstacle.Near.z - watcher.LaneOrigin.z <= far
                        && foot.Obstacle.Far.z - watcher.LaneOrigin.z >= near)
                        observedCurb = true;
                    var ankle = watcher.Rig[side == 0 ? BoneRole.LeftFoot : BoneRole.RightFoot];
                    float z = ankle.position.z - watcher.LaneOrigin.z;
                    if (previousZ[side] < centre && z >= centre) crossed[side] = true;
                    previousZ[side] = z;
                    if (foot.Planted != 0)
                        Assert.That(Mathf.Abs(foot.ContactPosition.y - watcher.LaneOrigin.y),
                            Is.LessThanOrEqualTo(.003f * watcher.LegReach), "Keep the established planted-floor guard.");
                    if (havePrevious && SameGeometry(previousFeet[side], foot))
                    {
                        sameGeometryFrames++;
                        if ((side == 0 ? state.LeftObstacleCurve.Revision : state.RightObstacleCurve.Revision) == previousRevisions[side])
                            reusedGeometryFrames++;
                    }
                    previousFeet[side] = foot;
                    previousRevisions[side] = side == 0 ? state.LeftObstacleCurve.Revision : state.RightObstacleCurve.Revision;
                    var leg = side == 0 ? data.LeftLeg : data.RightLeg;
                    quaternion sole = math.mul((quaternion)ankle.rotation, math.inverse(leg.EndRotationInRoot));
                    for (int point = 0; point < 4; point++)
                    {
                        float3 world = (float3)ankle.position + math.mul(sole,
                            FootClearance.SoleOffset(leg, watcher.Settings.FootLengthHeightFraction * data.Height, point));
                        var origin = new Vector3(world.x, watcher.LaneOrigin.y + 2f * watcher.BodyHeight, world.z);
                        if (temporaryScene.GetPhysicsScene().Raycast(origin, Vector3.down, out var hit,
                            4f * watcher.BodyHeight, ~0, QueryTriggerInteraction.Ignore))
                            lowest = Mathf.Min(lowest, world.y - hit.point.y);
                    }
                }
                havePrevious = true;
            }
            Assert.That(observedCurb, Is.True, "Batched perception must actually observe the curb.");
            Assert.That(crossed, Is.All.True, "Both evaluated feet must cross the curb.");
            Assert.That(lowest, Is.GreaterThanOrEqualTo(-.003f * watcher.LegReach),
                "Keep the existing evaluated whole-sole clearance requirement.");
            Assert.That(sameGeometryFrames, Is.GreaterThan(0));
            Assert.That(reusedGeometryFrames, Is.GreaterThan(0),
                "Advancing an accepted swing must reuse its geometry on consecutive host frames.");
            Debug.Log($"[ObstacleContinuity] observed curb; crossed both feet; lowest {lowest / watcher.LegReach:F6} L; curve reused {reusedGeometryFrames}/{sameGeometryFrames} invariant frame pairs.");
        }
    }
}
#endif
