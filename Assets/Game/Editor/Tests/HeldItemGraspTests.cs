using System.Linq;
using System.Reflection;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.Tests
{
    public sealed class HeldItemGraspTests
    {
        [Test]
        public void ThinHandleGraspCurlsFingertipBackTowardPalm()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity");
            try
            {
                var actor = scene.GetRootGameObjects().First(g => g.name == "Patrol_Zombie_90deg");
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var hands = actor.GetComponent<ItemHands>();
                typeof(ItemHands).GetMethod("Awake", flags).Invoke(hands, null);
                var item = actor.GetComponentInChildren<HeldItem>(true);
                var so = new UnityEditor.SerializedObject(item); so.FindProperty("gripContactRadius").floatValue = .008f;
                so.FindProperty("usePalmContact").boolValue = true; so.ApplyModifiedPropertiesWithoutUndo();
                typeof(ItemHands).GetMethod("Adopt", flags).Invoke(hands, new object[] { item });
                var grasp = actor.GetComponent<HeldItemGrasp>();
                typeof(HeldItemGrasp).GetMethod("Awake", flags).Invoke(grasp, null);
                var animator = actor.GetComponentInChildren<Animator>();
                var palm = animator.GetBoneTransform(HumanBodyBones.RightHand);
                Assert.That(palm.InverseTransformPoint(hands.RightSocket.position).y, Is.GreaterThan(.03f), "The ring belongs inside the palm, not behind the wrist.");
                Assert.That(Vector3.Distance(item.Grip.position, hands.RightSocket.position), Is.LessThan(.00001f));
                var middle = animator.GetBoneTransform(HumanBodyBones.RightIndexIntermediate);
                var tip = animator.GetBoneTransform(HumanBodyBones.RightIndexDistal);
                Vector3 extended = (tip.position - middle.position).normalized;
                Vector3 tipAxis = tip.InverseTransformDirection(extended);
                Vector3 palmNormal = Vector3.Cross(
                    animator.GetBoneTransform(HumanBodyBones.RightIndexProximal).position - palm.position,
                    animator.GetBoneTransform(HumanBodyBones.RightLittleProximal).position - palm.position).normalized;
                var thumb = animator.GetBoneTransform(HumanBodyBones.RightThumbDistal);
                float initialThumbDepth = Vector3.Dot(thumb.position - palm.position, palmNormal);
                grasp.Tick(1f);
                Assert.That(Vector3.Dot(thumb.position - palm.position, palmNormal) - initialThumbDepth,
                    Is.GreaterThan(.02f), "The ring thumb must oppose below the palm, not lie across its top.");
                float alignment = Vector3.Dot(extended, tip.TransformDirection(tipAxis));
                Assert.That(alignment, Is.LessThan(-.5f), "The fingertip must curl back around the handle instead of reversing its joint bend.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void GraspClosesWithoutAccumulationAndReleasesToAnimation()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity");
            try
            {
                var actor = scene.GetRootGameObjects().First(g => g.name == "Patrol_Zombie_90deg");
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var hands = actor.GetComponent<ItemHands>();
                typeof(ItemHands).GetMethod("Awake", flags).Invoke(hands, null);
                var item = actor.GetComponentInChildren<HeldItem>(true);
                var held = typeof(ItemHands).GetField("held", flags);
                held.SetValue(hands, item);
                var grasp = actor.GetComponent<HeldItemGrasp>();
                typeof(HeldItemGrasp).GetMethod("Awake", flags).Invoke(grasp, null);
                var animator = actor.GetComponentInChildren<Animator>();
                var finger = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
                Quaternion original = finger.localRotation;
                grasp.Tick(.11f);
                float partial = Quaternion.Angle(original, finger.localRotation);
                grasp.Tick(.11f);
                Quaternion closed = finger.localRotation;
                Assert.That(partial, Is.GreaterThan(1f));
                Assert.That(Quaternion.Angle(original, closed), Is.GreaterThan(partial));
                for (int i = 0; i < 120; i++) grasp.Tick(1f / 60f);
                Assert.That(Quaternion.Angle(closed, finger.localRotation), Is.LessThan(.05f));
                held.SetValue(hands, null);
                grasp.Tick(.09f);
                Assert.That(Quaternion.Angle(original, finger.localRotation), Is.LessThan(Quaternion.Angle(original, closed)));
                grasp.Tick(.1f);
                Assert.That(Quaternion.Angle(original, finger.localRotation), Is.LessThan(.05f));
                held.SetValue(hands, item);
                for (int i = 0; i < 30; i++) grasp.Tick(1f / 120f);
                Assert.That(Quaternion.Angle(closed, finger.localRotation), Is.LessThan(.05f));
                grasp.enabled = false;
                typeof(HeldItemGrasp).GetMethod("OnDisable", flags).Invoke(grasp, null);
                Assert.That(Quaternion.Angle(original, finger.localRotation), Is.LessThan(.05f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
