using NUnit.Framework;
using UHPA.Gait;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class ObstacleSweepCacheTests
    {
        private static readonly float3 Up = new float3(0, 1, 0);
        private static readonly float3 Forward = new float3(0, 0, 1);
        private static UHPAFootGaitState FlatFoot() => new UHPAFootGaitState
        {
            Normal = Up, LiftoffNormal = Up, LandingNormal = Up,
            LiftoffRotation = quaternion.identity, LandingRotation = quaternion.identity,
            ObstacleLeading = .2f, ObstacleTrailing = .15f,
            Pivots = new UHPAFootPivotOverride { HasValue = 1,
                HeelOffsetInRoot = new float3(0, 0, -.1f), ToeOffsetInRoot = new float3(0, 0, .15f) }
        };

        [Test]
        public void SameImmutableRigAndFlatSwingReusesEnvelopeAsTimeAndHeldLiftAdvance()
        {
            var cache = new UHPAObstacleSweepCache();
            var foot = FlatFoot(); var settings = UHPAGaitSettings.Default;
            Assert.That(cache.Reuse(foot, Forward, 0f, false, settings), Is.False);
            for (int frame = 0; frame < 120; frame++)
            {
                foot.SwingProgress = frame / 120f;
                foot.HeldLift = .2f * foot.SwingProgress;
                foot.HeldLiftProgress = foot.SwingProgress;
                foot.ContactPosition = new float3(0, foot.HeldLift, foot.SwingProgress);
                Assert.That(cache.Reuse(foot, Forward, 0f, false, settings), Is.True);
            }
            foot.ObstacleLeading = 0f;
            Assert.That(cache.Reuse(foot, Forward, 0f, false, settings), Is.False, "BeginSwing explicitly invalidates the swept sole.");
            foot.ObstacleLeading = .2f;
            Assert.That(cache.Reuse(foot, Forward, 0f, false, settings), Is.True);
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)]
        [TestCase(5)] [TestCase(6)] [TestCase(7)] [TestCase(8)] [TestCase(9)]
        [TestCase(10)] [TestCase(11)] [TestCase(12)] [TestCase(13)]
        public void EverySampledGeometryOrRollInputInvalidatesItsEnvelope(int changed)
        {
            var cache = new UHPAObstacleSweepCache();
            var foot = FlatFoot(); var settings = UHPAGaitSettings.Default;
            float3 along = Forward; float reverse = 0; bool running = false;
            Assert.That(cache.Reuse(foot, along, reverse, running, settings), Is.False);
            Assert.That(cache.Reuse(foot, along, reverse, running, settings), Is.True);
            switch (changed)
            {
                case 0: foot.LiftoffRotation = quaternion.RotateY(.1f); break;
                case 1: foot.LandingRotation = quaternion.RotateY(.1f); break;
                case 2: along = new float3(1, 0, 0); break;
                case 3: reverse = .5f; break;
                case 4: running = true; break;
                case 5: settings.WalkToeDegrees += 1f; break;
                case 6: settings.WalkHeelDegrees += 1f; break;
                case 7: settings.ObstacleToeUpDegrees += 1f; break;
                case 8: settings.SwingPeak += .01f; break;
                case 9: settings.FootLengthHeightFraction += .01f; break;
                case 10: foot.Pivots.HasValue = 0; break;
                case 11: foot.Pivots.HeelOffsetInRoot.z -= .01f; break;
                case 12: foot.Pivots.ToeOffsetInRoot.z += .01f; break;
                case 13: foot.LiftoffAnkleCorrection.x += .01f; break;
            }
            Assert.That(cache.Reuse(foot, along, reverse, running, settings), Is.False, $"changed input {changed}");
            Assert.That(cache.Reuse(foot, along, reverse, running, settings), Is.True);
        }

        [Test]
        public void CapturedToeOffRollInvalidatesTheSecondSweptPose()
        {
            var cache = new UHPAObstacleSweepCache();
            var foot = FlatFoot(); var settings = UHPAGaitSettings.Default;
            cache.Reuse(foot, Forward, 0f, false, settings);
            foot.ObstacleLiftoffRoll = -.1f;
            Assert.That(cache.Reuse(foot, Forward, 0f, false, settings), Is.False);
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void AnyNonflatContactPlaneKeepsUsingUncachedClearance(int normal)
        {
            var cache = new UHPAObstacleSweepCache();
            var foot = FlatFoot(); var settings = UHPAGaitSettings.Default;
            cache.Reuse(foot, Forward, 0f, false, settings);
            float3 tilted = math.normalize(new float3(0, 1, .1f));
            if (normal == 0) foot.Normal = tilted;
            else if (normal == 1) foot.LiftoffNormal = tilted;
            else foot.LandingNormal = tilted;
            Assert.That(cache.Reuse(foot, Forward, 0f, false, settings), Is.False);
            Assert.That(cache.Reuse(foot, Forward, 0f, false, settings), Is.False);
            foot.Normal = foot.LiftoffNormal = foot.LandingNormal = Up;
            Assert.That(cache.Reuse(foot, Forward, 0f, false, settings), Is.False, "First flat frame rebuilds after sloping geometry.");
            Assert.That(cache.Reuse(foot, Forward, 0f, false, settings), Is.True);
        }
    }
}
