using NUnit.Framework;
using UHPA.Gait;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class ObstacleSpanGeometryTests
    {
        private static UHPAObstacleSpan Span(float height = 1f, float depth = 1f) => new UHPAObstacleSpan
        { Valid = 1, Near = float3.zero, Far = new float3(0f, 0f, depth), Height = height };
        private static float3 Point(float forward, float height) => new float3(0f, height, forward);

        [Test]
        public void CompleteSegmentCrossesRectangleAlthoughBothEndpointsAreOutside()
        {
            Assert.That(ObstacleSpanGeometry.SegmentDistance(Point(-1f, .5f), Point(2f, .5f), Span()), Is.Zero);
            Assert.That(ObstacleSpanGeometry.SegmentDistance(Point(-1f, 2f), Point(2f, -1f), Span()), Is.Zero);
        }

        [Test]
        public void RoundedCornerDistanceDoesNotUseTheExpandedSquareCorner()
        {
            float3 p = Point(-.08f, 1.08f);
            float distance = ObstacleSpanGeometry.SegmentDistance(p, p, Span());
            Assert.That(distance, Is.EqualTo(math.sqrt(2f) * .08f).Within(1e-6f));
            Assert.That(distance, Is.GreaterThan(.1f), "A radius .1 capsule clears this diagonal corner.");
        }

        [Test]
        public void ClosestPointCanBeInsideTheSegmentAtAnObstacleCorner()
        {
            Assert.That(ObstacleSpanGeometry.SegmentDistance(Point(-1f, 1.5f), Point(.5f, 3f), Span()),
                Is.EqualTo(1.5f / math.sqrt(2f)).Within(1e-6f));
        }

        [Test]
        public void EdgeAndCornerTangenciesReturnZero()
        {
            Assert.That(ObstacleSpanGeometry.SegmentDistance(Point(-1f, 1f), Point(2f, 1f), Span()), Is.Zero);
            Assert.That(ObstacleSpanGeometry.SegmentDistance(Point(-1f, 0f), Point(0f, 1f), Span()), Is.Zero);
        }

        [TestCase(1.3f, .3f)]
        [TestCase(-.4f, .4f)]
        public void ParallelAboveAndBelowSegmentsHaveTheirExactHeightGap(float height, float expected)
        {
            Assert.That(ObstacleSpanGeometry.SegmentDistance(Point(-1f, height), Point(2f, height), Span()),
                Is.EqualTo(expected).Within(1e-6f));
        }

        [Test]
        public void EndpointOrderDoesNotChangeDistance()
        {
            float3 a = Point(-1f, 1.5f), b = Point(.5f, 3f);
            Assert.That(ObstacleSpanGeometry.SegmentDistance(a, b, Span()),
                Is.EqualTo(ObstacleSpanGeometry.SegmentDistance(b, a, Span())).Within(1e-6f));
        }

        [Test]
        public void RotatedTranslatedAndReversedWorldSpansPreserveSagittalDistance()
        {
            float3 near = new float3(4f, 3f, -2f);
            float3 along = math.normalize(new float3(1f, 0f, -2f));
            float3 lateral = new float3(-along.z, 0f, along.x);
            var span = new UHPAObstacleSpan { Valid = 1, Near = near, Far = near + along, Height = 1f };
            float3 a = near - along + new float3(0f, 1.5f, 0f) + lateral * 10f;
            float3 b = near + along * .5f + new float3(0f, 3f, 0f) - lateral * 7f;
            Assert.That(ObstacleSpanGeometry.SegmentDistance(a, b, span), Is.EqualTo(1.5f / math.sqrt(2f)).Within(3e-6f));
            span.Far = near - along;
            a = near + along + new float3(0f, 1.5f, 0f);
            b = near - along * .5f + new float3(0f, 3f, 0f);
            Assert.That(ObstacleSpanGeometry.SegmentDistance(a, b, span), Is.EqualTo(1.5f / math.sqrt(2f)).Within(3e-6f));
        }

        [Test]
        public void ZeroLengthSegmentAndThinRectanglesRemainWellDefined()
        {
            Assert.That(ObstacleSpanGeometry.SegmentDistance(Point(.5f, .5f), Point(.5f, .5f), Span()), Is.Zero);
            Assert.That(ObstacleSpanGeometry.SegmentDistance(Point(.2f, .5f), Point(.2f, .5f), Span(1f, 0f)), Is.EqualTo(.2f).Within(1e-6f));
            Assert.That(ObstacleSpanGeometry.SegmentDistance(Point(.5f, .3f), Point(.5f, .3f), Span(0f, 1f)), Is.EqualTo(.3f).Within(1e-6f));
            Assert.That(ObstacleSpanGeometry.SegmentDistance(Point(-1f, 0f), Point(1f, 0f), Span(0f, 0f)), Is.Zero);
        }

        [Test]
        public void InvalidInputsConservativelyRefuseClearance()
        {
            Assert.That(ObstacleSpanGeometry.SegmentDistance(new float3(float.NaN, 0f, 0f), float3.zero, Span()), Is.Zero);
            Assert.That(ObstacleSpanGeometry.SegmentDistance(float3.zero, float3.zero, Span(-1f)), Is.Zero);
            var span = Span(); span.Far.z = float.PositiveInfinity;
            Assert.That(ObstacleSpanGeometry.SegmentDistance(float3.zero, float3.zero, span), Is.Zero);
        }
    }
}
