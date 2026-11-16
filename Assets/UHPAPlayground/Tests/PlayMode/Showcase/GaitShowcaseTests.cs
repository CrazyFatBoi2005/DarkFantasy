#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UHPA.Playground.Showcase;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests.Showcase
{
    public sealed class GaitShowcaseTests
    {
        private Scene temporaryScene;
        private float previousTimeScale;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previousTimeScale = Time.timeScale;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (temporaryScene.IsValid() && temporaryScene.isLoaded)
            {
                var unloading = SceneManager.UnloadSceneAsync(temporaryScene);
                if (unloading != null) yield return unloading;
            }
            temporaryScene = default;
            Time.timeScale = previousTimeScale;
        }

        [UnityTest]
        public IEnumerator TuningPanelAppliesSettingsToEveryBodyWithoutResettingTheGait()
        {
            var setup = Type.GetType("UHPA.Playground.Editor.GaitShowcaseSceneSetup, UHPA.Playground.Showcase.Editor", true);
            temporaryScene = (Scene)setup.GetMethod("BuildScene", new[] { typeof(bool) }).Invoke(null, new object[] { true });
            GaitShowcaseDirector director = null;
            foreach (var root in temporaryScene.GetRootGameObjects())
                if ((director = root.GetComponentInChildren<GaitShowcaseDirector>()) != null) break;
            director.ManualStepping = true;
            director.Initialize();
            var tuning = director.GetComponent<GaitShowcaseTuning>();
            Assert.That(tuning, Is.Not.Null, "The showcase must offer live tuning.");
            for (int frame = 0; frame < 90; frame++) director.Tick(1f / 60f);
            var phases = new float[director.Bodies.Length];
            var resets = new int[director.Bodies.Length];
            for (int i = 0; i < phases.Length; i++)
            {
                phases[i] = director.Bodies[i].GaitSource.State.Phase;
                resets[i] = director.Bodies[i].GaitSource.State.ResetCount;
            }
            float lift = tuning.Value("FootLiftFraction") * 1.5f;
            tuning.SetValue("FootLiftFraction", lift);
            Assert.That(tuning.Value("FootLiftFraction"), Is.EqualTo(lift).Within(1e-6f));
            for (int i = 0; i < phases.Length; i++)
            {
                Assert.That(director.Bodies[i].GaitSource.State.Phase, Is.EqualTo(phases[i]), director.Bodies[i].name);
                Assert.That(director.Bodies[i].GaitSource.State.ResetCount, Is.EqualTo(resets[i]), director.Bodies[i].name);
            }
            for (int frame = 0; frame < 60; frame++) director.Tick(1f / 60f);
            foreach (var body in director.Bodies)
                Assert.That(body.GaitSource.State.NonFiniteInputCount, Is.Zero, body.name);
            yield return null;
        }

        [UnityTest]
        public IEnumerator AllThirtyBodiesEvaluateFinitePosesInsideStationsForTenSeconds()
        {
            // The runtime test assembly cannot reference an Editor-only builder assembly.
            // Resolve its public entry point only in Editor PlayMode; the saved asset is never opened.
            var setup = Type.GetType("UHPA.Playground.Editor.GaitShowcaseSceneSetup, UHPA.Playground.Showcase.Editor", true);
            var build = setup.GetMethod("BuildScene", new[] { typeof(bool) });
            Assert.That(build, Is.Not.Null);
            temporaryScene = (Scene)build.Invoke(null, new object[] { true });
            Assert.That(temporaryScene.path, Is.Empty, "The test must not open or overwrite the saved showcase asset.");
            GaitShowcaseDirector director = null;
            foreach (var root in temporaryScene.GetRootGameObjects())
            {
                director = root.GetComponentInChildren<GaitShowcaseDirector>();
                if (director != null) break;
            }
            Assert.That(director, Is.Not.Null);
            director.ManualStepping = true;
            director.Initialize();
            var bodies = director.Bodies;
            Assert.That(bodies.Length, Is.EqualTo(30));
            var evaluationsBefore = new int[bodies.Length];
            var circleCenters = new Vector3[3];
            var previousRadii = new Vector3[3];
            var observedWinding = new float[3];
            for (int i = 0; i < bodies.Length; i++)
            {
                Assert.That(bodies[i].Failure, Is.Null, bodies[i].name);
                Assert.That(bodies[i].IsBound, Is.True, bodies[i].name);
                evaluationsBefore[i] = bodies[i].Character.Diagnostics.EvaluationCount;
                if (bodies[i].StationIndex == 0)
                {
                    int model = bodies[i].BodyIndex;
                    circleCenters[model] = bodies[i].transform.position - Vector3.right * (6 * bodies[i].LegReach);
                    previousRadii[model] = Vector3.right * (6 * bodies[i].LegReach);
                }
            }
            const float dt = 1f / 60;
            for (int frame = 0; frame < 600; frame++)
            {
                UnityEngine.Physics.SyncTransforms();
                director.Tick(dt);
                for (int i = 0; i < bodies.Length; i++)
                {
                    var body = bodies[i];
                    Assert.That(body.Failure, Is.Null, body.name);
                    Assert.That(body.Character.Diagnostics.NonFiniteInputCount, Is.Zero, body.name);
                    Assert.That(body.GaitSource.Output.NonFiniteInputCount, Is.Zero, body.name);
                    var relative = body.transform.position - body.StationCenter;
                    Assert.That(Mathf.Abs(relative.x), Is.LessThanOrEqualTo(body.StationExtent), body.name + " escaped X bounds");
                    Assert.That(Mathf.Abs(relative.z), Is.LessThanOrEqualTo(body.StationExtent), body.name + " escaped Z bounds");
                    if (body.StationIndex == 0)
                    {
                        int model = body.BodyIndex;
                        var radius = Vector3.ProjectOnPlane(body.transform.position - circleCenters[model], Vector3.up);
                        observedWinding[model] += Vector3.SignedAngle(previousRadii[model], radius, Vector3.up) * Mathf.Deg2Rad;
                        Assert.That(radius.magnitude, Is.EqualTo(6 * body.LegReach).Within(.015f), body.name + " actual circle radius");
                        previousRadii[model] = radius;
                    }
                }
            }
            for (int i = 0; i < bodies.Length; i++)
            {
                var body = bodies[i];
                Assert.That(body.Character.Diagnostics.EvaluationCount - evaluationsBefore[i], Is.GreaterThanOrEqualTo(600), body.name);
                if (body.StationIndex == 0)
                {
                    Assert.That(body.TravelledCircleRadians, Is.GreaterThanOrEqualTo(2 * Math.PI / 3), body.name);
                    Assert.That(Mathf.Abs(observedWinding[body.BodyIndex]), Is.GreaterThanOrEqualTo(2 * Mathf.PI / 3), body.name + " actual sampled winding");
                }
            }
            // Errors and exceptions already fail the test; informational logs (e.g. TMP font upgrade notes) are allowed.
            yield return null;
        }

        [TestCase(.35f)]
        [TestCase(.8f)]
        [TestCase(1.4f)]
        public void PathsCloseAndRemainContinuousAtEveryPhaseBoundary(float legReach)
        {
            float walk = Mathf.Sqrt(.2f * 9.81f * legReach);
            for (int station = 0; station < 9; station++)
            {
                double period = Period(station, legReach, walk);
                GaitShowcaseLoop.SamplePath(station, 0, legReach, out var initial, out var initialYaw);
                GaitShowcaseLoop.SamplePath(station, period, legReach, out var end, out var endYaw);
                Assert.That(Vector3.Distance(initial, end), Is.LessThan(.002f), "Station " + (station + 1) + " closes position");
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(initialYaw, endYaw)), Is.LessThan(.05f), "Station " + (station + 1) + " closes facing");
                var boundaries = Boundaries(station, period);
                foreach (double boundary in boundaries)
                {
                    const double epsilon = .0001;
                    double before = boundary < epsilon ? period - epsilon : boundary - epsilon;
                    GaitShowcaseLoop.SamplePath(station, before, legReach, out var a, out var yawA);
                    GaitShowcaseLoop.SamplePath(station, boundary + epsilon, legReach, out var b, out var yawB);
                    Assert.That(Vector3.Distance(a, b), Is.LessThan(.003f), "Station " + (station + 1) + " position boundary " + boundary);
                    Assert.That(Mathf.Abs(Mathf.DeltaAngle(yawA, yawB)), Is.LessThan(.05f), "Station " + (station + 1) + " facing boundary " + boundary);
                }
            }
        }

        [TestCase(0f, 1.5f, 0f)]
        [TestCase(1.49f, 1.5f, 0f)]
        [TestCase(1.5f, 1.5f, 0f)]
        [TestCase(2f, 1.5f, .5f)]
        [TestCase(2.5f, 1.5f, 1f)]
        [TestCase(3.99f, 4f, 0f)]
        [TestCase(4f, 4f, 0f)]
        [TestCase(4.5f, 4f, .5f)]
        [TestCase(5f, 4f, 1f)]
        [TestCase(100f, 4f, 1f)]
        public void LabelsFadeOnlyOutsideTheirInspectionDistance(float distance, float hideDistance, float expected)
        {
            Assert.That(GaitShowcaseDirector.ResolveLabelAlpha(distance, hideDistance, 1),
                Is.EqualTo(expected).Within(.0001f));
        }

        [Test]
        public void LabelScaleKeepsProjectedHeightStableAndClampsExtremes()
        {
            const float worldHeightPerPixel = .001f;
            const float pixels = 18;
            float near = GaitShowcaseDirector.ResolveLabelScale(5, worldHeightPerPixel, pixels, .015f, 3);
            float far = GaitShowcaseDirector.ResolveLabelScale(10, worldHeightPerPixel, pixels, .015f, 3);
            Assert.That(near / 5, Is.EqualTo(far / 10).Within(.00001f));
            Assert.That(GaitShowcaseDirector.ResolveLabelScale(0, worldHeightPerPixel, pixels, .015f, 3), Is.EqualTo(.015f));
            Assert.That(GaitShowcaseDirector.ResolveLabelScale(1000, worldHeightPerPixel, pixels, .015f, 3), Is.EqualTo(3));
            // A narrower field of view or taller viewport must reduce world size by the same factor.
            Assert.That(GaitShowcaseDirector.ResolveLabelScale(10, worldHeightPerPixel / 2, pixels, .015f, 3),
                Is.EqualTo(far / 2).Within(.00001f));
        }

        private static double Period(int station, float leg, float walk)
        {
            switch (station)
            {
                case 0: return 2 * Math.PI * (6 * leg) / walk;
                case 1: return 2 * Math.PI * (6 * leg) / (walk * 2);
                case 2: return 10;
                case 3: return 7;
                case 4: return 5 + 3 / .7f;
                case 5: return 7;
                case 6: return 24;
                case 8: return 22;
                default: return 1;
            }
        }

        private static double[] Boundaries(int station, double period)
        {
            switch (station)
            {
                case 2: return new[] { 0d, 3, 5, 8, period };
                case 3: return new[] { 0d, 1.25, 3.5, 4.75, period };
                case 4: return new[] { 0d, 3, 4, 4 + 3 / .7f, period };
                case 5: return new[] { 0d, 2.5, 3.5, 6, period };
                case 6: return new[] { 0d, 1, 2.5, 4, 6, 8, 12, 13, 14.5, 16, 18, 20, period };
                case 8: return new[] { 0d, .8, 5.2, 6, 11, 11.8, 16.2, 17, period };
                default: return new[] { 0d, period };
            }
        }
    }
}
#endif
