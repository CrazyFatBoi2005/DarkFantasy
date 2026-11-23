using System.Linq;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public sealed class FenceSequenceTests
    {
        [Test]
        public void AStyleCanUseOneSectionPrefab()
        {
            CollectionAssert.AreEqual(new[] { 0, 0, 0 }, FenceSequence.Choose(1, 3, 42));
        }

        [TestCase(2)] [TestCase(7)] [TestCase(8)]
        public void NoAdjacentRepeatIncludingBagBoundary(int bankSize)
        {
            for (int seed = 0; seed < 100; seed++)
            {
                var s = FenceSequence.Choose(bankSize, 513, seed);
                for (int i = 1; i < s.Length; i++) Assert.AreNotEqual(s[i - 1], s[i]);
            }
        }
        [Test]
        public void FullBagsContainEveryVariantAndExtensionKeepsPrefix()
        {
            var first = FenceSequence.Choose(8, 31, 42);
            var extended = FenceSequence.Choose(8, 256, 42);
            CollectionAssert.AreEqual(first, extended.Take(first.Length));
            for (int i = 0; i < extended.Length; i += 8)
                Assert.AreEqual(8, extended.Skip(i).Take(8).Distinct().Count());
            Assert.IsFalse(extended.Take(8).SequenceEqual(extended.Skip(8).Take(8)));
        }
    }
}
