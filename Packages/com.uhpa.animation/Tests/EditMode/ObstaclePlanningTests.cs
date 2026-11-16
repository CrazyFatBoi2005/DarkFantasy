using NUnit.Framework;
using UHPA.Gait;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class ObstaclePlanningTests
    {
        private static UHPAObstacleSpan Span(float near, float far) => new UHPAObstacleSpan
        { Valid = 1, Near = new float3(0, 0, near), Far = new float3(0, 0, far), Height = .3f, Normal = new float3(0, 0, -1) };

        [TestCase(.6f, .8f)]
        [TestCase(.2f, .4f)]
        [TestCase(.25f, .75f)]
        public void WholeSoleStaysAboveNearTopAndFarForLeadTrailAndWide(float near, float far)
        {
            var span = Span(near, far);
            const float half = .1f, clearance = .04f;
            for (int i = 0; i <= 100; i++)
            {
                float x = i / 100f;
                float lift = GaitCycle.StepOverLift(span, float3.zero, new float3(0, 0, 1), half, clearance, x);
                Assert.That(math.isfinite(lift), Is.True);
                if (x + half >= near && x - half <= far)
                    Assert.That(lift, Is.GreaterThanOrEqualTo(span.Height + clearance - 1e-5f), $"sole at {x}");
                if (i == 0 || i == 100) Assert.That(lift, Is.Zero);
            }
        }

        [Test]
        public void LateralPreparationBeforeTheFrontFaceDoesNotLiftOverADistantObstacle()
        {
            var span = Span(.5f, .8f);
            var landing = new float3(.02f, 0f, 0f);
            for (int sample = 0; sample <= 100; sample++)
            {
                float blend = sample / 100f;
                float lift = GaitCycle.StepOverLift(span, float3.zero, landing, .1f, .04f, blend);
                Assert.That(lift, Is.Zero,
                    $"A sole moving sideways at z=0 stays entirely before the front at z=.5; blend {blend}.");
            }
        }

        [Test]
        public void LateralDriftDoesNotReleaseClearanceBeforeTheSolePassesTheRearFace()
        {
            var span = Span(.6f, .8f);
            var landing = new float3(.25f, 0f, 1f);
            const float halfSole = .1f, clearance = .04f;
            // The sole overlaps the obstacle's z interval from centre z=.5 through z=.9,
            // irrespective of the simultaneous sideways movement.
            for (int sample = 50; sample <= 90; sample++)
            {
                float blend = sample / 100f;
                float lift = GaitCycle.StepOverLift(span, float3.zero, landing, halfSole, clearance, blend);
                Assert.That(lift, Is.GreaterThanOrEqualTo(span.Height + clearance - 1e-5f),
                    $"The complete sole still overlaps the obstacle at centre z={blend}, x={landing.x * blend}.");
            }
        }

        [Test]
        public void FeedbackIsPerBodyAndDoesNotInferMantleEligibility()
        {
            var input = new UHPAGaitInput { TerrainObstacleHit = new UHPAGroundHit
            { Valid = 1, Point = new float3(1, 2, 3), Normal = new float3(0, 0, -1) } };
            var feedback = GaitCycle.ObstacleFeedback(input);
            Assert.That(feedback.Blocked, Is.EqualTo(1));
            Assert.That(feedback.Reason, Is.EqualTo(UHPATerrainBlockedReason.ObstacleTooHigh));
            Assert.That(feedback.Point, Is.EqualTo(input.TerrainObstacleHit.Point));
            Assert.That(feedback.Normal, Is.EqualTo(input.TerrainObstacleHit.Normal));
            Assert.That(feedback.SuggestedAction, Is.EqualTo(UHPATerrainAction.None));
            Assert.That(GaitCycle.ObstacleFeedback(default).Blocked, Is.Zero);
        }
    }
}
