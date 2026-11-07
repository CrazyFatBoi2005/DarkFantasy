using DarkFantasy.Locomotion;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public class WatcherUhpaLocomotionTests
    {
        [TestCase(true, false, false, false, true)]
        [TestCase(false, false, false, false, false)]
        [TestCase(true, true, false, false, false)]
        [TestCase(true, false, true, false, false)]
        [TestCase(true, false, false, true, false)]
        public void UnsupportedStatesReleasePose(bool grounded, bool crawling, bool carrying, bool physics, bool expected)
        {
            Assert.AreEqual(expected, WatcherUhpaLocomotion.CanUseUhpa(grounded, crawling, carrying, physics));
        }
    }
}
