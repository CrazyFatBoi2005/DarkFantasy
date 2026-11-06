using NUnit.Framework;
using UHPA.Body;
using UHPA.Capabilities;
namespace UHPA.Tests
{
    public sealed class BodyCapabilityTests
    {
        [Test]
        public void OneLegLossRequiresCrawl()
        {
            var c = CapabilityResolver.Evaluate(new BodyState(LimbAvailability.All & ~LimbAvailability.LeftLeg, HandMask.None, 1));
            Assert.That(c.Motion, Is.EqualTo(BodyMotion.Crawl));
            Assert.That(c.RequiredHands, Is.EqualTo(HandMask.Both));
        }
        [Test]
        public void UnavailableHandCannotBeSupport()
        {
            var c = CapabilityResolver.Evaluate(new BodyState(LimbAvailability.RightLeg | LimbAvailability.RightArm, HandMask.None, 1));
            Assert.That(c.RequiredHands, Is.EqualTo(HandMask.Right));
        }
        [Test]
        public void NoLimbsReturnsExplicitUnsupportedState()
        {
            var c = CapabilityResolver.Evaluate(new BodyState(LimbAvailability.None, HandMask.None, 1));
            Assert.That(c.Motion, Is.EqualTo(BodyMotion.Unsupported));
            Assert.That(c.Reason, Is.Not.Empty);
        }
        [Test]
        public void AllNonemptyCombinationsHaveAnExplicitDisposition()
        {
            for (int mask = 1; mask < 16; mask++)
            {
                var c = CapabilityResolver.Evaluate(new BodyState((LimbAvailability)mask, HandMask.None, 1));
                Assert.That(c.Reason, Is.Not.Empty, "mask " + mask);
                if ((mask & 12) != 12)
                    Assert.That(c.Motion, Is.Not.EqualTo(BodyMotion.Walk));
            }
        }
    }
}
