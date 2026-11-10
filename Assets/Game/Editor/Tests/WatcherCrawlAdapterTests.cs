using DarkFantasy.Locomotion;
using DarkFantasy.Stealth;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    // The pure rules of the Watcher crawl adapter. The scene run is WatcherCrawlSliceTests.
    public sealed class WatcherCrawlAdapterTests
    {
        [TestCase(false, false, 0)]
        [TestCase(true, false, 1)]   // lowered capsule that cannot stand up still crawls
        [TestCase(false, true, 1)]   // raw Ctrl passes through, so UHPA (not the game) refuses full hands
        [TestCase(true, true, 1)]
        public void CrawlRequestPassesThrough(bool sneakRequested, bool intent, int expected)
        {
            Assert.AreEqual(expected, WatcherUhpaLocomotion.CrawlRequest(sneakRequested, intent));
        }

        [TestCase(0, false, 0, 0)]
        [TestCase(1, false, 1, 0)]   // one-handed item: right hand, left palm stays free
        [TestCase(2, false, 1, 1)]   // two-handed item: both hands
        [TestCase(0, true, 1, 1)]    // throw/carry arm layers own both arms
        public void HandFlagsFollowItemHands(int handCount, bool actionArms, int right, int left)
        {
            WatcherUhpaLocomotion.HandFlags(handCount, actionArms, out byte r, out byte l);
            Assert.AreEqual(right, r);
            Assert.AreEqual(left, l);
        }

        [Test]
        public void HandFlagsAgreeWithTheGameCrawlRule()
        {
            // StealthTarget refuses at two occupied hands; the flags UHPA refuses on are the same two hands.
            for (int hands = 0; hands <= 2; hands++)
            {
                WatcherUhpaLocomotion.HandFlags(hands, false, out byte r, out byte l);
                Assert.AreEqual(!StealthTarget.CanCrawl(hands), r != 0 && l != 0, "hands=" + hands);
            }
        }

        [TestCase(1f, .3f, .3f)]
        [TestCase(.2f, .3f, .2f)]
        [TestCase(1f, 0f, 0f)]
        [TestCase(1f, -1f, 0f)]
        public void SpeedCapNeverRaisesAndNeverGoesNegative(float speed, float cap, float expected)
        {
            Assert.That(WatcherUhpaLocomotion.ClampSpeed(speed, cap), Is.EqualTo(expected).Within(1e-6f));
        }
    }
}
