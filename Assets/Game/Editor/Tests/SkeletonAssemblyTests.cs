using DarkFantasy.Skeleton;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public sealed class SkeletonAssemblyTests
    {
        private SkeletonAssemblyState Make()
        {
            var state = new SkeletonAssemblyState();
            for (ulong body = 1; body <= 3; body++)
            {
                state.RegisterBody(body);
                for (int slot = 0; slot < 3; slot++) Assert.IsTrue(state.RegisterPart(body * 10 + (ulong)slot, body, (SkeletonSlot)slot));
            }
            return state;
        }
        [Test] public void NoLegSlotAndNoDuplicateRegistration()
        {
            var s = Make(); Assert.IsFalse(s.RegisterPart(99, 1, (SkeletonSlot)3));
            Assert.IsFalse(s.RegisterPart(99, 1, SkeletonSlot.Skull)); Assert.IsFalse(s.RegisterPart(10, 2, SkeletonSlot.Skull));
        }
        [Test] public void SkullSelfAssemblyRequiresFreeSkullNotHands()
        {
            var s = Make(); s.Detach(10, 0); s.Detach(11, 0); s.Detach(12, 0);
            Assert.IsFalse(s.CanWalk(1)); Assert.IsTrue(s.Install(10, 1, 1, 1, true)); Assert.IsTrue(s.CanWalk(1));
        }
        [Test] public void CompetingTakeAndStaleMessageCannotDuplicate()
        {
            var s = Make(); s.Detach(11, 0); Assert.IsTrue(s.Take(11, 1, 2));
            Assert.IsFalse(s.Take(11, 1, 3)); Assert.IsFalse(s.Drop(11, 1, 2));
            Assert.AreEqual((ulong)2, s.Get(11).Target);
        }
        [Test] public void CarriedSkullCannotSelfAttachOrBeStolen()
        {
            var s = Make(); s.Detach(10, 0); s.Take(10, 1, 2);
            Assert.IsFalse(s.Install(10, 2, 1, 1, true)); Assert.IsFalse(s.Install(10, 2, 3, 1, false));
            Assert.IsTrue(s.Install(10, 2, 2, 1, false));
        }
        [Test] public void ForeignArmKeepsIdentityAndRejectsOccupiedSlot()
        {
            var s = Make(); s.Detach(11, 0); s.Take(11, 1, 3);
            Assert.IsFalse(s.Install(11, 2, 3, 2, false)); s.Detach(21, 0);
            Assert.IsTrue(s.Install(11, 2, 3, 2, false)); Assert.AreEqual((ulong)1, s.Get(11).OriginalBody);
            Assert.AreEqual((ulong)11, s.Installed(2, SkeletonSlot.LeftArm).Id);
        }
        [Test] public void ArmCapacityAndDisconnectRelease()
        {
            var s = Make(); s.Detach(11, 0);
            Assert.IsTrue(SkeletonAssemblyState.CanCarry(s.ArmCount(1), 1));
            Assert.IsFalse(SkeletonAssemblyState.CanCarry(s.ArmCount(1), 2));
            s.Take(11, 1, 2); s.DisconnectCarrier(2);
            Assert.AreEqual(PartLocation.World, s.Get(11).Location); Assert.AreEqual(3u, s.Get(11).Revision);
        }
    }
}
