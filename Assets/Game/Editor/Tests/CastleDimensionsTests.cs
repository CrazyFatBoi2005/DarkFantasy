using DarkFantasy.Castle;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    /// <summary>The obstacle sizes are functions of the measured player capabilities. These tests pin the rules, not the numbers.</summary>
    public class CastleDimensionsTests
    {
        private static PlayerCapabilities[] Bodies()
        {
            var fallback = PlayerCapabilities.Fallback;
            var tall = fallback; tall.StandingHeight = 2.2f; tall.Radius = .4f; tall.WalkSpeed = 2.4f; tall.SprintSpeed = 4.4f; tall.TakeoffSpeed = 6.5f; tall.EyeHeight = 2.0f;
            var small = fallback; small.StandingHeight = 1.4f; small.Radius = .25f; small.WalkSpeed = 1.4f; small.SprintSpeed = 2.6f; small.TakeoffSpeed = 4.8f; small.EyeHeight = 1.25f;
            var weakThrow = fallback; weakThrow.ThrowSpeed = 7f;
            return new[] { fallback, tall, small, weakThrow };
        }

        [Test]
        public void EveryTestBodyIsSane()
        {
            foreach (var body in Bodies()) Assert.IsTrue(body.IsSane);
            Assert.IsTrue(PlayerCapabilities.Fallback.IsSane);
        }

        [Test]
        public void TheGapCannotBeWalkedButCanBeJumped()
        {
            foreach (var body in Bodies())
            {
                float gap = CastleDimensions.GapWidth(body);
                Assert.Greater(gap, 2f * body.Radius, "Wider than the capsule: it cannot be shuffled across");
                Assert.Less(gap, System.Math.Max(CastleDimensions.JumpRangeWalk(body), .9f * CastleDimensions.JumpRangeSprint(body)), "A jump clears it");
                Assert.Less(gap, CastleDimensions.JumpRangeSprint(body));
                Assert.Greater(gap, CastleDimensions.RunAcross(body), "Wider than a sprint can carry the body without a jump");
                Assert.Greater(CastleDimensions.PitDepth(body), CastleDimensions.JumpApex(body) * 2f, "Falling in is unmistakable");
                Assert.GreaterOrEqual(CastleDimensions.RunUp(body), 3f);
            }
        }

        [Test]
        public void TheBeamBlocksStandingAndLetsACrouchPass()
        {
            foreach (var body in Bodies())
            {
                float crouched = CastleDimensions.CrouchedHeight(body), clearance = CastleDimensions.CrouchClearance(body);
                Assert.Less(crouched, body.StandingHeight);
                Assert.Greater(clearance, crouched + .05f, "A crouched capsule fits with margin");
                Assert.Less(clearance, body.StandingHeight - .1f, "A standing capsule does not");
                Assert.GreaterOrEqual(CastleDimensions.CrouchPassageLength(body), 3f);
            }
        }

        [Test]
        public void TheThrowTargetNeedsARealChargedThrow()
        {
            foreach (var body in Bodies())
            {
                float distance = CastleDimensions.TargetDistance(body), h = CastleDimensions.TargetHeight;
                Assert.Greater(CastleDimensions.ThrowRange(body, 1f, h), distance, "A full throw reaches the target");
                Assert.Less(CastleDimensions.ThrowRange(body, CastleDimensions.MinimumThrowPower, h), distance, "The weakest throw falls short");
                Assert.Greater(distance, 1.5f * CastleDimensions.ThrowRange(body, CastleDimensions.MinimumThrowPower, h), "Well beyond a tap: a charge is needed");
                Assert.IsTrue(float.IsFinite(distance) && distance > 1f);
            }
        }

        [Test]
        public void TheSecretLedgeNeedsAJumpAndAllowsOne()
        {
            foreach (var body in Bodies())
            {
                float ledge = CastleDimensions.SecretLedgeHeight(body);
                Assert.Greater(ledge, body.StepHeight, "Cannot be walked onto");
                Assert.Less(ledge, CastleDimensions.JumpApex(body), "Can be jumped onto");
            }
        }

        [Test]
        public void ThrowRangeGrowsWithPower()
        {
            var body = PlayerCapabilities.Fallback;
            float last = 0f;
            for (float power = .3f; power <= 1f; power += .1f)
            {
                float range = CastleDimensions.ThrowRange(body, power, CastleDimensions.TargetHeight);
                Assert.Greater(range, last); last = range;
            }
        }

        [Test]
        public void WatcherSweepStaysInsideItsAmplitudeAndRepeats()
        {
            for (double t = 0; t < 30; t += .37)
            {
                float yaw = DarkFantasy.Castle.TutorialWatcher.YawAt(t, 9f, 55f, 0f);
                Assert.LessOrEqual(System.Math.Abs(yaw), 55.001f);
                Assert.AreEqual(yaw, DarkFantasy.Castle.TutorialWatcher.YawAt(t + 9.0, 9f, 55f, 0f), .01f, "The server and a client agree one period later too");
            }
            Assert.AreEqual(0f, DarkFantasy.Castle.TutorialWatcher.YawAt(0, 9f, 55f, 0f), .001f);
        }
    }
}
