#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;

namespace UHPA.Playground.Tests.Showcase
{
    public sealed class ObstacleLimbGeometryTests
    {
        private GameObject obstacle;

        private BoxCollider Box(Vector3 centre, Vector3 size)
        {
            obstacle = new GameObject("Independent obstacle oracle fixture");
            obstacle.transform.position = centre;
            var box = obstacle.AddComponent<BoxCollider>();
            box.size = size;
            return box;
        }

        [TearDown]
        public void TearDown()
        {
            if (obstacle != null) Object.DestroyImmediate(obstacle);
        }

        [Test]
        public void FootVolumeDetectsCornerIntrusionMissedByFourCardinalSoleSamples()
        {
            var box = Box(new Vector3(.4f, .05f, .4f), new Vector3(.1f, .2f, .1f));
            var solePoints = new[]
            {
                new Vector3(0f, 0f, -.5f), new Vector3(0f, 0f, .5f),
                new Vector3(-.5f, 0f, 0f), new Vector3(.5f, 0f, 0f)
            };
            foreach (var point in solePoints)
                Assert.That(box.bounds.Contains(point), Is.False, "The old four-point check must miss this fixture.");
            float depth = ObstacleLimbClearance.BoxPenetration(new Vector3(0f, .1f, 0f),
                new Vector3(.5f, .1f, .5f), Quaternion.identity, box);
            Assert.That(depth, Is.EqualTo(.15f).Within(1e-6f));
        }

        [Test]
        public void FootVolumeUsesEvaluatedOrientationRatherThanAxisAlignedSoleBounds()
        {
            var box = Box(new Vector3(.7f, .2f, .7f), Vector3.one * .2f);
            Vector3 centre = new Vector3(0f, .2f, 0f), half = new Vector3(.1f, .1f, 1f);
            Assert.That(ObstacleLimbClearance.BoxPenetration(centre, half, Quaternion.identity, box), Is.Zero);
            Assert.That(ObstacleLimbClearance.BoxPenetration(centre, half, Quaternion.Euler(0f, 45f, 0f), box), Is.GreaterThan(.1f));
            obstacle.transform.position = new Vector3(.7f, .2f, -.7f);
            Assert.That(ObstacleLimbClearance.BoxPenetration(centre, half, Quaternion.Euler(0f, 45f, 0f), box), Is.Zero);
        }

        [TestCase(1.2f)]
        [TestCase(-1.2f)]
        public void CapsuleDetectsFrontAndBackFacesWhileAxisAndEndpointsStayOutside(float z)
        {
            var box = Box(Vector3.zero, Vector3.one * 2f);
            float depth = ObstacleLimbClearance.CapsulePenetration(new Vector3(0f, -.5f, z),
                new Vector3(0f, .5f, z), .3f, box);
            Assert.That(depth, Is.EqualTo(.1f).Within(1e-6f));
        }

        [Test]
        public void CapsuleUsesEuclideanCornerDistanceRatherThanInflatedBoxSlabs()
        {
            var box = Box(Vector3.zero, Vector3.one * 2f);
            float depth = ObstacleLimbClearance.CapsulePenetration(new Vector3(1.2f, -.5f, 1.2f),
                new Vector3(1.2f, .5f, 1.2f), .3f, box);
            Assert.That(depth, Is.EqualTo(.3f - Mathf.Sqrt(.08f)).Within(1e-6f));
            float separated = ObstacleLimbClearance.CapsulePenetration(new Vector3(1.25f, -.5f, 1.25f),
                new Vector3(1.25f, .5f, 1.25f), .3f, box);
            Assert.That(separated, Is.Zero, "A corner outside the round capsule must not become a false slab collision.");
        }

        [Test]
        public void CapsuleTangentToFaceHasZeroPenetrationAndSmallSeparationStaysClear()
        {
            var box = Box(Vector3.zero, Vector3.one * 2f);
            Assert.That(ObstacleLimbClearance.CapsulePenetration(new Vector3(-.5f, 1.3f, 0f),
                new Vector3(.5f, 1.3f, 0f), .3f, box), Is.LessThan(1e-6f));
            Assert.That(ObstacleLimbClearance.CapsulePenetration(new Vector3(-.5f, 1.301f, 0f),
                new Vector3(.5f, 1.301f, 0f), .3f, box), Is.Zero);
        }

        [Test]
        public void EntireSegmentIsCheckedWhenBothEndpointsMissAndInteriorPassesThroughBox()
        {
            var box = Box(Vector3.zero, Vector3.one * 2f);
            Vector3 a = new Vector3(-3f, 0f, 0f), b = new Vector3(3f, 0f, 0f);
            Assert.That(box.bounds.Contains(a) || box.bounds.Contains(b), Is.False);
            Assert.That(ObstacleLimbClearance.SegmentBoxDistance(a, b, Vector3.one), Is.EqualTo(-1f).Within(1e-6f));
            // This oracle reports radius minus minimum signed axis distance. It detects overlap
            // exactly, but the severity is not a general capsule's minimum separating translation.
            Assert.That(ObstacleLimbClearance.CapsulePenetration(a, b, .3f, box), Is.EqualTo(1.3f).Within(1e-6f));
        }

        [Test]
        public void CapsuleSupportsZeroLengthSegmentsAndRotatedScaledObstacleWithLocalCentre()
        {
            var box = Box(new Vector3(3f, 2f, -4f), Vector3.one * 2f);
            box.center = new Vector3(.2f, .1f, -.3f);
            obstacle.transform.rotation = Quaternion.Euler(0f, 37f, 0f);
            obstacle.transform.localScale = new Vector3(2f, 1f, .5f);
            Vector3 centre = obstacle.transform.TransformPoint(box.center);
            Vector3 point = centre + obstacle.transform.rotation * new Vector3(0f, 0f, .7f);
            Assert.That(ObstacleLimbClearance.CapsulePenetration(point, point, .3f, box), Is.EqualTo(.1f).Within(1e-6f));
            Assert.That(ObstacleLimbClearance.CapsulePenetration(centre, centre, .3f, box), Is.EqualTo(.8f).Within(1e-6f));
        }

        [Test]
        public void SegmentCornerMinimumCanFallStrictlyBetweenAllFaceCrossings()
        {
            // The closest point is at t=.5 on the segment; neither endpoint nor a box-face
            // crossing provides that answer. This exercises the exterior quadratic minimum.
            Vector3 a = new Vector3(1.1f, 1.7f, 0f), b = new Vector3(1.7f, 1.1f, 0f);
            Assert.That(ObstacleLimbClearance.SegmentBoxDistance(a, b, Vector3.one),
                Is.EqualTo(Mathf.Sqrt(.32f)).Within(1e-6f));
        }
    }
}
#endif
