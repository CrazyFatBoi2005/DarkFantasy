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
    public sealed class UnevenTerrainShowcaseTests
    {
        private Scene temporaryScene;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (temporaryScene.IsValid() && temporaryScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(temporaryScene);
            temporaryScene = default;
        }

        private GaitShowcaseDirector Build()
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
            return director;
        }

        private sealed class Metrics
        {
            public GaitShowcaseLoop Body;
            public float Lowest, Farthest, Shift, GapExtension, FootPeak;
            public float3 LeftPrevious, RightPrevious, LeftVelocity, RightVelocity;
            public int Resets, NonFinite, Steps;
            public bool Blocked, Returned;
        }

        [UnityTest]
        public IEnumerator WatcherMannequinAndSlowWatcherNegotiateRocksGapsAndLanding()
        {
            var director = Build();
            var metrics = new List<Metrics>();
            foreach (var body in director.Bodies)
                if (body.StationIndex == GaitShowcaseDirector.UnevenStation
                    || body.StationIndex == GaitShowcaseDirector.GapsStation
                    || body.StationIndex == GaitShowcaseDirector.LandingStairsStation)
                {
                    Assert.That(body.IsBound, Is.True, body.name + ": " + body.Failure);
                    metrics.Add(new Metrics { Body = body });
                }
            Assert.That(metrics.Count, Is.EqualTo(9));
            const float dt = 1f / 60f;
            for (int frame = 0; frame < 1800; frame++)
            {
                director.Tick(dt);
                yield return null;
                foreach (var metric in metrics)
                {
                    var body = metric.Body;
                    var state = body.GaitSource.State;
                    SampleContinuity(metric, frame, dt);
                    float z = body.transform.position.z - body.LaneOrigin.z;
                    metric.Farthest = Mathf.Max(metric.Farthest, z);
                    metric.Returned |= metric.Farthest >= body.Course.Run && z < body.Course.Run;
                    metric.Resets = state.ResetCount;
                    metric.NonFinite = state.NonFiniteInputCount;
                    metric.Steps = state.LeftFoot.StepCount + state.RightFoot.StepCount;
                    metric.Blocked |= state.TerrainFeedback.Blocked != 0;
                    for (int side = 0; side < 2; side++)
                    {
                        var sample = side == 0 ? state.PreviousInput.LeftFoothold : state.PreviousInput.RightFoothold;
                        var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                        if (sample.HasSample == 0 || sample.Supported == 0 || sample.Adjusted == 0
                            || foot.MeasuredLanding == 0 || foot.TerrainRejected != 0
                            || math.distance(foot.LandingTarget.xz, sample.Point.xz) > .005f * body.LegReach) continue;
                        metric.Shift = Mathf.Max(metric.Shift, math.distance(sample.Point.xz, sample.SampleTarget.xz) / body.LegReach);
                        float start = sample.SampleTarget.z - body.LaneOrigin.z;
                        var limb = side == 0 ? body.Character.RigData.Body.LeftLeg : body.Character.RigData.Body.RightLeg;
                        float halfFoot = GaitMath.FootHalfLength(limb, body.GaitSettings, body.Character.RigData.Body);
                        if (body.Course.IsGaps && start >= body.Course.SmallGapStart - halfFoot && start <= body.Course.SmallGapEnd + halfFoot
                            && sample.Point.z - body.LaneOrigin.z > body.Course.SmallGapEnd)
                            metric.GapExtension = Mathf.Max(metric.GapExtension, (sample.Point.z - sample.SampleTarget.z) / body.LegReach);
                    }
                    if (frame < 2) continue;
                    metric.Lowest = Mathf.Min(metric.Lowest, MinimumClearance(body));
                }
            }
            foreach (var metric in metrics)
                Debug.Log($"[UnevenTerrainShowcase] {metric.Body.name}: lowest evaluated sole {metric.Lowest:F5} L, farthest {metric.Farthest / metric.Body.LegReach:F2} L, steps {metric.Steps}, resets {metric.Resets}, blocked {metric.Blocked}, controller stop {metric.Body.GapControllerStopped}, accepted XZ shift {metric.Shift:F3} L, gap extension {metric.GapExtension:F3} L, foot acceleration {metric.FootPeak:F1} g");
            Assert.That(metrics.Exists(m => m.Body.Course.IsGaps && m.Body.BodyIndex != 1 && m.GapExtension > .005f), Is.True,
                "A Watcher must demonstrate a supported step extended beyond its original target across the short gap.");
            foreach (var metric in metrics)
            {
                var body = metric.Body;
                Assert.That(metric.NonFinite, Is.Zero, body.name);
                Assert.That(metric.Resets, Is.Zero, body.name);
                Assert.That(metric.Steps, Is.GreaterThan(5), body.name);
                if (body.Course.IsUneven && body.BodyIndex == 0)
                    Assert.That(metric.Shift, Is.GreaterThan(.005f), body.name + " actually chose an alternate foothold");
                Assert.That(metric.Lowest, Is.GreaterThanOrEqualTo(-.003f), body.name + " evaluated sole penetration");
                Assert.That(metric.FootPeak, Is.LessThanOrEqualTo(150f), body.name + " uses the existing terrain continuity budget");
                if (body.Course.IsGaps)
                {
                    Assert.That(metric.Farthest, Is.GreaterThan(body.Course.SmallGapEnd), body.name + " crossed the short gap");
                    Assert.That(metric.Farthest, Is.GreaterThan(body.Course.LedgeEnd), body.name + " traversed the ledge before braking");
                    Assert.That(metric.Farthest, Is.LessThan(body.Course.WideGapStart), body.name + " stayed on stopping bank");
                    Assert.That(metric.Blocked, Is.True, body.name + " reported unsupported wide gap");
                    Assert.That(body.GapControllerStopped, Is.True, body.name + " controller consumed blockage");
                }
                else
                {
                    Assert.That(metric.Farthest, Is.GreaterThan(body.Course.Run), body.name + " completed both terrain sections");
                    Assert.That(metric.Returned, Is.True, body.name + " returned across the course");
                }
            }
        }

        private static void SampleContinuity(Metrics metric, int frame, float dt)
        {
            var state = metric.Body.GaitSource.State;
            var output = metric.Body.GaitSource.Output;
            bool stopping = state.Transition == UHPAGaitTransition.Stopping || state.Transition == UHPAGaitTransition.Settling;
            for (int side = 0; side < 2; side++)
            {
                float3 position = side == 0 ? output.LeftFoot.Position : output.RightFoot.Position;
                float3 previous = side == 0 ? metric.LeftPrevious : metric.RightPrevious;
                float3 previousVelocity = side == 0 ? metric.LeftVelocity : metric.RightVelocity;
                float3 velocity = (position - previous) / dt;
                if (frame > 60 && !stopping)
                    metric.FootPeak = Mathf.Max(metric.FootPeak,
                        math.length(velocity - previousVelocity) / dt / metric.Body.GaitSettings.Gravity);
                if (side == 0) { metric.LeftPrevious = position; metric.LeftVelocity = velocity; }
                else { metric.RightPrevious = position; metric.RightVelocity = velocity; }
            }
        }

        private float MinimumClearance(GaitShowcaseLoop body)
        {
            float minimum = 0f;
            var data = body.Character.RigData.Body;
            for (int side = 0; side < 2; side++)
            {
                var limb = side == 0 ? data.LeftLeg : data.RightLeg;
                var ankle = body.Rig[side == 0 ? BoneRole.LeftFoot : BoneRole.RightFoot];
                quaternion sole = math.mul((quaternion)ankle.rotation, math.inverse(limb.EndRotationInRoot));
                for (int point = 0; point < 4; point++)
                {
                    Vector3 world = (float3)ankle.position + math.mul(sole,
                        FootClearance.SoleOffset(limb, body.GaitSettings.FootLengthHeightFraction * data.Height, point));
                    if (temporaryScene.GetPhysicsScene().Raycast(world + Vector3.up * (3f * body.BodyHeight),
                        Vector3.down, out var hit, 6f * body.BodyHeight, ~0, QueryTriggerInteraction.Ignore))
                        minimum = Mathf.Min(minimum, (world.y - hit.point.y) / body.LegReach);
                }
            }
            return minimum;
        }

        [UnityTest]
        public IEnumerator FootholdPerceptionPreservesEvaluatedSidewaysStairSupport()
        {
            var director = Build();
            GaitShowcaseLoop mannequin = null;
            foreach (var body in director.Bodies)
                if (body.StationIndex == 7 && body.BodyIndex == 1) mannequin = body;
            Assert.That(mannequin, Is.Not.Null);
            float lowest = 0f;
            for (int frame = 0; frame < 1500; frame++)
            {
                director.Tick(1f / 60f);
                yield return null;
                if (frame > 1) lowest = Mathf.Min(lowest, MinimumClearance(mannequin));
            }
            Debug.Log($"[UnevenLegacySupport] sideways stair mannequin: lowest evaluated sole {lowest:F5} L");
            Assert.That(lowest, Is.GreaterThanOrEqualTo(-.003f), "An expiring stair grid must not move the foot across a riser at stale height.");
            Assert.That(mannequin.GaitSource.State.ResetCount, Is.Zero);
            Assert.That(mannequin.GaitSource.State.NonFiniteInputCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator WatcherAndMannequinCanRunAcrossTheUnevenLane()
        {
            var director = Build();
            var runners = new List<GaitShowcaseLoop>();
            foreach (var body in director.Bodies)
                if (body.StationIndex == GaitShowcaseDirector.UnevenStation && body.BodyIndex != 2)
                {
                    body.RunUneven = true;
                    body.RestartLoop();
                    runners.Add(body);
                }
            bool watcherRun = false, mannequinRun = false;
            var continuity = new Metrics[runners.Count];
            for (int index = 0; index < runners.Count; index++) continuity[index] = new Metrics { Body = runners[index] };
            var farthest = new float[runners.Count];
            var lowest = new float[runners.Count];
            for (int frame = 0; frame < 720; frame++)
            {
                director.Tick(1f / 60f);
                yield return null;
                for (int index = 0; index < runners.Count; index++)
                {
                    var body = runners[index];
                    SampleContinuity(continuity[index], frame, 1f / 60f);
                    farthest[index] = Mathf.Max(farthest[index], body.transform.position.z - body.LaneOrigin.z);
                    lowest[index] = Mathf.Min(lowest[index], MinimumClearance(body));
                    bool running = body.GaitSource.State.Mode == UHPAGaitMode.Run;
                    if (body.BodyIndex == 0) watcherRun |= running; else mannequinRun |= running;
                    Assert.That(body.GaitSource.State.ResetCount, Is.Zero, body.name);
                    Assert.That(body.GaitSource.State.NonFiniteInputCount, Is.Zero, body.name);
                }
            }
            Assert.That(watcherRun, Is.True);
            Assert.That(mannequinRun, Is.True);
            for (int index = 0; index < runners.Count; index++)
            {
                Debug.Log($"[UnevenTerrainRun] {runners[index].name}: lowest {lowest[index]:F5} L, foot acceleration {continuity[index].FootPeak:F1} g");
                Assert.That(farthest[index], Is.GreaterThan(runners[index].Course.Run), runners[index].name);
                Assert.That(lowest[index], Is.GreaterThanOrEqualTo(-.003f), runners[index].name + " running sole penetration");
                Assert.That(continuity[index].FootPeak, Is.LessThanOrEqualTo(150f), runners[index].name + " running continuity");
            }
        }
    }
}
#endif
