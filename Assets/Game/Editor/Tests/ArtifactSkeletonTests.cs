using NUnit.Framework;
using DarkFantasy.Skeleton;

namespace DarkFantasy.EditorTests
{
    public sealed class ArtifactSkeletonTests
    {
        [Test] public void PreflightDoesNotChangePartsAndSupportsPartialBody()
        {
            var s = new SkeletonAssemblyState(); s.RegisterBody(1); s.RegisterPart(3,1,SkeletonSlot.Skull); s.RegisterPart(4,1,SkeletonSlot.LeftArm);
            Assert.That(ArtifactSkeletonDisassembly.HasDetachableParts(s,1),Is.True);
            Assert.That(s.Get(3).Revision,Is.Zero); Assert.That(s.Get(3).Location,Is.EqualTo(PartLocation.Installed));
            s.Detach(3,0); Assert.That(ArtifactSkeletonDisassembly.HasDetachableParts(s,1),Is.True);
            s.Detach(4,0); Assert.That(ArtifactSkeletonDisassembly.HasDetachableParts(s,1),Is.False);
            Assert.That(ArtifactSkeletonDisassembly.HasDetachableParts(s,99),Is.False);
        }
    }
}
