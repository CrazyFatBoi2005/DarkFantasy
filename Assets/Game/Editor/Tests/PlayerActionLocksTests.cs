using System.Reflection;
using DarkFantasy.EventFocus;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class PlayerActionLocksTests
    {
        private GameObject actor;
        private PlayerActionLocks gate;

        [SetUp]
        public void SetUp()
        {
            actor = new GameObject("Action lock test player");
            gate = actor.AddComponent<PlayerActionLocks>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(actor);

        [Test]
        public void IndependentLeasesAndRepeatedDisposeDoNotReleaseOtherOwners()
        {
            var first = gate.Acquire();
            var second = gate.Acquire();
            first.Dispose();
            first.Dispose();
            Assert.IsTrue(gate.IsBlocked);
            second.Dispose();
            Assert.IsFalse(gate.IsBlocked);
        }

        [Test]
        public void ChildInputFindsParentGateAndUnrelatedPlayerStaysUnlocked()
        {
            var child = new GameObject("Child input");
            child.transform.SetParent(actor.transform);
            var other = new GameObject("Other player");
            try
            {
                using (gate.Acquire())
                {
                    Assert.IsTrue(PlayerActionLocks.Blocks(child.transform));
                    Assert.IsFalse(PlayerActionLocks.Blocks(other.transform));
                }
                Assert.IsFalse(PlayerActionLocks.Blocks(child.transform));
            }
            finally { Object.DestroyImmediate(other); }
        }

        [Test]
        public void AcquiredParentLeaseStillBlocksInactiveHierarchy()
        {
            var child = new GameObject("Inactive child input");
            child.transform.SetParent(actor.transform);
            using (gate.Acquire())
            {
                actor.SetActive(false);
                Assert.IsTrue(PlayerActionLocks.Blocks(actor.transform));
                Assert.IsTrue(PlayerActionLocks.Blocks(child.transform));
            }
            Assert.IsFalse(PlayerActionLocks.Blocks(child.transform));
        }

        [Test]
        public void DisposingLeaseAfterPlayerDestructionIsSafe()
        {
            var lease = gate.Acquire();
            Object.DestroyImmediate(actor);
            Assert.DoesNotThrow(() => lease.Dispose());
        }

        [Test]
        public void BlockedHandsCancelPendingChargeAndKeepHeldReference()
        {
            actor.SetActive(false);
            var hands = actor.AddComponent<ItemHands>();
            var itemObject = new GameObject("Held test item");
            itemObject.SetActive(false);
            itemObject.transform.SetParent(actor.transform);
            var item = itemObject.AddComponent<HeldItem>();
            Set(hands, "held", item);
            Set(hands, "pressedAt", 1f);
            Set(hands, "pressedItem", item);
            Set(hands, "releasePending", true);
            Set(hands, "releaseItem", item);
            using (gate.Acquire())
            {
                InvokeUpdate(hands);
                Assert.AreSame(item, hands.Held);
                Assert.AreEqual(-1f, Get(hands, "pressedAt"));
                Assert.AreEqual(false, Get(hands, "releasePending"));
                Assert.IsFalse(hands.TryTake());
                Assert.IsFalse(hands.Place());
                Assert.IsFalse(hands.Throw());
            }
        }

        [Test]
        public void BlockedFarmInteractionClearsPartialHoldWithoutInputDevice()
        {
            var input = actor.AddComponent<ConveyorPlayerInteraction>();
            Set(input, "progress", 2f);
            using (gate.Acquire()) InvokeUpdate(input);
            Assert.AreEqual(0f, Get(input, "progress"));
            Assert.IsNull(input.Focus);
        }

        [Test]
        public void LockedRecoveryLookCannotConsumeInjectedMouseDelta()
        {
            actor.SetActive(false);
            var mover = actor.AddComponent<DarkFantasy.Locomotion.PlayerZombieMover>();
            Set(mover, "<RecoveryLookActive>k__BackingField", true);
            Quaternion before = mover.RecoveryViewRotation;
            using (gate.Acquire()) mover.ApplyRecoveryLookDelta(new Vector2(150f, -50f), 1f / 60f);
            Assert.Less(Quaternion.Angle(before, mover.RecoveryViewRotation), .001f);
        }

        private static FieldInfo Field(object target, string name)
            => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        private static void Set(object target, string name, object value) => Field(target, name).SetValue(target, value);
        private static object Get(object target, string name) => Field(target, name).GetValue(target);
        private static void InvokeUpdate(object target)
            => target.GetType().GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }
}
