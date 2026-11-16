#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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
    public sealed class DownhillShowcaseTests
    {
        private Scene temporaryScene;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (temporaryScene.IsValid() && temporaryScene.isLoaded)
            {
                var unloading = SceneManager.UnloadSceneAsync(temporaryScene);
                if (unloading != null) yield return unloading;
            }
            temporaryScene = default;
        }

        private GaitShowcaseDirector Build()
        {
            var setup = Type.GetType("UHPA.Playground.Editor.GaitShowcaseSceneSetup, UHPA.Playground.Showcase.Editor", true);
            temporaryScene = (Scene)setup.GetMethod("BuildTerrainScene", new[] { typeof(bool) }).Invoke(null, new object[] { true });
            Assert.That(temporaryScene.path, Is.Empty);
            foreach (var root in temporaryScene.GetRootGameObjects())
            {
                var director = root.GetComponentInChildren<GaitShowcaseDirector>();
                if (director == null) continue;
                director.ConfigureWatcherOnly(false);
                director.ManualStepping = true;
                director.Initialize();
                return director;
            }
            Assert.Fail("Missing terrain showcase director");
            return null;
        }

        [UnityTest]
        public IEnumerator RunningRequestsWalkDownTwentyAndThirtyDegreeStationsForEveryBody()
        {
            var director = Build();
            var bodies = new List<GaitShowcaseLoop>();
            foreach (var body in director.Bodies)
                if (body.StationIndex == 1 || body.StationIndex == 2) bodies.Add(body);
            Assert.That(bodies.Count, Is.EqualTo(6), "20/30 degree stations, Watcher, mannequin and slow Watcher");
            foreach (var body in bodies)
            {
                var settings = body.GaitSettings;
                // Exercise a real running root above entry by the profile's own hysteresis width.
                float froude = 2f * settings.RunEnterFroude - settings.RunExitFroude;
                body.ConfigureTerrain(body.Course, math.sqrt(froude / .2f));
                body.RestartLoop();
            }
            var states = new UHPAGaitState[bodies.Count];
            var uphillFrames = new int[bodies.Count];
            var downhillFrames = new int[bodies.Count];
            var downhillStreak = new int[bodies.Count];
            using var batch = new UHPASurfaceQueryBatch(temporaryScene.GetPhysicsScene(), bodies.Count * UHPATerrainProbes.MaximumProbes);
            const float dt = 1f / 60f;
            for (int frame = 0; frame < 1500; frame++)
            {
                foreach (var body in bodies) body.MoveTerrain(dt);
                UnityEngine.Physics.SyncTransforms();
                batch.Clear();
                foreach (var body in bodies) body.CollectTerrain(batch);
                batch.Schedule(); batch.Complete();
                for (int i = 0; i < bodies.Count; i++)
                {
                    var body = bodies[i];
                    Assert.That(body.Failure, Is.Null, body.name);
                    body.FeedTerrain(batch, dt);
                    // Replay the actual host's batched samples and captured profile through a persistent
                    // independent scheduler. Only the run request differs; no new surface queries or host
                    // hooks are introduced, and the live actor is not evaluated twice per frame.
                    var input = body.GaitSource.State.PreviousInput;
                    input.Running = 1;
                    var settings = body.GaitSettings;
                    GaitCycle.Step(ref states[i], body.Character.RigData.Body, settings, input, out var output);
                    Assert.That(states[i].ResetCount, Is.Zero, body.name + " replay reset");
                    Assert.That(output.NonFiniteInputCount, Is.Zero, body.name + " non-finite replay");
                    float moving = math.length(input.ActualVelocity.xz);
                    float grade = DownhillGait.GradeDegrees(input.ActualVelocity, input.GroundNormal);
                    bool translating = moving > .01f * body.LegReach && math.length(states[i].SmoothedVelocity)
                        > 2f * settings.IdleSpeedFraction * math.sqrt(settings.Gravity * body.LegReach);
                    bool downhill = translating && grade < -settings.DownhillRunLimitDegrees;
                    downhillStreak[i] = downhill ? downhillStreak[i] + 1 : 0;
                    if (downhill)
                    {
                        downhillFrames[i]++;
                        Assert.That(output.Mode, Is.EqualTo(UHPAGaitMode.Walk), body.name + " downhill run request");
                        Assert.That(body.GaitSource.Output.Mode, Is.EqualTo(UHPAGaitMode.Walk), body.name + " live downhill gait");
                        Assert.That(states[i].DownhillRunLimited, Is.EqualTo(1), body.name + " missing downhill latch");
                        // Duty approaches walking continuously: permit the transition, then require the
                        // double-support gait rather than merely a changed mode label.
                        if (downhillStreak[i] > 60)
                            Assert.That(states[i].DutyFactor, Is.GreaterThanOrEqualTo(.5f), body.name + " still running duty downhill");
                    }
                    else if (translating && grade > settings.DownhillRunLimitDegrees)
                    {
                        uphillFrames[i]++;
                        Assert.That(output.Mode, Is.EqualTo(UHPAGaitMode.Run), body.name + " uphill run request rejected");
                        if (body.GaitSource.State.Froude > settings.RunEnterFroude)
                            Assert.That(body.GaitSource.Output.Mode, Is.EqualTo(UHPAGaitMode.Run), body.name + " live uphill gait");
                        Assert.That(states[i].DownhillRunLimited, Is.Zero, body.name + " downhill latch survived uphill reversal");
                    }
                }
                yield return null;
            }
            for (int i = 0; i < bodies.Count; i++)
            {
                Assert.That(uphillFrames[i], Is.GreaterThan(60), bodies[i].name + " missing uphill coverage");
                Assert.That(downhillFrames[i], Is.GreaterThan(60), bodies[i].name + " missing downhill coverage");
            }
        }
    }
}
#endif
