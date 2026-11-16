using NUnit.Framework;
using UHPA.Gait;
using Unity.Collections;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class ObstacleClockTests
    {
        private static void Matching(out UHPAFootGaitState foot, out UHPAObstacleSwingCurve curve)
        {
            foot = new UHPAFootGaitState
            {
                Obstacle = new UHPAObstacleSpan { Valid = 1 },
                LiftoffPoint = new float3(0f, 0f, -1f), LandingTarget = new float3(0f, 0f, 1f)
            };
            curve = new UHPAObstacleSwingCurve
            {
                PairPlan = new UHPAObstaclePairPlan { Valid = 1, Takeoff = foot.LiftoffPoint, Landing = foot.LandingTarget },
                PairTransfer = 1, PairProgress = .2f
            };
            FixedList128Bytes<float> values = default;
            for (int i = 0; i < 26; i++) values.Add(i < 12 ? 0f : 1f);
            curve.RollCurve.SetSamples(values); curve.RollCurve.BuildTiming(.6f, 4f);
            foot.SwingSeconds = curve.RollCurve.MinimumSeconds;
            foot.SwingProgress = curve.RollCurve.GeometryProgress(curve.PairProgress);
        }

        [Test]
        public void MatchingTransferAdvancesPhysicalTimeThenMapsTheEntireSwingToItsSourcePhase()
        {
            Matching(out var foot, out var curve);
            float expectedClock = curve.PairProgress + .01f / foot.SwingSeconds;
            float expectedGeometry = curve.RollCurve.GeometryProgress(expectedClock);
            Assert.That(math.abs(expectedGeometry - expectedClock), Is.GreaterThan(.001f), "Fixture must exercise a nonidentity warp.");
            float actual = GaitCycle.AdvanceObstacleClock(ref foot, ref curve, .01f);
            Assert.That(curve.PairProgress, Is.EqualTo(expectedClock));
            Assert.That(actual, Is.EqualTo(expectedGeometry));
            Assert.That(foot.SwingProgress, Is.EqualTo(expectedGeometry));
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void StaleOrMissingTransferCacheReanchorsAtTheLivePoseAndUsesIdentityTime(int mismatch)
        {
            Matching(out var foot, out var curve);
            foot.SwingProgress = .1f; foot.SwingSeconds = 1f; curve.PairProgress = .95f;
            if (mismatch == 0) curve.PairPlan.Valid = 0;
            else if (mismatch == 1) foot.LiftoffPoint += new float3(.01f, 0f, 0f);
            else if (mismatch == 2) foot.LandingTarget += new float3(.01f, 0f, 0f);
            else if (mismatch == 3) curve.RollCurve.Invalidate();
            else if (mismatch == 4) foot.Obstacle.Valid = 0;
            else
            {
                FixedList128Bytes<float> values = default; values.Add(0f); values.Add(1f);
                curve.RollCurve.SetSamples(values, .5f); curve.RollCurve.BuildTiming(1f, 4f);
            }
            float actual = GaitCycle.AdvanceObstacleClock(ref foot, ref curve, .1f);
            Assert.That(actual, Is.EqualTo(.2f).Within(1e-6f));
            Assert.That(curve.PairProgress, Is.EqualTo(.2f).Within(1e-6f));
        }

        [Test]
        public void RecoveryOrFinishPathKeepsTheSameClockEvenWhenPairRouteFlagIsCleared()
        {
            Matching(out var foot, out var curve);
            var finishingFoot = foot; var finishingCurve = curve; finishingCurve.PairTransfer = 0;
            for (int i = 0; i < 100; i++)
            {
                GaitCycle.AdvanceObstacleClock(ref foot, ref curve, .01f);
                GaitCycle.AdvanceObstacleClock(ref finishingFoot, ref finishingCurve, .01f);
                Assert.That(finishingFoot.SwingProgress, Is.EqualTo(foot.SwingProgress));
                Assert.That(finishingCurve.PairProgress, Is.EqualTo(curve.PairProgress));
            }
            GaitCycle.AdvanceObstacleClock(ref finishingFoot, ref finishingCurve, 10f);
            Assert.That(finishingCurve.PairProgress, Is.EqualTo(1f));
            Assert.That(finishingFoot.SwingProgress, Is.EqualTo(1f));
        }

        [Test]
        public void ReacquiringRouteOwnershipPreservesPhysicalTimeInsteadOfApplyingTheWarpTwice()
        {
            Matching(out var foot, out var curve);
            curve.PairTransfer = 0;
            float originalClock = curve.PairProgress, geometry = foot.SwingProgress;
            Assert.That(math.abs(originalClock - geometry), Is.GreaterThan(.001f), "Fixture must separate the two clocks.");
            GaitCycle.ActivateObstacleClock(foot, ref curve);
            Assert.That(curve.PairTransfer, Is.EqualTo(1));
            Assert.That(curve.PairProgress, Is.EqualTo(originalClock));
            float expectedGeometry = curve.RollCurve.GeometryProgress(originalClock + .01f / foot.SwingSeconds);
            GaitCycle.AdvanceObstacleClock(ref foot, ref curve, .01f);
            Assert.That(foot.SwingProgress, Is.EqualTo(expectedGeometry));
        }

        [Test]
        public void ReacquiringAnUnrelatedTransferInitializesTimeAtItsLiveGeometry()
        {
            Matching(out var foot, out var curve);
            curve.PairTransfer = 0; curve.PairProgress = .95f;
            foot.LandingTarget += new float3(.1f, 0f, 0f);
            GaitCycle.ActivateObstacleClock(foot, ref curve);
            Assert.That(curve.PairTransfer, Is.EqualTo(1));
            Assert.That(curve.PairProgress, Is.EqualTo(foot.SwingProgress));
        }

        [TestCase(.2f, 0)] [TestCase(.59f, 0)] [TestCase(.6f, 3)] [TestCase(.9f, 3)]
        public void CompletedPreparationDoesNotSuppressTheNextOrdinarySwing(float scheduled, int expected)
        {
            Matching(out var foot, out var curve);
            foot.SwingProgress = 1f; foot.Planted = 1;
            foot.Obstacle.Near = new float3(0f, 0f, -.1f); foot.Obstacle.Far = new float3(0f, 0f, .1f);
            foot.LandingTarget = new float3(0f, 0f, -.3f); curve.PairPlan.Valid = 0;
            Assert.That(GaitCycle.ObstacleCompletedClockPhase(foot, curve, scheduled, .6f), Is.EqualTo(expected));
        }

        [TestCase(.2f, 2)] [TestCase(.6f, 3)]
        public void CompletedProvedCrossingKeepsItsEstablishedSupportGate(float scheduled, int expected)
        {
            Matching(out var foot, out var curve);
            foot.SwingProgress = 1f; foot.Planted = 1;
            foot.Obstacle.Near = new float3(0f, 0f, -.1f); foot.Obstacle.Far = new float3(0f, 0f, .1f);
            Assert.That(GaitCycle.ObstacleCompletedClockPhase(foot, curve, scheduled, .6f), Is.EqualTo(expected));
        }

        [Test]
        public void PreviousCrossingPlanDoesNotGiveANewPreparatoryLandingACrossingGate()
        {
            Matching(out var foot, out var curve);
            foot.SwingProgress = 1f; foot.Planted = 1;
            foot.Obstacle.Near = new float3(0f, 0f, -.1f); foot.Obstacle.Far = new float3(0f, 0f, .1f);
            foot.LandingTarget = new float3(0f, 0f, -.3f);
            Assert.That(curve.PairPlan.Valid, Is.EqualTo(1), "The previous accepted plan must still be present.");
            Assert.That(GaitCycle.ObstacleCompletedClockPhase(foot, curve, .2f, .6f), Is.EqualTo(0));
        }

        [Test]
        public void OrdinarySwingRetainsItsExistingDurationAndTerminalClamp()
        {
            var foot = new UHPAFootGaitState { SwingProgress = .25f, SwingSeconds = .5f };
            var curve = new UHPAObstacleSwingCurve { PairProgress = .99f };
            GaitCycle.AdvanceObstacleClock(ref foot, ref curve, .05f);
            Assert.That(foot.SwingProgress, Is.EqualTo(.35f).Within(1e-6f));
            GaitCycle.AdvanceObstacleClock(ref foot, ref curve, .5f);
            Assert.That(foot.SwingProgress, Is.EqualTo(1f));
        }
    }
}
