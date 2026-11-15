using DarkFantasy.Skeleton;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public sealed class SkeletonRevivePoseTests
    {
        [Test]
        public void ReviveHoldsFortyPoseFramesAtEitherRenderCadence()
        {
            foreach (int renderFps in new[] { 60, 144 })
            {
                int changes = 0;
                float previous = -1f;
                for (int frame = 0; frame < SkeletonWorld.ReviveSeconds * renderFps; frame++)
                {
                    double elapsed = (double)frame / renderFps;
                    float pose = SkeletonRevivePose.SamplePoseSeconds(elapsed);
                    Assert.That(pose, Is.LessThanOrEqualTo(elapsed).And.GreaterThan(elapsed - .125d));
                    if (pose == previous) continue;
                    changes++;
                    previous = pose;
                }
                Assert.That(changes, Is.EqualTo(40));
            }
        }

        [Test]
        public void PoseCanStartAtZeroAndReachExactDockOnChannelEnd()
        {
            Assert.That(SkeletonRevivePose.SamplePoseSeconds(-.001), Is.Zero);
            Assert.That(SkeletonRevivePose.SamplePoseSeconds(.124), Is.Zero);
            Assert.That(SkeletonRevivePose.SamplePoseSeconds(.125), Is.EqualTo(.125f));
            Assert.That(SkeletonRevivePose.SamplePoseSeconds(SkeletonWorld.ReviveSeconds), Is.EqualTo(5f));
        }
    }
}
