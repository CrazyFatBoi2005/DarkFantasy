using System.Collections.Generic;
using System.Reflection;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class ItemHandsTargetTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();
        private ItemHands hands;
        private Transform socket;
        private Vector3 origin = new Vector3(9000f, 9000f, 9000f);

        private static void Set(object owner, string name, object value) => owner.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, value);

        private GameObject Make(string name, float z)
        {
            var obj = new GameObject(name);
            obj.transform.position = origin + Vector3.forward * z;
            objects.Add(obj);
            return obj;
        }

        [SetUp]
        public void Setup()
        {
            var player = Make("Player", 0f);
            player.SetActive(false);
            socket = Make("Socket", 0f).transform;
            socket.SetParent(player.transform);
            var camera = Make("Eye", 0f).AddComponent<Camera>();
            camera.transform.SetParent(player.transform);
            hands = player.AddComponent<ItemHands>();
            Set(hands, "rightSocket", socket);
            Set(hands, "lens", camera);
            Set(hands, "reachSeconds", 0f);
            player.SetActive(true);
        }

        private HeldItem Item(float z)
        {
            var obj = Make("Item", z);
            obj.AddComponent<BoxCollider>().size = Vector3.one * .12f;
            return obj.AddComponent<HeldItem>();
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var obj in objects) if (obj != null) Object.DestroyImmediate(obj);
            objects.Clear();
        }

        [Test]
        public void CursorTargetIsTheItemActuallyPickedUp()
        {
            HeldItem item = Item(1f);
            Physics.SyncTransforms();
            Assert.That(hands.GetPickupTarget(), Is.SameAs(item));
            Assert.That(hands.TryTake(), Is.True);
            Assert.That(hands.Held, Is.SameAs(item));
            Assert.That(hands.GetPickupTarget(), Is.Null);
        }

        [Test]
        public void WallBlocksItem()
        {
            Item(1f);
            Make("Wall", .5f).AddComponent<BoxCollider>().size = new Vector3(2f, 2f, .1f);
            Physics.SyncTransforms();
            Assert.That(hands.GetPickupTarget(), Is.Null);
            Assert.That(hands.TryTake(), Is.False);
        }

        [Test]
        public void BeyondReachIsNotSelectable()
        {
            Item(3f);
            Physics.SyncTransforms();
            Assert.That(hands.GetPickupTarget(), Is.Null);
        }

        [Test]
        public void PickupReachesSmallOffCenterItemBeyondPreviousRange()
        {
            HeldItem item = Item(2.12f);
            item.transform.position += Vector3.right * .24f;
            Physics.SyncTransforms();
            Assert.That(hands.GetPickupTarget(), Is.SameAs(item));
            Assert.That(hands.TryTake(), Is.True);
            Assert.That(hands.Held, Is.SameAs(item));
        }

        [Test]
        public void DirectAimWinsOverNearerPaddedTarget()
        {
            Item(.85f).transform.position += Vector3.right * .23f;
            HeldItem centered = Item(1.6f);
            Physics.SyncTransforms();
            Assert.That(hands.GetPickupTarget(), Is.SameAs(centered));
        }

        [Test]
        public void OffsetObstacleBlocksThePaddedTarget()
        {
            Item(1.7f).transform.position += Vector3.right * .26f;
            var wall = Make("Off-axis wall", .85f);
            wall.transform.position += Vector3.right * .13f;
            wall.AddComponent<BoxCollider>().size = new Vector3(.15f, 2f, .1f);
            Physics.SyncTransforms();
            Assert.That(hands.GetPickupTarget(), Is.Null);
        }

        [Test]
        public void AdjacentSurfaceLeavesVisibleItemSelectable()
        {
            HeldItem item = Item(1.5f);
            item.transform.position += Vector3.right * .23f;
            var table = Make("Adjacent table", .8f);
            table.transform.position -= Vector3.right * .21f;
            table.AddComponent<BoxCollider>().size = new Vector3(.20f, 2f, .1f);
            Physics.SyncTransforms();
            Assert.That(hands.GetPickupTarget(), Is.SameAs(item));
        }

        [Test]
        public void ObstructionDuringReachCancelsPickup()
        {
            Item(1f);
            Set(hands, "reachSeconds", .25f);
            Physics.SyncTransforms();
            Assert.That(hands.TryTake(), Is.True);
            Make("Moving obstacle", .5f).AddComponent<BoxCollider>().size = new Vector3(1f, 1f, .12f);
            Physics.SyncTransforms();
            Set(hands, "reachEndsAt", -1f);
            typeof(ItemHands).GetMethod("TickReach", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hands, null);
            Assert.That(hands.Held, Is.Null);
        }

        [Test]
        public void TwoHandedItemIsNotSelectable()
        {
            Set(Item(1f), "handCount", 2);
            Physics.SyncTransforms();
            Assert.That(hands.GetPickupTarget(), Is.Null);
        }

        [Test]
        public void HeldItemIsNotSelectable()
        {
            HeldItem item = Item(1f);
            item.AttachTo(socket);
            Physics.SyncTransforms();
            Assert.That(hands.GetPickupTarget(), Is.Null);
        }

        [Test]
        public void MissingSocketIsNotSelectable()
        {
            Item(1f);
            Set(hands, "rightSocket", null);
            Physics.SyncTransforms();
            Assert.That(hands.GetPickupTarget(), Is.Null);
        }

        [Test]
        public void ReachAnimationHidesTarget()
        {
            HeldItem item = Item(1f);
            Set(hands, "reachSeconds", .25f);
            Physics.SyncTransforms();
            Assert.That(hands.TryTake(), Is.True);
            Assert.That(hands.Held, Is.Null);
            Assert.That(hands.GetPickupTarget(), Is.Null);
        }

        [Test]
        public void OwnCollidersAreIgnoredEvenWhenHitBufferIsFull()
        {
            HeldItem item = Item(1f);
            for (int i = 0; i < 40; i++)
            {
                var bone = Make("Own bone", .3f + i * .01f);
                bone.transform.SetParent(hands.transform);
                bone.AddComponent<SphereCollider>().radius = .025f;
            }
            Physics.SyncTransforms();
            Assert.That(hands.GetPickupTarget(), Is.SameAs(item));
        }
    }
}
