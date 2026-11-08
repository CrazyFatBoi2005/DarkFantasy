using DarkFantasy.Items;
using NUnit.Framework;
namespace DarkFantasy.EditorTests
{
    public class ArtifactCarryTests
    {
        [Test] public void CompetingClaimAndStaleTransferCannotDuplicateCarrier()
        {
            var registry = new ArtifactCarryRegistry(); Assert.IsTrue(registry.Register(10)); Assert.IsTrue(registry.Register(11));
            Assert.IsTrue(registry.Take(10, 100, 1)); Assert.IsFalse(registry.Take(10, 101, 1));
            Assert.IsFalse(registry.Take(11, 100, 1)); Assert.IsFalse(registry.Transfer(10, 100, 101, 1));
            Assert.IsTrue(registry.Transfer(10, 100, 101, 2)); Assert.IsFalse(registry.IsHolder(10,100,2)); Assert.IsTrue(registry.IsHolder(10,101,3));
        }
        [Test] public void ReleaseIsExactlyOnceAndPreservesInstance()
        {
            var registry = new ArtifactCarryRegistry(); registry.Register(9); registry.Take(9, 2, 1);
            Assert.IsTrue(registry.Release(9,2,2)); Assert.IsFalse(registry.Release(9,2,2));
            Assert.IsTrue(registry.TryGet(9,out var entry)); Assert.AreEqual(3,entry.Revision); Assert.AreEqual(ArtifactCarryRegistry.Nobody,entry.Carrier);
            Assert.IsTrue(registry.Take(9,3,3)); registry.Remove(9); Assert.IsFalse(registry.HasItem(3));
        }
        [Test] public void TransferCannotStealOccupiedHand()
        {
            var registry = new ArtifactCarryRegistry(); registry.Register(1); registry.Register(2); registry.Take(1,10,1); registry.Take(2,20,1);
            Assert.IsFalse(registry.Transfer(1,10,20,2)); Assert.IsTrue(registry.IsHolder(1,10,2)); Assert.IsTrue(registry.IsHolder(2,20,2));
        }
    }
}
