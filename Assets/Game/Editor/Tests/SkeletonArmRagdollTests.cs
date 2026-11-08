using DarkFantasy.Skeleton;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class SkeletonArmRagdollTests
    {
        [Test] public void FingerAndHandInfluencesMergeWithoutLosingWeight()
        {
            var source = new BoneWeight { weight0 = .4f, weight1 = .3f, weight2 = .2f, weight3 = .1f };
            var result = SkeletonArmRagdoll.RemapWeight(source, 2, 2, 1, 0);
            Assert.AreEqual(2, result.boneIndex0);
            Assert.AreEqual(.7f, result.weight0, .00001f);
            Assert.AreEqual(1, result.boneIndex1);
            Assert.AreEqual(.2f, result.weight1, .00001f);
            Assert.AreEqual(0, result.boneIndex2);
            Assert.AreEqual(.1f, result.weight2, .00001f);
            Assert.AreEqual(1f, result.weight0 + result.weight1 + result.weight2, .00001f);
        }
        [Test] public void UnweightedVertexFallsBackToUpperArm()
        {
            var result = SkeletonArmRagdoll.RemapWeight(default, 0, 1, 2, 0);
            Assert.AreEqual(0, result.boneIndex0);
            Assert.AreEqual(1f, result.weight0);
        }
        [Test] public void NetworkSnapshotDetectsWristMotionWithoutMovingRoot()
        {
            var before = new SkeletonPartSnapshot { Slot = SkeletonSlot.RightArm, Rotation = Quaternion.identity,
                ForearmRotation = Quaternion.identity, HandRotation = Quaternion.identity };
            var after = before;
            Assert.IsTrue(before.Equals(after));
            after.HandRotation = Quaternion.Euler(0, 20, 0);
            Assert.IsFalse(before.Equals(after));
            Assert.IsTrue(default(SkeletonPartSnapshot).Equals(default(SkeletonPartSnapshot)));
        }
    }
}
