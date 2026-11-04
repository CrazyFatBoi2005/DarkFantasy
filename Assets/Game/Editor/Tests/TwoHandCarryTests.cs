using System.Linq;
using System.Reflection;
using DarkFantasy.Items;
using DarkFantasy.Characters;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.Tests
{
    public sealed class TwoHandCarryTests
    {
        [TestCase(1, false, false, true)]
        [TestCase(2, false, true, false)]
        [TestCase(2, true, false, false)]
        [TestCase(2, true, true, true)]
        public void CarryPermissionRequiresHeavyAbilityAndBothGrips(int hands, bool ability, bool grips, bool expected)
            => Assert.That(ItemHands.CanCarry(hands, ability, grips), Is.EqualTo(expected));

        [Test]
        public void HeavyCarryUsesBothHandsRejectsThrowAndOnlyPlacesInClearSupportedSpace()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity");
            GameObject floor = null, blocker = null;
            try
            {
                var actor = scene.GetRootGameObjects().First(g => g.name == "Player");
                actor.transform.position = new Vector3(500f, 10f, 500f); actor.transform.rotation = Quaternion.identity;
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var hands = actor.GetComponent<ItemHands>();
                typeof(ItemHands).GetMethod("Awake", flags).Invoke(hands, null);
                var carry = actor.GetComponent<TwoHandCarry>();
                typeof(TwoHandCarry).GetMethod("Awake", flags).Invoke(carry, null);
                var item = scene.GetRootGameObjects().First(g => g.name == "Heavy_Practice_Crate").GetComponent<HeldItem>();
                var stats = actor.GetComponent<HeroStats>();
                stats.CanLiftHeavyObjects = false;
                var equip = typeof(ItemHands).GetMethod("EquipForPreview", flags);
                Assert.That(equip.Invoke(hands, new object[] { item }), Is.False);
                Assert.That(item.IsHeld, Is.False);
                stats.CanLiftHeavyObjects = true;
                Assert.That(equip.Invoke(hands, new object[] { item }), Is.True);
                for (int i = 0; i < 60; i++) carry.Tick(1f / 60f);
                var animator = actor.GetComponentInChildren<Animator>();
                var right = animator.GetBoneTransform(HumanBodyBones.RightHand);
                var left = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                Assert.That(Vector3.Distance(right.position, item.Grip.position), Is.LessThan(.015f));
                Assert.That(Vector3.Distance(left.position, item.SecondaryGrip.position), Is.LessThan(.015f));
                Assert.That(item.GetComponent<Rigidbody>().isKinematic, Is.True);
                Assert.That(hands.Throw(), Is.False);
                Assert.That(actor.GetComponent<ItemThrowMotion>().BeginThrow(.8f), Is.False);
                floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.transform.position = new Vector3(500f, 9.9f, 501.3f);
                floor.transform.localScale = new Vector3(3f, .2f, 3f);
                var eye = hands.OwnerViewCamera;
                eye.transform.position = actor.transform.position + Vector3.up * 1.5f;
                eye.transform.LookAt(new Vector3(500f, 10f, 501.3f));
                typeof(ItemHands).GetField("placementReach", flags).SetValue(hands, 3f);
                Physics.SyncTransforms();
                Assert.That(hands.TryGetHeavyPlacement(out Vector3 position, out Quaternion rotation,
                    out Vector3 centre, out Vector3 half), Is.True);
                blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blocker.transform.position = centre + Vector3.up * .3f; blocker.transform.localScale = new Vector3(.2f, 1f, .8f);
                Physics.SyncTransforms();
                Assert.That(hands.Place(), Is.False);
                Assert.That(hands.Held, Is.SameAs(item));
                Object.DestroyImmediate(blocker); blocker = null; Physics.SyncTransforms();
                Assert.That(hands.Place(), Is.True);
                Assert.That(hands.Held, Is.Null);
                Assert.That(item.IsHeld, Is.False);
                Assert.That(item.GetComponent<Rigidbody>().isKinematic, Is.False);
                Assert.That(Vector3.Distance(item.transform.position, position), Is.LessThan(.001f));
            }
            finally
            {
                if (blocker != null) Object.DestroyImmediate(blocker);
                if (floor != null) Object.DestroyImmediate(floor);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}