using NUnit.Framework;
using UHPA.Gait;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed partial class TerrainGaitTests
    {
        [Test]
        public void ConfirmedRiserMemoryStaysLocalAndCannotAuthorizeAnIsolatedCliff()
        {
            float leg = body.MinimumLegReach, rise = .5f * leg, tread = .65f * leg;
            var memory = new UHPAStairRiserMemory
            {
                Edge = float3.zero, Uphill = new float3(0, 0, 1), UpperHeight = rise,
                Rise = rise, Tread = tread, Radius = .01f * leg
            };
            float3 from = new float3(0, rise, .5f * tread), to = new float3(0, 0, -.5f * tread);
            Assert.That(GaitCycle.IsRememberedStepDown(memory, from, to, leg, .005f * leg), Is.True);
            Assert.That(GaitCycle.IsRememberedStepDown(memory, new float3(0, rise, .9f * leg), to,
                leg, .005f * leg), Is.True, "Flat approach liftoff may be beyond the first plateau tread");
            Assert.That(GaitCycle.IsRememberedStepDown(default, from, to, leg, .005f * leg), Is.False);
            Assert.That(GaitCycle.IsRememberedStepDown(memory, from + new float3(0, 0, 2f * tread),
                to + new float3(0, 0, 2f * tread), leg, .005f * leg), Is.False, "Do not extrapolate the grid over a later ledge");
            Assert.That(GaitCycle.IsRememberedStepDown(memory, from, to - new float3(0, rise, 0), leg,
                .005f * leg), Is.False, "The observed lower plane must match");
        }

        [TestCase(.4f, false)]
        [TestCase(.45f, false)]
        [TestCase(.5f, true)]
        public void HighRiserPolicyUsesMeasuredLegLength(float riseFraction, bool stepTo)
        {
            foreach (float leg in new[] { .5f, 1f, 1.7f })
                Assert.That(GaitCycle.HighStairStepTo(riseFraction * leg, leg, settings), Is.EqualTo(stepTo));
        }

        [Test]
        public void ExactlyHalfLegRisersRemainStepsAtEveryFlightHeight()
        {
            foreach (float leg in new[] { .5f, .90354875f, 1.7f })
            {
                float rise = settings.StepOverFraction * leg;
                for (int step = -8; step <= 8; step++)
                {
                    float support = step * rise, surface = (step + 1) * rise;
                    Assert.That(GaitCycle.StepExceedsHeightLimit(surface, support, leg, settings), Is.False,
                        $"Nominal maximum step rejected at leg {leg}, step {step}.");
                    Assert.That(GaitCycle.StepExceedsHeightLimit(support + (settings.StepOverFraction + .0001f) * leg,
                        support, leg, settings), Is.True, "Roundoff must not become physical clearance.");
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HalfLegRisersJoinBothFeetOnEachTread(bool down)
        {
            float leg = body.MinimumLegReach;
            var metrics = Run(new Surface { Rise = .5f * leg, Tread = .6f * leg, Steps = 8 }, .1f,
                backwards: down, frames: 1800, groundedSample: true);
            AssertTerrain(metrics);
            Assert.That(metrics.UnsupportedDescendingFrames, Is.Zero,
                "A grounded descent must keep a planted support, rather than hold both feet above the treads.");
            if (down) Assert.That(metrics.DescendingPlantEvents, Is.GreaterThanOrEqualTo(4),
                "Descent must include real foot plants while the root descends, not merely on the flat finish.");
            if (down) Assert.That(metrics.SameTreadDescendingLandings, Is.GreaterThanOrEqualTo(2),
                "The trailing foot must join the leading foot on descending interior treads.");
            Assert.That(metrics.SameTreadLandings, Is.GreaterThanOrEqualTo(4),
                "The trailing foot must join the leading foot on the flight, not only on its plateaus.");
        }
    }
}
