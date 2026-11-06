#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UHPA.Playground.Performance;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests.Performance
{
    public sealed class PerformanceBenchSmokeTests
    {
        private Scene scene;
        private float previousCaptureDelta;
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previousCaptureDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60;
            yield return null;
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = previousCaptureDelta;
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }
        [UnityTest]
        public IEnumerator NewPipelineEvaluatesNineBodiesFor120Frames() => Run(PerformancePipeline.New);
        [UnityTest]
        public IEnumerator LegacyEvaluatesNineBodiesFor120Frames() => Run(PerformancePipeline.Legacy);
        private IEnumerator Run(PerformancePipeline pipeline)
        {
            var builder = Type.GetType("UHPA.Playground.Editor.PerformanceBench, UHPA.Playground.Performance.Editor", true);
            scene = (Scene)builder.GetMethod("BuildScene").Invoke(null, new object[] { true, 9 });
            Assert.That(scene.path, Is.Empty);
            PerformanceBenchDirector director = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                director = root.GetComponent<PerformanceBenchDirector>();
                if (director != null) break;
            }
            Assert.That(director, Is.Not.Null);
            director.SelectPipeline(pipeline);
            director.SelectSpeedMode(PerformanceSpeedMode.Comparison);
            director.Initialize();
            Assert.That(director.Bodies.Length, Is.EqualTo(9));
            var before = new int[9];
            for (int i = 0; i < before.Length; i++) before[i] = director.Bodies[i].EvaluationCount;
            // Real frames exercise the automatic Animator graph rather than manually moving work onto main.
            for (int frame = 0; frame < 120; frame++) yield return null;
            director.VerifyEvaluation();
            for (int i = 0; i < before.Length; i++)
            {
                var body = director.Bodies[i];
                Assert.That(body.EvaluationCount - before[i], Is.GreaterThanOrEqualTo(120), body.name);
                Assert.That(body.StepsEvaluated, Is.GreaterThanOrEqualTo(120), body.name);
                Assert.That(float.IsNaN(body.transform.position.sqrMagnitude) || float.IsInfinity(body.transform.position.sqrMagnitude), Is.False, body.name);
            }
            LogAssert.NoUnexpectedReceived();
        }
        [TestCase("UnityEditor.Search.SearchDatabase.EnumerateAll()\nUnityEditor.Search.SearchInit.IndexationOnStartup()", false)]
        [TestCase("UHPA.Playground.Performance.PerformanceBenchBody.Feed()", true)]
        [TestCase("UHPA.Gait.GaitCycle.Step()", true)]
        [TestCase("at Feed() in Assets/UHPAPlayground/Runtime/Performance/PerformanceBenchBody.cs:12", true)]
        [TestCase("", false)]
        public void LoggedFailuresAreScopedToBenchCode(string stack, bool expected)
        {
            Assert.That(PerformanceBenchCapture.IsBenchStackTrace(stack), Is.EqualTo(expected));
        }
        [TestCase(0, PerformanceSpeedMode.Comparison, .6f)]
        [TestCase(1, PerformanceSpeedMode.Comparison, 1.4f)]
        [TestCase(2, PerformanceSpeedMode.Comparison, 0f)]
        [TestCase(0, PerformanceSpeedMode.Target, 1.4007141f)]
        [TestCase(1, PerformanceSpeedMode.Target, 2.8014282f)]
        [TestCase(2, PerformanceSpeedMode.Target, 0f)]
        public void SpeedModesKeepComparisonSeparateFromFroudeTargets(int mode, PerformanceSpeedMode speeds, float expected)
        {
            Assert.That(PerformanceBenchBody.ResolveSpeed(mode, speeds, 9.81f, 1), Is.EqualTo(expected).Within(.00001f));
        }
        [Test]
        public void StatisticsUseNearestRankP95()
        {
            var values = new double[600];
            for (int i = 0; i < values.Length; i++) values[i] = 600 - i;
            var metric = PerformanceBenchReport.Summarize("test", "main", "TimeNanoseconds", true, values);
            Assert.That(metric.mean, Is.EqualTo(300.5));
            Assert.That(metric.p95, Is.EqualTo(570));
            Assert.That(metric.max, Is.EqualTo(600));
            Assert.That(metric.unit, Is.EqualTo("ms"));
        }
    }
}
#endif
