using System.Linq;
using System.Reflection;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class SkeletonGripTests
    {
        [Test] public void LeftOnlyGripPreservesItemScaleAndDroppingClearsHands()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/Tests/SkeletonAssemblyLab.unity");
            try
            {
                var actor = scene.GetRootGameObjects().Single(g => g.name == "Skeleton A");
                var hands = actor.GetComponent<ItemHands>();
                var flags = BindingFlags.NonPublic | BindingFlags.Instance;
                typeof(ItemHands).GetMethod("Awake", flags).Invoke(hands, null);
                var animator = actor.GetComponentInChildren<Animator>();
                var left = animator.GetBoneTransform(HumanBodyBones.LeftHand).Find("ItemSocket_L");
                var right = animator.GetBoneTransform(HumanBodyBones.RightHand).Find("ItemSocket_R");
                Assert.Less(Vector3.Distance(left.lossyScale, right.lossyScale), .001f);
                var item = actor.GetComponentInChildren<HeldItem>(true);
                Vector3 originalScale = item.transform.lossyScale;
                hands.SetSkeletonCapacity(1, left);
                typeof(ItemHands).GetMethod("Adopt", flags).Invoke(hands, new object[] { item });
                Assert.AreEqual(item, hands.Held);
                Assert.IsTrue(item.transform.IsChildOf(left));
                Assert.Less(Vector3.Distance(originalScale, item.transform.lossyScale), .001f, "Bone scale must not inflate carried items.");
                var grasp = actor.GetComponent<HeldItemGrasp>();
                typeof(HeldItemGrasp).GetMethod("Awake", flags).Invoke(grasp, null);
                var rightFinger = animator.GetBoneTransform(HumanBodyBones.RightIndexIntermediate);
                var leftFinger = animator.GetBoneTransform(HumanBodyBones.LeftIndexIntermediate);
                Quaternion rightBefore = rightFinger.localRotation, leftBefore = leftFinger.localRotation;
                grasp.Tick(1);
                Assert.Less(Quaternion.Angle(rightBefore, rightFinger.localRotation), .01f);
                Assert.Greater(Quaternion.Angle(leftBefore, leftFinger.localRotation), .1f);
                hands.SetSkeletonCapacity(0, left);
                Assert.IsNull(hands.Held); Assert.IsFalse(item.IsHeld);
                Assert.IsNull(item.transform.parent);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
