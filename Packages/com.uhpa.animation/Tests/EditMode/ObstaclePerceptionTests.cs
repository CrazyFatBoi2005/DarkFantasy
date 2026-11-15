using NUnit.Framework;
using UHPA.Gait;
using Unity.Collections;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class ObstaclePerceptionTests
    {
        private static readonly float3 Up = new float3(0, 1, 0);
        private static readonly float3 Forward = new float3(0, 0, 1);

        private static FixedList512Bytes<UHPAGroundHit> Floor(float3 start = default, float slope = 0f)
        {
            var samples = new FixedList512Bytes<UHPAGroundHit>();
            for (int k = 0; k < UHPAObstaclePerception.Samples; k++)
            {
                float3 point = start + Forward * ((k + 1) * .1f);
                point.y = slope * point.z;
                samples.Add(new UHPAGroundHit { Point = point, Normal = Up, Valid = 1 });
            }
            return samples;
        }

        [Test]
        public void IsolatedBumpReservesAdjacentIntervalsForBothFeet()
        {
            foreach (float origin in new[] { 0f, -.4f })
            {
                float3 start = Forward * origin;
                var samples = Floor(start);
                for (int k = 0; k < samples.Length; k++)
                {
                    var hit = samples[k];
                    if (hit.Point.z >= .4f && hit.Point.z <= .6f) hit.Point.y = .3f;
                    samples[k] = hit;
                }
                Assert.That(UHPAObstaclePerception.TryFindSpan(samples, start, Forward, .1f,
                    float3.zero, Up, .005f, out var span), Is.True);
                Assert.That(span.Valid, Is.EqualTo(1));
                Assert.That(span.Near.z, Is.LessThanOrEqualTo(.4f));
                Assert.That(span.Far.z, Is.GreaterThanOrEqualTo(.6f));
                Assert.That(span.Height, Is.EqualTo(.3f).Within(1e-6f));
                Assert.That(span.Near.y, Is.Zero);
                Assert.That(span.Far.y, Is.Zero);
                Assert.That(span.Normal.z, Is.EqualTo(-1f));
            }
        }

        [Test]
        public void ContinuousSlopeAndUnreturnedPlatformAreNotStepOverObstacles()
        {
            var samples = Floor(slope: .5f);
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, Forward, .1f,
                float3.zero, math.normalize(new float3(0, 1, -.5f)), .005f, out _), Is.False);
            samples = Floor();
            for (int k = 4; k < samples.Length; k++)
            {
                var hit = samples[k];
                hit.Point.y = .3f;
                samples[k] = hit;
            }
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, Forward, .1f,
                float3.zero, Up, .005f, out _), Is.False);
        }

        [TestCase(10f, 0)] [TestCase(30f, 0)]
        [TestCase(10f, 1)] [TestCase(30f, 1)]
        [TestCase(10f, 2)] [TestCase(30f, 2)]
        public void TakeoffOffTheCurrentPlaneDoesNotTurnConnectedTerrainIntoAnObstacle(float degrees, int transition)
        {
            const float L = .75f, spacing = .1f * L, tolerance = .005f * L;
            float slope = math.tan(math.radians(degrees));
            var start = new float3(0f, 0f, -.4f * L);
            if (transition == 1) start.y = -slope * start.z; // Descending ramp into the flat floor.
            else if (transition == 2) start.y = slope * start.z; // Uphill ramp into a flat crest.
            float3 normal = transition == 0 ? math.normalize(new float3(0f, 1f, -slope)) : Up;
            var samples = new FixedList512Bytes<UHPAGroundHit>();
            for (int k = 0; k < UHPAObstaclePerception.Samples; k++)
            {
                float z = start.z + (k + 1) * spacing;
                float y = transition == 0 ? math.max(0f, slope * z)
                    : transition == 1 ? math.max(0f, -slope * z) : math.min(0f, slope * z);
                float3 surfaceNormal = z >= 0f
                    ? (transition == 0 ? math.normalize(new float3(0f, 1f, -slope)) : Up)
                    : transition == 0 ? Up : math.normalize(new float3(0f, 1f, transition == 1 ? slope : -slope));
                samples.Add(new UHPAGroundHit { Valid = 1, Point = new float3(0f, y, z), Normal = surfaceNormal });
            }
            Assert.That(math.abs(start.y - UHPAObstaclePerception.PlaneHeight(start, float3.zero, normal)),
                Is.GreaterThan(tolerance), "The takeoff must lie on the previous terrain plane, outside the new baseline.");
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, start, Forward, spacing,
                float3.zero, normal, tolerance, out var span), Is.False,
                "A connected flat/ramp transition must remain with ordinary terrain planning.");
            Assert.That(span.Valid, Is.Zero);
        }

        [Test]
        public void CloseCurbStartingAtTheFirstSampleStillHasAConfirmedFloorTakeoff()
        {
            const float L = .75f, spacing = .1f * L, near = .025f * L, far = .25f * L, height = .15f * L;
            var samples = new FixedList512Bytes<UHPAGroundHit>();
            for (int k = 0; k < UHPAObstaclePerception.Samples; k++)
                samples.Add(BoxHit((k + 1) * spacing, near, far, height));
            Assert.That(samples[0].Point.y, Is.GreaterThan(0f), "There is no sampled floor before the curb.");
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, Forward, spacing,
                float3.zero, Up, .005f * L, out var span), Is.True,
                "The known floor takeoff must suffice even when the first forward sample is already raised.");
            Assert.That(span.Near.z, Is.LessThanOrEqualTo(near));
            Assert.That(span.Far.z, Is.GreaterThanOrEqualTo(far));
            Assert.That(span.Height, Is.EqualTo(height).Within(1e-6f));
        }

        [Test]
        public void MissingLandingSampleDoesNotPromiseAnIsolatedBump()
        {
            var samples = Floor();
            var raised = samples[4];
            raised.Point.y = .3f;
            samples[4] = raised;
            samples[5] = default;
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, Forward, .1f,
                float3.zero, Up, .005f, out _), Is.False);
        }

        [Test]
        public void ClearanceIsMeasuredAboveTheGroundPlane()
        {
            var samples = Floor(slope: .25f);
            var raised = samples[4];
            raised.Point.y += .3f;
            samples[4] = raised;
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, Forward, .1f,
                float3.zero, math.normalize(new float3(0, 1, -.25f)), .005f, out var span), Is.True);
            Assert.That(span.Height, Is.EqualTo(.3f).Within(1e-6f));
            Assert.That(span.Near.y, Is.EqualTo(.25f * span.Near.z).Within(1e-6f));
            Assert.That(span.Far.y, Is.EqualTo(.25f * span.Far.z).Within(1e-6f));
        }
        [TestCase(.25f)]
        [TestCase(.4f)]
        public void HighFaceOnLaterPassableStairRiserDoesNotBlockTheFlight(float rise)
        {
            var samples = Floor();
            for (int k = 0; k < samples.Length; k++)
            {
                var hit = samples[k];
                hit.Point.y = k < 3 ? 0f : (1 + (k - 3) / 3) * rise;
                samples[k] = hit;
            }
            var face = new UHPAGroundHit { Point = new float3(0, .50001f, .95f), Normal = -Forward, Valid = 1 };
            Assert.That(UHPAObstaclePerception.FaceContinuesPassableRise(samples, float3.zero,
                Forward, face, float3.zero, Up, .5f, .005f), Is.True);
        }

        [Test]
        public void FirstHighRiseAndWallAfterAnIsolatedLowBumpStayBlocked()
        {
            var samples = Floor();
            for (int k = 6; k < samples.Length; k++)
            {
                var hit = samples[k];
                hit.Point.y = .7f;
                samples[k] = hit;
            }
            var face = new UHPAGroundHit { Point = new float3(0, .50001f, .65f), Normal = -Forward, Valid = 1 };
            Assert.That(UHPAObstaclePerception.FaceContinuesPassableRise(samples, float3.zero,
                Forward, face, float3.zero, Up, .5f, .005f), Is.False);
            for (int k = 2; k < 4; k++)
            {
                var hit = samples[k];
                hit.Point.y = .3f;
                samples[k] = hit;
            }
            Assert.That(UHPAObstaclePerception.FaceContinuesPassableRise(samples, float3.zero,
                Forward, face, float3.zero, Up, .5f, .005f), Is.False);
        }

        [Test]
        public void HighWallAfterRaisedPlatformAndUnobservedFarSideStayBlocked()
        {
            var samples = Floor();
            for (int k = 3; k < samples.Length; k++)
            {
                var hit = samples[k];
                hit.Point.y = k < 8 ? .3f : 1.2f;
                samples[k] = hit;
            }
            var face = new UHPAGroundHit { Point = new float3(0, .50001f, .85f), Normal = -Forward, Valid = 1 };
            Assert.That(UHPAObstaclePerception.FaceContinuesPassableRise(samples, float3.zero,
                Forward, face, float3.zero, Up, .5f, .005f), Is.False);
            samples[8] = default;
            Assert.That(UHPAObstaclePerception.FaceContinuesPassableRise(samples, float3.zero,
                Forward, face, float3.zero, Up, .5f, .005f), Is.False);
        }
        private static UHPAGroundHit BoxHit(float z, float near, float far, float height)
            => new UHPAGroundHit { Point = new float3(0, z >= near && z <= far ? height : 0f, z),
                Normal = Up, Valid = 1 };

        private static FixedList512Bytes<UHPAGroundHit> RefineBoxSamples(in UHPAObstacleSpan span,
            float near, float far, float height)
        {
            var samples = new FixedList512Bytes<UHPAGroundHit>();
            const int count = UHPAObstaclePerception.Samples / 2;
            for (int k = 0; k < count; k++)
                samples.Add(BoxHit(span.Near.z + span.EdgeResolution * k / (count - 1f), near, far, height));
            for (int k = 0; k < count; k++)
                samples.Add(BoxHit(span.Far.z - span.EdgeResolution + span.EdgeResolution * k / (count - 1f), near, far, height));
            return samples;
        }

        [Test]
        public void TwoEdgeRefinementBatchesConservativelyConvergeOnTrueBoxBounds()
        {
            const float boxNear = .43f, boxFar = .71f, height = .3f;
            var coarse = new FixedList512Bytes<UHPAGroundHit>();
            for (int k = 0; k < UHPAObstaclePerception.Samples; k++)
                coarse.Add(BoxHit((k + 1) * .1f, boxNear, boxFar, height));
            Assert.That(UHPAObstaclePerception.TryFindSpan(coarse, float3.zero, Forward, .1f,
                float3.zero, Up, .005f, out var span), Is.True);
            Assert.That(span.EdgeResolution, Is.EqualTo(.1f).Within(1e-6f));
            for (int iteration = 0; iteration < 2; iteration++)
            {
                var old = span;
                var samples = RefineBoxSamples(old, boxNear, boxFar, height);
                span = UHPAObstaclePerception.RefineSpan(samples, old, float3.zero, Up, .005f);
                Assert.That(span.Valid, Is.EqualTo(1));
                Assert.That(span.Near.z, Is.InRange(old.Near.z, boxNear));
                Assert.That(span.Far.z, Is.InRange(boxFar, old.Far.z));
                Assert.That(boxNear - span.Near.z, Is.LessThanOrEqualTo(span.EdgeResolution + 1e-6f));
                Assert.That(span.Far.z - boxFar, Is.LessThanOrEqualTo(span.EdgeResolution + 1e-6f));
                Assert.That(span.EdgeResolution, Is.EqualTo(old.EdgeResolution / 7f).Within(1e-6f));
                Assert.That(span.Height, Is.EqualTo(height).Within(1e-6f));
            }
        }

        [Test]
        public void EdgeRefinementRetainsAcceptedSpanWhenAnySampleIsMissing()
        {
            var initial = new UHPAObstacleSpan { Valid = 1, Near = new float3(0, 0, .4f),
                Far = new float3(0, 0, .8f), Height = .3f, EdgeResolution = .1f, Normal = -Forward };
            var samples = RefineBoxSamples(initial, .43f, .71f, .3f);
            samples[12] = default;
            var result = UHPAObstaclePerception.RefineSpan(samples, initial, float3.zero, Up, .005f);
            Assert.That(result.Near, Is.EqualTo(initial.Near));
            Assert.That(result.Far, Is.EqualTo(initial.Far));
            Assert.That(result.Height, Is.EqualTo(initial.Height));
            Assert.That(result.EdgeResolution, Is.EqualTo(initial.EdgeResolution));
        }
    }
}
