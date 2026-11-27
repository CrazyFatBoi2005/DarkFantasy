using DarkFantasy.FranksConveyor;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public sealed class NightCapturePresentationTests
    {
        [TestCase(0f, 1.02f)]
        [TestCase(.5f, -.10f)]
        [TestCase(1f, -1.22f)]
        public void WindowPullKeepsTheCaptiveCentredAndEndsBeyondTheJamb(float progress, float depth)
        {
            var shoulder = ConveyorLevel.WindowPullShoulder(1.02f, 1.22f, progress);
            Assert.That(shoulder.x, Is.EqualTo(depth).Within(.0001f));
            Assert.That(shoulder.z, Is.Zero);
            Assert.That(shoulder.y, Is.EqualTo(.055f));
        }

        [TestCase(-.1f, 0f)]
        [TestCase(0f, 0f)]
        [TestCase(.04f, .5f)]
        [TestCase(.08f, 1f)]
        [TestCase(5f, 1f)]
        public void ImpactBlacksOutTheCaptiveForTheEntireUnseenEscort(float sinceHit, float expected)
        {
            Assert.That(ConveyorLevel.NightKnockoutOpacity(sinceHit, .08f), Is.EqualTo(expected).Within(.0001f));
        }

        [TestCase(0f, 1f)]
        [TestCase(.3f, .5f)]
        [TestCase(.6f, 0f)]
        [TestCase(1f, 0f)]
        public void WakeStartsFullyBlackAtTheCageAndRevealsItOnce(float sinceArrival, float expected)
        {
            Assert.That(ConveyorLevel.NightWakeOpacity(sinceArrival, .6f), Is.EqualTo(expected).Within(.0001f));
        }
    }
}
