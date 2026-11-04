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