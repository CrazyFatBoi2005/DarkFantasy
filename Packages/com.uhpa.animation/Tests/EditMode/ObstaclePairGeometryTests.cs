using NUnit.Framework;
using UHPA.Gait;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class ObstaclePairGeometryTests
    {
        private static void WithinBoth(float3 pelvis, float3 a, float3 b, float3 ha, float3 hb, float ra, float rb)
        {
            Assert.That(math.distance(pelvis + ha, a), Is.LessThanOrEqualTo(ra + 2e-6f));
            Assert.That(math.distance(pelvis + hb, b), Is.LessThanOrEqualTo(rb + 2e-6f));
        }

        [Test]
        public void ApproximateWatcherPairHasAReachableStandingHeightMeetingPoint()
        {
            float3 a = new float3(0f, .27f, -.37f), b = new float3(0f, .17f, .30f);
            float reach = .98f * .7501702f;
            Assert.That(ObstaclePairGeometry.TryHighestPelvis(a, b, float3.zero, float3.zero, reach, reach, out var pelvis), Is.True);
            Assert.That(pelvis.y, Is.EqualTo(.8653431f).Within(2e-6f));
            Assert.That(pelvis.z, Is.EqualTo(.0613199f).Within(2e-6f));
            Assert.That(math.distance(pelvis, a), Is.EqualTo(reach).Within(2e-6f));
            Assert.That(math.distance(pelvis, b), Is.EqualTo(reach).Within(2e-6f));
        }

        [Test]
        public void UnequalRadiiCircleResidualAndMaximumHeightAreAnalytic()
        {
            float3 a = float3.zero, b = new float3(1f, 0f, 0f);
            Assert.That(ObstaclePairGeometry.TryHighestPelvis(a, b, float3.zero, float3.zero, 1f, .75f, out var pelvis), Is.True);
            float x = (1f - .75f * .75f + 1f) * .5f;
            Assert.That(pelvis.x, Is.EqualTo(x).Within(1e-6f));
            Assert.That(pelvis.y, Is.EqualTo(math.sqrt(1f - x * x)).Within(1e-6f));
            Assert.That(math.distance(pelvis, a), Is.EqualTo(1f).Within(1e-6f));
            Assert.That(math.distance(pelvis, b), Is.EqualTo(.75f).Within(1e-6f));
        }

        [Test]
        public void ArbitraryLateralHipOffsetsShiftTheTwoReachSphereCentres()
        {
            float3 a = new float3(-.2f, .2f, -.3f), b = new float3(.3f, .1f, .4f);
            float3 ha = new float3(-.1f, 0f, .02f), hb = new float3(.12f, .01f, -.03f);
            Assert.That(ObstaclePairGeometry.TryHighestPelvis(a, b, ha, hb, .8f, .75f, out var pelvis), Is.True);
            WithinBoth(pelvis, a, b, ha, hb, .8f, .75f);
            Assert.That(ObstaclePairGeometry.TryHighestPelvis(a - ha, b - hb, float3.zero, float3.zero, .8f, .75f, out var shifted), Is.True);
            Assert.That(math.distance(pelvis, shifted), Is.LessThan(1e-6f));
        }

        [Test]
        public void CoincidentAndContainedSpheresUseTheHighestPointOfTheSmallerReach()
        {
            Assert.That(ObstaclePairGeometry.TryHighestPelvis(float3.zero, float3.zero, float3.zero, float3.zero, 1f, .5f, out var pelvis), Is.True);
            Assert.That(pelvis, Is.EqualTo(new float3(0f, .5f, 0f)));
            float3 b = new float3(.1f, .2f, 0f);
            Assert.That(ObstaclePairGeometry.TryHighestPelvis(float3.zero, b, float3.zero, float3.zero, 2f, .5f, out pelvis), Is.True);
            Assert.That(math.distance(pelvis, b + new float3(0f, .5f, 0f)), Is.LessThan(1e-6f));
        }

        [Test]
        public void VerticalAndTangentPairsRemainFiniteAndReachable()
        {
            foreach (float separation in new[] { .5f, 2f })
            {
                float3 b = new float3(0f, separation, 0f);
                Assert.That(ObstaclePairGeometry.TryHighestPelvis(float3.zero, b, float3.zero, float3.zero, 1f, 1f, out var pelvis), Is.True);
                Assert.That(pelvis, Is.EqualTo(new float3(0f, 1f, 0f)));
                WithinBoth(pelvis, float3.zero, b, float3.zero, float3.zero, 1f, 1f);
            }
        }

        [Test]
        public void ZeroReachIsAValidPointConstraint()
        {
            float3 p = new float3(.2f, .3f, .4f);
            Assert.That(ObstaclePairGeometry.TryHighestPelvis(p, p, float3.zero, float3.zero, 0f, 0f, out var pelvis), Is.True);
            Assert.That(pelvis, Is.EqualTo(p));
            Assert.That(ObstaclePairGeometry.TryHighestPelvis(p, float3.zero, float3.zero, float3.zero, 0f, 1f, out pelvis), Is.True);
            Assert.That(math.distance(pelvis, p), Is.LessThan(1e-6f));
        }

        [Test]
        public void SeparatedOrInvalidReachInputsReturnFalseWithFiniteFallback()
        {
            Assert.That(ObstaclePairGeometry.TryHighestPelvis(float3.zero, new float3(3f, 0f, 0f), float3.zero, float3.zero, 1f, 1f, out var pelvis), Is.False);
            Assert.That(pelvis, Is.EqualTo(float3.zero));
            foreach (float radius in new[] { -1f, float.NaN, float.PositiveInfinity })
            {
                Assert.That(ObstaclePairGeometry.TryHighestPelvis(float3.zero, float3.zero, float3.zero, float3.zero, radius, 1f, out pelvis), Is.False);
                Assert.That(pelvis, Is.EqualTo(float3.zero));
            }
            Assert.That(ObstaclePairGeometry.TryHighestPelvis(new float3(float.NaN, 0f, 0f), float3.zero, float3.zero, float3.zero, 1f, 1f, out pelvis), Is.False);
        }

        [Test]
        public void SwappingLegsPreservesTheUniqueHighestPoint()
        {
            float3 a = new float3(.2f, .1f, -.3f), b = new float3(-.1f, .2f, .4f);
            Assert.That(ObstaclePairGeometry.TryHighestPelvis(a, b, float3.zero, float3.zero, .8f, .7f, out var first), Is.True);
            Assert.That(ObstaclePairGeometry.TryHighestPelvis(b, a, float3.zero, float3.zero, .7f, .8f, out var second), Is.True);
            Assert.That(math.distance(first, second), Is.LessThan(2e-6f));
        }
    }
}
