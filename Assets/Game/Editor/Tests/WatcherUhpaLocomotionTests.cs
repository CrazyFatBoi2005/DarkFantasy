using DarkFantasy.Locomotion;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public class WatcherUhpaLocomotionTests
    {
        [TestCase(true, false, true)]
        [TestCase(false, false, false)]
        [TestCase(true, true, false)]
        public void UnsupportedStatesReleasePose(bool grounded, bool physics, bool expected)
        {
            Assert.AreEqual(expected, WatcherUhpaLocomotion.CanUseUhpa(grounded, physics));
        }
    }
}
