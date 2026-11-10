using DarkFantasy.Skeleton;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public sealed class SkeletonControlRouteTests
    {
        [TestCase(1ul, 1ul, 1ul, false)]
        [TestCase(1ul, 2ul, 2ul, true)]
        [TestCase(2ul, 1ul, 1ul, true)]
        [TestCase(1ul, 2ul, 3ul, true)]
        [TestCase(2ul, 3ul, 1ul, true)]
        [TestCase(3ul, 1ul, 2ul, true)]
        public void OriginalBodyAndOwnCameraStayIndependent(ulong player, ulong camera, ulong resident, bool foreign)
        {
            var route = SkeletonControlRoute.Resolve(player, PartLocation.Installed, camera, resident, true, true);
            Assert.AreEqual(player, route.ActionBody);
            Assert.AreEqual(camera, route.CameraBody);
            Assert.AreEqual(resident, route.ReferencePlayer);
            Assert.AreEqual(foreign, route.IsForeign);
            Assert.IsTrue(route.CanAct);
        }
        [TestCase(PartLocation.World)]
        [TestCase(PartLocation.Carried)]
        public void FreeOrCarriedOwnSkullBlocksActionsEvenWithResidentHead(PartLocation location)
        {
            var route = SkeletonControlRoute.Resolve(1, location, 2, 3, true, true);
            Assert.IsFalse(route.CanAct); Assert.AreEqual(0ul, route.CameraBody);
        }
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(false, false)]
        public void EitherDisconnectedParticipantBlocksActions(bool owner, bool resident)
        {
            Assert.IsFalse(SkeletonControlRoute.Resolve(1, PartLocation.Installed, 2, 2, owner, resident).CanAct);
            Assert.IsTrue(SkeletonControlRoute.Resolve(1, PartLocation.Installed, 2, 2, true, true).CanAct);
        }
        [Test] public void HeadlessOriginalBodyCannotAct()
            => Assert.IsFalse(SkeletonControlRoute.Resolve(1, PartLocation.Installed, 2, 0, true, true).CanAct);
        [Test] public void ReleaseOnlyOwnInstalledSkullIncludingForeignBody()
        {
            var state = new SkeletonAssemblyState(); state.RegisterBody(1); state.RegisterBody(2);
            state.RegisterPart(3, 1, SkeletonSlot.Skull); state.RegisterPart(4, 1, SkeletonSlot.LeftArm);
            Assert.IsTrue(SkeletonAssemblyState.CanReleaseOwnSkull(state.Get(3), 1));
            Assert.IsFalse(SkeletonAssemblyState.CanReleaseOwnSkull(state.Get(3), 2));
            Assert.IsFalse(SkeletonAssemblyState.CanReleaseOwnSkull(state.Get(4), 1));
            state.Detach(3, 0);
            Assert.IsFalse(SkeletonAssemblyState.CanReleaseOwnSkull(state.Get(3), 1));
            Assert.IsTrue(state.Install(3, 1, 1, 2, true));
            Assert.IsTrue(SkeletonAssemblyState.CanReleaseOwnSkull(state.Get(3), 1));
            state.Detach(3, 2); state.RegisterPart(6, 2, SkeletonSlot.Skull); state.RegisterPart(7, 2, SkeletonSlot.LeftArm);
            Assert.IsTrue(state.Take(3, 3, 2));
            Assert.IsFalse(SkeletonAssemblyState.CanReleaseOwnSkull(state.Get(3), 1));
        }
        [Test] public void EitherHeadChangingInvalidatesQueuedAction()
        {
            var stamp = new SkeletonRouteStamp { OwnSkullRevision = 1, ResidentSkull = 6, ResidentSkullRevision = 2 };
            var next = stamp; Assert.IsTrue(stamp.Equals(next));
            next.OwnSkullRevision++; Assert.IsFalse(stamp.Equals(next));
            next = stamp; next.ResidentSkullRevision++; Assert.IsFalse(stamp.Equals(next));
            next = stamp; next.ResidentSkull = 9; Assert.IsFalse(stamp.Equals(next));
        }
    }
}
