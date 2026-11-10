using NUnit.Framework;
using UHPA.Gait;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class ObstacleSwingCurveTests
    {
        private static UHPAObstacleSpan Span(float near = .4f, float far = .65f) => new UHPAObstacleSpan
        { Valid = 1, Near = new float3(0, 0, near), Far = new float3(0, 0, far), Height = .25f };

        [TestCase(.4f, .65f)]
        [TestCase(.12f, .32f)]
        [TestCase(.25f, .8f)]
        [TestCase(-.1f, .65f)]
        [TestCase(.4f, 1.1f)]
        public void SmoothSwingPreservesTheExpandedFrontTopAndBackClearance(float near, float far)
        {
            var obstacle = Span(near, far);
            var curve = new UHPAObstacleSwingCurve();
            float3 start = float3.zero, end = new float3(0, 0, 1);
            float previousX = 0f;
            for (int tick = 0; tick <= 1000; tick++)
            {
                float2 point = curve.Evaluate(obstacle, start, end, .12f, .08f, .04f, tick / 1000f, out _);
                Assert.That(point.x, Is.GreaterThanOrEqualTo(previousX - 2e-6f), "Quintic evaluation may differ by a few float ULPs near rest.");
                Assert.That(point.y, Is.GreaterThanOrEqualTo(0f));
                // Stationary endpoint rise/lower is intentional when the expanded foot already
                // overlaps a face: do not advance before achieving its required clearance.
                if (point.x > 1e-6f && point.x < 1f - 1e-6f
                    && point.x >= near - .12f && point.x <= far + .08f)
                    Assert.That(point.y, Is.GreaterThanOrEqualTo(.29f - 1e-6f));
                previousX = point.x;
            }
            Assert.That(curve.Revision, Is.EqualTo(1));
            Assert.That(curve.Evaluate(obstacle, start, end, .12f, .08f, .04f, 0f, out _), Is.EqualTo(float2.zero));
            Assert.That(curve.Evaluate(obstacle, start, end, .12f, .08f, .04f, 1f, out _), Is.EqualTo(new float2(1f, 0f)));
        }

        [TestCase(.4f, .65f)]
        [TestCase(-.1f, .65f)]
        [TestCase(.4f, 1.1f)]
        public void EndpointAndSectionVelocitiesAreContinuous(float near, float far)
        {
            var obstacle = Span(near, far);
            var curve = new UHPAObstacleSwingCurve();
            float3 end = new float3(0, 0, 1);
            const float dt = .0005f;
            float2 previous = curve.Evaluate(obstacle, float3.zero, end, .12f, .08f, .04f, 0f, out _);
            float2 previousVelocity = float2.zero;
            for (int tick = 1; tick <= 2000; tick++)
            {
                float2 point = curve.Evaluate(obstacle, float3.zero, end, .12f, .08f, .04f, tick * dt, out _);
                float2 velocity = (point - previous) / dt;
                Assert.That(math.distance(velocity, previousVelocity), Is.LessThan(.25f), $"velocity discontinuity at {tick * dt}");
                previous = point; previousVelocity = velocity;
            }
            Assert.That(math.length(previousVelocity), Is.LessThan(.01f), "Touchdown must approach rest.");
        }

        [Test]
        public void LateralAndNonOverlappingSwingsKeepTheOrdinarySmoothChord()
        {
            foreach (var end in new[] { new float3(.2f, 0, 0), new float3(0, 0, .2f), new float3(0, 0, -1) })
            {
                var curve = new UHPAObstacleSwingCurve();
                for (int k = 0; k <= 100; k++)
                {
                    float u = k / 100f;
                    var point = curve.Evaluate(Span(), float3.zero, end, .12f, .08f, .04f, u, out byte prelift);
                    Assert.That(point, Is.EqualTo(new float2(GaitMath.SmootherStep(u), 0f)));
                    Assert.That(prelift, Is.Zero);
                }
            }
        }

        [Test]
        public void EveryGeometryInputInvalidatesTheCurveButTimeDoesNot()
        {
            var curve = new UHPAObstacleSwingCurve();
            var obstacle = Span();
            float3 start = float3.zero, end = new float3(0, 0, 1);
            float front = .12f, back = .08f, margin = .04f;
            curve.Evaluate(obstacle, start, end, front, back, margin, 0, out _);
            for (int field = 0; field < 8; field++)
            {
                int revision = curve.Revision;
                switch (field)
                {
                    case 0: start.x += .01f; break;
                    case 1: end.y += .01f; break;
                    case 2: obstacle.Near.z += .01f; break;
                    case 3: obstacle.Far.z += .01f; break;
                    case 4: obstacle.Height += .01f; break;
                    case 5: front += .01f; break;
                    case 6: back += .01f; break;
                    case 7: margin += .01f; break;
                }
                curve.Evaluate(obstacle, start, end, front, back, margin, .4f, out _);
                Assert.That(curve.Revision, Is.EqualTo(revision + 1), $"geometry field {field}");
                curve.Evaluate(obstacle, start, end, front, back, margin, .7f, out _);
                Assert.That(curve.Revision, Is.EqualTo(revision + 1), $"time after field {field}");
            }
        }

    }
}
