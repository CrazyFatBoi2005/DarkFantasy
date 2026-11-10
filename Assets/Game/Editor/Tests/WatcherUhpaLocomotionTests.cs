using DarkFantasy.Locomotion;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public class WatcherUhpaLocomotionTests
    {
        [TestCase(true, false, false, true)]
        [TestCase(false, false, false, false)]
        [TestCase(true, true, false, false)]
        [TestCase(true, false, true, false)]
        public void UnsupportedStatesReleasePose(bool grounded, bool crawling, bool physics, bool expected)
        {
            Assert.AreEqual(expected, WatcherUhpaLocomotion.CanUseUhpa(grounded, crawling, physics));
        }
    }
}
