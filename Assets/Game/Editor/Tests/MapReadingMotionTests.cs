using DarkFantasy.Map;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public sealed class MapReadingMotionTests
    {
        [Test]
        public void Opening_LocksImmediatelyButScreenWaitsForUnfolding()
        {
            var motion = new MapReadingMotion(); motion.SetReading(true);
            Assert.IsTrue(motion.Requested); Assert.IsFalse(motion.ScreenReady);
            motion.Step(.64f, .65f, .35f); Assert.IsFalse(motion.ScreenReady);
            motion.Step(.02f, .65f, .35f); Assert.IsTrue(motion.ScreenReady);
        }
        [Test]
        public void Close_HidesScreenImmediatelyWhilePaperCanFold()
        {
            var motion = new MapReadingMotion(); motion.SetReading(true, true); motion.SetReading(false);
            Assert.IsFalse(motion.Requested); Assert.IsFalse(motion.ScreenReady);
            Assert.AreEqual(1f, motion.Progress);
            motion.Step(.36f, .65f, .35f); Assert.AreEqual(0f, motion.Progress);
        }
        [Test]
        public void Damage_CancelsAtEveryPhase()
        {
            foreach (float time in new[] { .03f, .2f, .4f, .6f, .8f })
            {
                var motion = new MapReadingMotion(); motion.SetReading(true); motion.Step(time, .65f, .35f);
                motion.SetReading(false, true);
                Assert.IsFalse(motion.ScreenReady); Assert.AreEqual(0f, motion.Progress);
            }
        }
        [Test]
        public void Reopening_ReversesFromCurrentProgress()
        {
            var motion = new MapReadingMotion(); motion.SetReading(true, true); motion.SetReading(false);
            motion.Step(.1f, .65f, .35f); float before = motion.Progress;
            motion.SetReading(true); Assert.AreEqual(before, motion.Progress);
            motion.Step(.65f, .65f, .35f); Assert.IsTrue(motion.ScreenReady);
        }
        [Test]
        public void Transition_IsIndependentOfFrameRate()
        {
            foreach (int frames in new[] { 15, 30, 60, 144 })
            {
                float progress = 0;
                for (int i = 0; i < frames; i++) progress = MapReadingMotion.Advance(progress, true, .5f / frames, .65f, .35f);
                Assert.That(progress, Is.EqualTo(.5f / .65f).Within(.00001f));
            }
        }
        [Test]
        public void InvalidDeltaCannotCorruptProgress()
        {
            Assert.AreEqual(.4f, MapReadingMotion.Advance(.4f, true, float.NaN, .65f, .35f));
            Assert.AreEqual(.4f, MapReadingMotion.Advance(.4f, false, -1f, .65f, .35f));
            Assert.AreEqual(1f, MapReadingMotion.Advance(.9f, true, 20f, .65f, .35f));
            Assert.AreEqual(0f, MapReadingMotion.Advance(.1f, false, 20f, .65f, .35f));
        }
        [Test]
        public void Folds_AreSequentialAndStayClosedDuringLift()
        {
            Assert.AreEqual(0f, MapReadingMotion.Segment(.15f, .18f, .33f));
            Assert.AreEqual(1f, MapReadingMotion.Segment(.4f, .18f, .33f));
            Assert.AreEqual(0f, MapReadingMotion.Segment(.3f, .33f, .48f));
            Assert.AreEqual(1f, MapReadingMotion.Segment(.6f, .33f, .48f));
        }
    }
}
