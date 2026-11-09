using NUnit.Framework;
using UHPA.Gait;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class ObstacleSwingCurveTests
    {
        private static UHPAObstacleSpan Span(float near = .4f, float far = .65f) => new UHPAObstacleSpan
        { Valid = 1, Near = new float3(0, 0, near), Far = new float3(0, 0, far), Height = .25f };

        // Numerical equivalence to the frozen pre-cache implementation, not a gameplay tolerance.
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)] [TestCase(8)]
        public void CachedCurvePreservesTheVerifiedLegacyTrajectory(int variant)
        {
            var obstacle = Span();
            float3 start = float3.zero, end = new float3(0, 0, 1);
            float front = .12f, back = .08f, margin = .04f;
            switch (variant)
            {
                case 1: obstacle.Near.z = .12f; obstacle.Far.z = .32f; break; // trail
                case 2: obstacle.Near.z = .25f; obstacle.Far.z = .8f; break; // wide
                case 3: obstacle.Near.z = -.1f; break; // vertical takeoff
                case 4: obstacle.Far.z = 1.1f; break; // vertical landing
                case 5: end.x = .4f; break; // lateral drift
                case 6: end = new float3(.2f, 0, 0); break; // lateral preparation
                case 7: start.y = .08f; end.y = -.03f; break; // slanted chord
                case 8:
                    obstacle.Near.z = -.4f; obstacle.Far.z = -.65f; end.z = -1;
                    break; // opposite travel direction
            }
            var curve = new UHPAObstacleSwingCurve();
            for (int tick = 0; tick <= 480; tick++)
            {
                float progress = tick / 480f;
                float2 expected = LegacyPath(obstacle, start, end, front, back, margin, progress,
                    out byte expectedPrelift, out _);
                float2 actual = curve.Evaluate(obstacle, start, end, front, back, margin, progress,
                    out byte actualPrelift);
                Assert.That(actual.x, Is.EqualTo(expected.x).Within(2e-5f), $"parameter at {tick}/480");
                Assert.That(actual.y, Is.EqualTo(expected.y).Within(2e-5f), $"lift at {tick}/480");
                Assert.That(actualPrelift, Is.EqualTo(expectedPrelift));
            }
            Assert.That(curve.Revision, Is.EqualTo(1), "Time progression must reuse the accepted geometry.");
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

        // Frozen oracle from pre-optimization GaitObstaclePlanning. Keep independent of production
        // StepOverLift so cached geometry and its source equation cannot regress together unnoticed.
        private static float2 LegacyPath(in UHPAObstacleSpan obstacle, float3 start, float3 end,
            float leading, float trailing, float clearance, float u, out byte prelift, out float pathLength)
        {
            prelift = 0;
            pathLength = math.distance(start, end);
            float blend = GaitMath.SmootherStep(u);
            float3 direction = math.normalizesafe((obstacle.Far - obstacle.Near) * new float3(1, 0, 1));
            float length = math.dot(end - start, direction);
            float near = math.dot(obstacle.Near - start, direction) - leading;
            float far = math.dot(obstacle.Far - start, direction) + trailing;
            if (length <= 1e-5f || near >= length || far <= 0f) return new float2(blend, 0f);
            float top = obstacle.Near.y + obstacle.Height + clearance;
            float verticalStart = near <= 0f ? math.max(0f, top - start.y) : 0f;
            float verticalEnd = far >= length ? math.max(0f, top - end.y) : 0f;
            prelift = (byte)(verticalStart > 0f ? 1 : 0);
            float4 sections = new float4(0f, math.saturate(near / length), math.saturate(far / length), 1f);
            float total = verticalStart + verticalEnd;
            for (int section = 0; section < 3; section++)
            {
                float a = sections[section], b = sections[section + 1];
                if (b - a <= 1e-8f) continue;
                float lastX = a, lastY = a <= 0f ? start.y + verticalStart
                    : math.lerp(start.y, end.y, a) + StepOverLift(obstacle, start, end, leading, trailing, clearance, a);
                for (int k = 1; k <= UHPASwingProfile.Samples; k++)
                {
                    float x = math.lerp(a, b, k / (float)UHPASwingProfile.Samples);
                    float y = x >= 1f ? end.y + verticalEnd
                        : math.lerp(start.y, end.y, x) + StepOverLift(obstacle, start, end, leading, trailing, clearance, x);
                    total += math.length(new float2((x - lastX) * length, y - lastY));
                    lastX = x; lastY = y;
                }
            }
            pathLength = total;
            // Constant arc speed avoids concentrating the entire high transfer at mid-swing.
            // Toe-off and touchdown still retain the established roll/correction blends.
            float remaining = math.saturate(u) * total;
            if (remaining <= verticalStart) return new float2(0f, remaining);
            remaining -= verticalStart;
            for (int section = 0; section < 3; section++)
            {
                float a = sections[section], b = sections[section + 1];
                if (b - a <= 1e-8f) continue;
                float lastX = a, lastY = a <= 0f ? start.y + verticalStart
                    : math.lerp(start.y, end.y, a) + StepOverLift(obstacle, start, end, leading, trailing, clearance, a);
                for (int k = 1; k <= UHPASwingProfile.Samples; k++)
                {
                    float x = math.lerp(a, b, k / (float)UHPASwingProfile.Samples);
                    float y = x >= 1f ? end.y + verticalEnd
                        : math.lerp(start.y, end.y, x) + StepOverLift(obstacle, start, end, leading, trailing, clearance, x);
                    float distance = math.length(new float2((x - lastX) * length, y - lastY));
                    if (distance > 1e-8f && remaining <= distance)
                    {
                        float t = remaining / distance;
                        float parameter = math.lerp(lastX, x, t);
                        float height = math.lerp(lastY, y, t) - math.lerp(start.y, end.y, parameter);
                        return new float2(parameter, math.max(0f, height));
                    }
                    remaining -= distance; lastX = x; lastY = y;
                }
            }
            return new float2(1f, math.max(0f, verticalEnd - remaining));
        }

        private static float StepOverLift(in UHPAObstacleSpan obstacle, float3 liftoff, float3 landing,
            float leading, float trailing, float clearance, float blend)
        {
            if (obstacle.Valid == 0) return 0f;
            float3 direction = math.normalizesafe((obstacle.Far - obstacle.Near) * new float3(1, 0, 1));
            float length = math.dot(landing - liftoff, direction);
            if (length <= 1e-5f) return 0f;
            float near = math.dot(obstacle.Near - liftoff, direction) - leading;
            float far = math.dot(obstacle.Far - liftoff, direction) + trailing;
            if (near >= length || far <= 0f) return 0f;
            float position = blend * length;
            // Smoothly reach full height before the leading sole crosses the near face and retain it
            // until the trailing sole clears the far face. The remaining run-up/run-out sets timing.
            float up = GaitMath.SmootherStep(position / math.max(near, 1e-5f));
            float down = GaitMath.SmootherStep((length - position) / math.max(length - far, 1e-5f));
            float floor = math.lerp(liftoff.y, landing.y, blend);
            float top = obstacle.Near.y + obstacle.Height;
            return math.max(0f, top + clearance - floor) * math.min(up, down);
        }
    }
}
