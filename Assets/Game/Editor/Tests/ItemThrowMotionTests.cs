using System.Linq;
using System.Reflection;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.Tests
{
    public sealed class ItemThrowMotionTests
    {
        [Test]
        public void AimRaisesHandAndReleaseOpensFingersAtLaunchThenRestoresArm()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity");
            try
            {
                var actor = scene.GetRootGameObjects().First(g => g.name == "Patrol_Zombie_90deg");
                actor.transform.position += Vector3.one * 100f;
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var hands = actor.GetComponent<ItemHands>();
                typeof(ItemHands).GetMethod("Awake", flags).Invoke(hands, null);
                var item = actor.GetComponentInChildren<HeldItem>(true);
                typeof(ItemHands).GetField("held", flags).SetValue(hands, item);
                var eye = new GameObject("Test eye"); eye.transform.SetParent(actor.transform);
                eye.transform.position = actor.transform.position + Vector3.up * 1.5f;
                var camera = eye.AddComponent<Camera>();
                typeof(ItemHands).GetField("lens", flags).SetValue(hands, camera);
                var motion = actor.GetComponent<ItemThrowMotion>();
                typeof(ItemThrowMotion).GetMethod("Awake", flags).Invoke(motion, null);
                var grasp = actor.GetComponent<HeldItemGrasp>();
                typeof(HeldItemGrasp).GetMethod("Awake", flags).Invoke(grasp, null);
                var animator = actor.GetComponentInChildren<Animator>();
                var upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                var lower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                var finger = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
                var torso = (Transform)typeof(ItemThrowMotion).GetField("torso", flags).GetValue(motion);
                Quaternion originalTorso = torso.localRotation;
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                Quaternion originalHead = head.rotation;
                float originalShoulderDepth = Vector3.Dot(upper.position - actor.transform.position, actor.transform.forward);
                Quaternion originalUpper = upper.localRotation, originalFinger = finger.localRotation;
                var freeUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                var freeHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                Quaternion originalFreeUpper = freeUpper.localRotation;
                Vector3 originalFreePosition = freeHand.position;
                float originalHeight = hand.position.y;
                float a = Vector3.Distance(upper.position, lower.position), b = Vector3.Distance(lower.position, hand.position);
                typeof(ItemHands).GetMethod("BeginPress", flags).Invoke(hands, null);
                for (int i = 0; i < 20; i++) { motion.Tick(1f / 60f); grasp.Tick(1f / 60f); }
                Assert.That(hand.position.y, Is.GreaterThan(originalHeight + .1f));
                Assert.That(Vector3.Dot(freeHand.position - originalFreePosition, actor.transform.forward), Is.GreaterThan(.08f));
                Vector3 aimedFreePosition = freeHand.position;
                Quaternion aimedFreeUpper = freeUpper.localRotation;
                Assert.That(Quaternion.Angle(originalTorso, torso.localRotation), Is.GreaterThan(15f));
                Assert.That(Vector3.Dot(upper.position - actor.transform.position, actor.transform.forward),
                    Is.LessThan(originalShoulderDepth - .01f), "Throwing shoulder must retract.");
                Assert.That(Quaternion.Angle(originalHead, head.rotation), Is.LessThan(.1f), "Aim must not turn the gaze.");
                Vector3 forearm = (hand.position - lower.position).normalized;
                Vector3 fingers = (animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal).position - hand.position).normalized;
                Assert.That(Vector3.Dot(forearm, fingers), Is.GreaterThan(.85f), "Wrist must follow the forearm.");
                Assert.That(Vector3.Distance(upper.position, lower.position), Is.EqualTo(a).Within(.0001f));
                Assert.That(Vector3.Distance(lower.position, hand.position), Is.EqualTo(b).Within(.0001f));
                typeof(ItemHands).GetMethod("CancelCharge", flags).Invoke(hands, null);
                Assert.That(motion.BeginThrow(.65f), Is.True);
                motion.Tick(.1f); grasp.Tick(.1f);
                Assert.That(hands.Held, Is.SameAs(item), "No release before the forward stroke.");
                motion.Tick(.081f); grasp.Tick(.081f);
                Assert.That(hands.Held, Is.Null);
                Assert.That(motion.OpenFraction, Is.EqualTo(1f));
                Assert.That(Vector3.Dot(freeHand.position - aimedFreePosition, actor.transform.forward), Is.LessThan(-.08f));
                Assert.That(Quaternion.Angle(aimedFreeUpper, freeUpper.localRotation), Is.GreaterThan(30f));
                Assert.That(Quaternion.Angle(originalFinger, finger.localRotation), Is.LessThan(.05f));
                float speed = item.GetComponent<Rigidbody>().linearVelocity.magnitude;
                Assert.That(speed, Is.EqualTo(hands.MaximumThrowSpeed * .65f).Within(.001f));
                for (int i = 0; i < 60; i++) { motion.Tick(1f / 60f); grasp.Tick(1f / 60f); }
                Assert.That(motion.IsThrowing, Is.False);
                Assert.That(Quaternion.Angle(originalFreeUpper, freeUpper.localRotation), Is.LessThan(.05f));
                Assert.That(Quaternion.Angle(originalTorso, torso.localRotation), Is.LessThan(.05f));
                Assert.That(Quaternion.Angle(originalUpper, upper.localRotation), Is.LessThan(.05f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}