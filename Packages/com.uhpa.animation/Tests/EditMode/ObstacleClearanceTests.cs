using NUnit.Framework;
using UHPA.Gait;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class ObstacleClearanceTests
    {
        private static UHPAObstacleSpan Span(float direction = 1f) => new UHPAObstacleSpan
        {
            Valid = 1, Near = float3.zero, Far = new float3(0f, 0f, direction), Height = 1f
        };

        [Test]
        public void WholeSegmentCrossingFrontAndTopIsDetectedAlthoughEndpointsAreOutside()
        {
            // Ankle is in front of the box and knee is above it, but their connecting shin
            // crosses the front/top corner. Checking endpoints alone would accept this pose.
            float space = GaitCycle.ObstacleFrontSpace(new float3(0f, 0f, -.5f),
                new float3(0f, 2f, 1f), Span(), 0f);
            Assert.That(space, Is.EqualTo(-.25f).Within(1e-6f));
        }

        [Test]
        public void FrontTopTangencyHasZeroSpaceAndMovingBehindTheFaceIsSafe()
        {
            Assert.That(GaitCycle.ObstacleFrontSpace(new float3(0f, 0f, -.5f),
                new float3(0f, 2f, .5f), Span(), 0f), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(GaitCycle.ObstacleFrontSpace(new float3(0f, 0f, -.6f),
                new float3(0f, 2f, .4f), Span(), 0f), Is.EqualTo(.1f).Within(1e-6f));
        }

        [Test]
        public void SegmentEntirelyAboveExpandedTopDoesNotConstrainAdvance()
        {
            Assert.That(GaitCycle.ObstacleFrontSpace(new float3(0f, 1.2f, -.5f),
                new float3(0f, 1.3f, 2f), Span(), .1f), Is.EqualTo(float.MaxValue));
        }

        [Test]
        public void SegmentOrderDoesNotChangeTheClippedClearance()
        {
            float3 a = new float3(0f, 0f, -.5f), b = new float3(0f, 2f, 1f);
            Assert.That(GaitCycle.ObstacleFrontSpace(a, b, Span(), .1f),
                Is.EqualTo(GaitCycle.ObstacleFrontSpace(b, a, Span(), .1f)).Within(1e-6f));
        }

        [Test]
        public void ReversedObstacleTravelUsesItsNearFace()
        {
            float3 a = new float3(0f, 0f, -.5f), b = new float3(0f, 2f, 1f);
            float forward = GaitCycle.ObstacleFrontSpace(a, b, Span(), .1f);
            a.z = -a.z; b.z = -b.z;
            Assert.That(GaitCycle.ObstacleFrontSpace(a, b, Span(-1f), .1f),
                Is.EqualTo(forward).Within(1e-6f));
        }

        [Test]
        public void CapsuleRadiusDilatesBothTheFrontAndTheTop()
        {
            float3 a = new float3(0f, 0f, -1f), b = new float3(0f, 2f, 1f);
            Assert.That(GaitCycle.ObstacleFrontSpace(a, b, Span(), 0f), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(GaitCycle.ObstacleFrontSpace(a, b, Span(), .1f), Is.EqualTo(-.2f).Within(1e-6f));
            Assert.That(GaitCycle.ObstacleFrontSpace(new float3(0f, 0f, -.2f),
                new float3(0f, 2f, -.2f), Span(), .1f), Is.EqualTo(.1f).Within(1e-6f));
            Assert.That(GaitCycle.ObstacleFrontSpace(new float3(0f, 0f, -.2f),
                new float3(0f, 2f, -.2f), Span(), .3f), Is.EqualTo(-.1f).Within(1e-6f));
        }

        [Test]
        public void FrontConstraintIntentionallyDoesNotReleaseACompleteLimbBeyondTheBack()
        {
            // This function protects a limb anchored before the front. Its caller must release
            // that constraint after the support crosses; it is not a general box intersection test.
            Assert.That(GaitCycle.ObstacleFrontSpace(new float3(0f, .2f, 2f),
                new float3(0f, .8f, 3f), Span(), .1f), Is.EqualTo(-3.1f).Within(1e-6f));
        }

        [Test]
        public void LateralExtentIsConservativeAndIndependentOfLaneOffset()
        {
            Assert.That(GaitCycle.ObstacleFrontSpace(new float3(100f, 0f, -.5f),
                new float3(100f, 2f, 1f), Span(), 0f), Is.EqualTo(-.25f).Within(1e-6f));
        }
    }
}
