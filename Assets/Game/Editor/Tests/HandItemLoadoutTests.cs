using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;

namespace DarkFantasy.EditorTests
{
    public class HandItemLoadoutTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();
        private static readonly Vector3 Origin = new Vector3(15000f, 15000f, 15000f);
        private ItemHands hands;
        private HandItemLoadout loadout;

        private static void Set(object target, string name, object value) => target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private GameObject Make(string name)
        {
            var result = new GameObject(name);
            result.transform.position = Origin;
            objects.Add(result);
            return result;
        }

        [UnitySetUp]
        public IEnumerator Setup()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            GameObject player = Make("Player");
            player.SetActive(false);
            Transform socket = Make("Hand socket").transform;
            socket.SetParent(player.transform);
            Camera eye = Make("Eye").AddComponent<Camera>();
            eye.transform.SetParent(player.transform);
            hands = player.AddComponent<ItemHands>();
            Set(hands, "rightSocket", socket);
            Set(hands, "lens", eye);
            Set(hands, "reachSeconds", 0f);
            player.SetActive(true);
            loadout = player.GetComponent<HandItemLoadout>();
            if (loadout == null) loadout = player.AddComponent<HandItemLoadout>();
        }

        private HeldItem TakeItem()
        {
            GameObject obj = Make("World item");
            obj.transform.position += Vector3.forward;
            obj.AddComponent<BoxCollider>().size = Vector3.one * .12f;
            Rigidbody body = obj.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            HeldItem result = obj.AddComponent<HeldItem>();
            Physics.SyncTransforms();
            Assert.That(hands.TryTake(), Is.True);
            Assert.That(hands.Held, Is.SameAs(result));
            return result;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            foreach (GameObject obj in objects) if (obj != null) Object.DestroyImmediate(obj);
            objects.Clear();
            if (Application.isPlaying) yield return new ExitPlayMode();
        }

        [Test]
        public void StartsWithTwoEmptyPositionsAndCreatesNoItems()
        {
            Assert.That(loadout.ActiveIndex, Is.Zero);
            Assert.That(loadout.GetItem(0), Is.Null);
            Assert.That(loadout.GetItem(1), Is.Null);
            Assert.That(hands.GetComponentsInChildren<HeldItem>(true), Is.Empty);
            Assert.That(loadout.TryActivate(-1), Is.False);
            Assert.That(loadout.TryActivate(2), Is.False);
        }

        [Test]
        public void SwitchingPreservesBothRealObjectsAndDisablesReserveLightAndPhysics()
        {
            HeldItem first = TakeItem();
            Light light = first.gameObject.AddComponent<Light>();
            Assert.That(loadout.TryActivate(1), Is.True);
            Assert.That(hands.Held, Is.Null);
            Assert.That(loadout.GetItem(0), Is.SameAs(first));
            Assert.That(first.gameObject.activeInHierarchy, Is.False);
            Assert.That(light.isActiveAndEnabled, Is.False);
            Assert.That(first.GetComponent<Collider>().enabled, Is.False);
            Assert.That(first.GetComponent<Rigidbody>().isKinematic, Is.True);
            HeldItem second = TakeItem();
            Assert.That(loadout.TryActivate(0), Is.True);
            Assert.That(hands.Held, Is.SameAs(first));
            Assert.That(loadout.GetItem(1), Is.SameAs(second));
            Assert.That(first.gameObject.activeInHierarchy, Is.True);
            Assert.That(light.isActiveAndEnabled, Is.True);
            Assert.That(second.gameObject.activeInHierarchy, Is.False);
            Assert.That(loadout.TryActivate(1), Is.True);
            Assert.That(hands.Held, Is.SameAs(second));
            Assert.That(first.gameObject.activeInHierarchy, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DropAndThrowClearOnlyActivePosition(bool throwing)
        {
            HeldItem first = TakeItem();
            Assert.That(loadout.TryActivate(1), Is.True);
            HeldItem second = TakeItem();
            int changes = 0;
            loadout.Changed += () => changes++;
            Assert.That(throwing ? hands.Throw() : hands.Place(), Is.True);
            Assert.That(loadout.GetItem(1), Is.Null);
            Assert.That(loadout.GetItem(0), Is.SameAs(first));
            Assert.That(second.IsHeld, Is.False);
            Assert.That(second.gameObject.activeInHierarchy, Is.True);
            Assert.That(second.GetComponent<Rigidbody>().isKinematic, Is.False);
            Assert.That(second.GetComponent<Collider>().enabled, Is.True);
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(loadout.TryActivate(0), Is.True);
            Assert.That(hands.Held, Is.SameAs(first));
        }

        [Test]
        public void ChangedPublishesCompletedPickupsAndSwitchesOnce()
        {
            int changes = 0;
            loadout.Changed += () =>
            {
                changes++;
                Assert.That(loadout.GetItem(loadout.ActiveIndex), Is.SameAs(hands.Held));
                HeldItem inactive = loadout.GetItem(1 - loadout.ActiveIndex);
                if (inactive != null) Assert.That(inactive.gameObject.activeSelf, Is.False);
            };
            TakeItem();
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(loadout.TryActivate(1), Is.True);
            Assert.That(changes, Is.EqualTo(2));
            Assert.That(loadout.TryActivate(1), Is.True);
            Assert.That(changes, Is.EqualTo(2));
            TakeItem();
            Assert.That(changes, Is.EqualTo(3));
            Assert.That(loadout.TryActivate(0), Is.True);
            Assert.That(changes, Is.EqualTo(4));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void DisablePlayerHandsOrLoadoutDropsReserveAndRestoresPhysics(int disabledPart)
        {
            HeldItem first = TakeItem();
            Assert.That(loadout.TryActivate(1), Is.True);
            if (disabledPart == 0) hands.gameObject.SetActive(false);
            else if (disabledPart == 1) hands.enabled = false;
            else loadout.enabled = false;
            Assert.That(first.transform.parent, Is.Null);
            Assert.That(first.gameObject.activeInHierarchy, Is.True);
            Assert.That(first.IsHeld, Is.False);
            Assert.That(first.GetComponent<Collider>().enabled, Is.True);
            Assert.That(first.GetComponent<Rigidbody>().isKinematic, Is.False);
            Assert.That(first.GetComponent<Rigidbody>().interpolation, Is.EqualTo(RigidbodyInterpolation.Interpolate));
            Assert.That(loadout.GetItem(0), Is.Null);
        }

        [Test]
        public void DestroyingPlayerDoesNotDestroyOrHideReserve()
        {
            HeldItem first = TakeItem();
            Assert.That(loadout.TryActivate(1), Is.True);
            Object.DestroyImmediate(hands.gameObject);
            Assert.That(first != null, Is.True);
            Assert.That(first.transform.parent, Is.Null);
            Assert.That(first.gameObject.activeInHierarchy, Is.True);
            Assert.That(first.IsHeld, Is.False);
        }

        [Test]
        public void HeavyItemCannotBeStowedOrPickedUpWithAReserve()
        {
            HeldItem first = TakeItem();
            Set(first, "handCount", 2);
            Assert.That(loadout.TryActivate(1), Is.False);
            Assert.That(loadout.GetActivationBlockReason(1), Is.Not.Null.And.Not.Empty);
            Assert.That(hands.Held, Is.SameAs(first));
            Assert.That(first.gameObject.activeInHierarchy, Is.True);
            Set(first, "handCount", 1);
            Assert.That(loadout.TryActivate(1), Is.True);
            HeldItem heavy = Make("Heavy world item").AddComponent<HeldItem>();
            Set(heavy, "handCount", 2);
            Assert.That(hands.CanCarryItem(heavy), Is.False);
        }

        [Test]
        public void SwitchingIsRejectedDuringPickupReach()
        {
            HeldItem target = Make("Pending target").AddComponent<HeldItem>();
            Set(hands, "reachingFor", target);
            Assert.That(loadout.TryActivate(1), Is.False);
            Assert.That(loadout.ActiveIndex, Is.Zero);
        }

        [Test]
        public void ExternalReleaseAndDestroyedItemsDoNotRemainInPositions()
        {
            HeldItem first = TakeItem();
            Assert.That(loadout.TryActivate(1), Is.True);
            first.Release(Vector3.zero);
            typeof(HandItemLoadout).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(loadout, null);
            Assert.That(loadout.GetItem(0), Is.Null);
            Assert.That(first.gameObject.activeInHierarchy, Is.True);
            first.transform.position += Vector3.back * 10f;
            HeldItem second = TakeItem();
            Object.DestroyImmediate(second.gameObject);
            typeof(ItemHands).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(hands, null);
            Assert.That(loadout.GetItem(1), Is.Null);
        }
    }
}
