using DarkFantasy.UI;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public class ZombiePortraitTests
    {
        [Test]
        public void IdleAnimationChangesPoseAndBlinks()
        {
            Assert.That(ZombiePortrait.Frame(0f), Is.Not.EqualTo(ZombiePortrait.Frame(1f)));
            Assert.That(ZombiePortrait.Frame(3.5f), Does.Contain("(  -  )(  -  )"));
        }
        [Test]
        public void FramesKeepSameHeight()
        {
            Assert.That(ZombiePortrait.Frame(0f).Split('\n').Length, Is.EqualTo(45));
            Assert.That(ZombiePortrait.Frame(2f).Split('\n').Length, Is.EqualTo(45));
        }
        [Test]
        public void RevealCompletesWithoutChangingFinishedDrawing()
        {
            Assert.That(ZombiePortrait.Frame(0f, 0f), Is.Not.EqualTo(ZombiePortrait.Frame(0f, 1f)));
            Assert.That(ZombiePortrait.Frame(0f, 1f), Does.Contain("`--'========'========'"));
        }
    }
}
