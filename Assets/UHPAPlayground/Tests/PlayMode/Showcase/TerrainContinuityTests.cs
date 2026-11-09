#if UNITY_EDITOR
using System;
using System.Collections;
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
    /// <summary>Actual station-8 mannequin: a steady host must not produce alternating long and tiny swings.</summary>
    public sealed class TerrainContinuityTests
    {
        private Scene temporaryScene;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (temporaryScene.IsValid() && temporaryScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(temporaryScene);
            temporaryScene = default;
        }

        [UnityTest]
        public IEnumerator SidewaysMannequinKeepsItsOneTreadCadence()
        {
            var setup = Type.GetType("UHPA.Playground.Editor.GaitShowcaseSceneSetup, UHPA.Playground.Showcase.Editor", true);
            temporaryScene = (Scene)setup.GetMethod("BuildTerrainScene", new[] { typeof(bool) })
                .Invoke(null, new object[] { true });
            GaitShowcaseDirector director = null;
            foreach (var root in temporaryScene.GetRootGameObjects())
                if ((director = root.GetComponentInChildren<GaitShowcaseDirector>()) != null) break;
            Assert.That(director, Is.Not.Null);
            director.ConfigureWatcherOnly(false);
            director.ManualStepping = true;
            director.Initialize();
            GaitShowcaseLoop body = null;
            foreach (var candidate in director.Bodies)
                if (candidate.StationIndex == 7 && candidate.BodyIndex == 1) body = candidate;
            Assert.That(body, Is.Not.Null);
            Assert.That(body.Failure, Is.Null);
            using var batch = new UHPASurfaceQueryBatch(temporaryScene.GetPhysicsScene(), UHPATerrainProbes.MaximumProbes);
            const float dt = 1f / 60f;
            var wasPlanted = new[] { true, true };
            var swingFrames = new int[2];
            var expectedSwing = new float[2];
            var tracked = new bool[2];
            int swings = 0;
            float shortestRatio = float.PositiveInfinity, maxCadenceRatio = 0f;
            for (int frame = 0; frame < 1500; frame++)
            {
                body.MoveTerrain(dt);
                UnityEngine.Physics.SyncTransforms();
                batch.Clear(); body.CollectTerrain(batch); batch.Schedule(); batch.Complete(); body.FeedTerrain(batch, dt);
                var state = body.GaitSource.State;
                Assert.That(state.ResetCount, Is.Zero, body.name + " gait reset");
                Assert.That(state.NonFiniteInputCount, Is.Zero, body.name + " nonfinite input");
                float horizontal = math.length(state.SmoothedVelocity.xz);
                float z = body.transform.position.z - body.LaneOrigin.z;
                bool middle = z > body.Course.Tread && z < body.Course.Run - body.Course.Tread
                    && state.StairTread > 0f && horizontal > 0f;
                // Sideways step-to advances one horizontal tread per whole cycle. The existing
                // catch-up rule permits at most doubling cadence; use the real collider course,
                // rather than a frequency constant or the estimator's possibly short tread.
                float nominalFrequency = horizontal / body.Course.Tread;
                if (middle)
                {
                    float ratio = state.Frequency / nominalFrequency;
                    maxCadenceRatio = Mathf.Max(maxCadenceRatio, ratio);
                    Assert.That(ratio, Is.LessThanOrEqualTo(2f),
                        body.name + " exceeds the one-tread catch-up budget at frame " + frame);
                }
                for (int side = 0; side < 2; side++)
                {
                    var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                    bool planted = foot.Planted != 0;
                    if (!planted && wasPlanted[side])
                    {
                        swingFrames[side] = 0;
                        tracked[side] = middle;
                        expectedSwing[side] = (1f - state.DutyFactor) / Mathf.Max(nominalFrequency, .001f);
                    }
                    if (!planted) swingFrames[side]++;
                    if (planted && !wasPlanted[side] && tracked[side] && middle)
                    {
                        // The same twofold catch-up budget applies to swing duration. At 60 Hz
                        // liftoff and touchdown can each be observed one sample late.
                        float duration = swingFrames[side] * dt;
                        shortestRatio = Mathf.Min(shortestRatio, duration / expectedSwing[side]);
                        Assert.That(duration + 2f * dt, Is.GreaterThanOrEqualTo(.5f * expectedSwing[side]),
                            body.name + " tiny recurrent swing at frame " + frame + " side " + side
                            + " duration " + duration + " expected " + expectedSwing[side]);
                        swings++;
                    }
                    wasPlanted[side] = planted;
                }
            }
            Assert.That(swings, Is.GreaterThan(0), "No established-flight swing was checked");
            Debug.Log($"[TerrainContinuity] {swings} swings; minimum duration/nominal {shortestRatio:F3}; max cadence/nominal {maxCadenceRatio:F3}");
            yield return null;
        }
    }
}
#endif
