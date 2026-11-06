using NUnit.Framework;
using UnityEngine;
using UHPA.Body;
using UHPA.Transitions;
namespace UHPA.Playground.Tests
{
    public sealed class DamageItemHandshakeTests
    {
        [Test]
        public void TwoHandedItemDropsOnce()
        {
            var actor = new GameObject("Inventory");
            var item = new GameObject("Two handed prop");
            try
            {
                var inventory = actor.AddComponent<LabHandInventory>();
                var held = item.AddComponent<LabHeldItem>();
                inventory.Hold(held, HandMask.Both);
                var request = new HandReleaseRequest(17, 2, HandMask.Both);
                var ack = inventory.ReleaseRequiredHands(request);
                inventory.ReleaseRequiredHands(request);
                Assert.That(held.DropCount, Is.EqualTo(1));
                Assert.That(ack.ReleasedHands, Is.EqualTo(HandMask.Both));
                Assert.That(inventory.OccupiedHands, Is.EqualTo(HandMask.None));
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(item); }
        }
        [Test]
        public void CancelledThrowDoesNotApplyChargeImpulse()
        {
            var actor = new GameObject("Inventory");
            var item = new GameObject("Charged prop");
            try
            {
                var inventory = actor.AddComponent<LabHandInventory>();
                var held = item.AddComponent<LabHeldItem>();
                inventory.Hold(held, HandMask.Both);
                inventory.BeginChargedThrow(50);
                inventory.InheritedVelocity = Vector3.right * 2;
                inventory.CancelIncompatibleAction();
                inventory.ReleaseRequiredHands(new HandReleaseRequest(1, 1, HandMask.Both));
                Assert.That(item.GetComponent<Rigidbody>().linearVelocity, Is.EqualTo(Vector3.right * 2));
                Assert.That(inventory.ChargingThrow, Is.False);
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(item); }
        }
        [Test]
        public void FailedReleaseKeepsTheHandOccupied()
        {
            var actor = new GameObject("Inventory");
            var item = new GameObject("Locked prop");
            try
            {
                var inventory = actor.AddComponent<LabHandInventory>();
                var held = item.AddComponent<LabHeldItem>();
                held.ReleaseAllowed = false;
                inventory.Hold(held, HandMask.Left);
                var ack = inventory.ReleaseRequiredHands(new HandReleaseRequest(1, 1, HandMask.Left));
                Assert.That(ack.Success, Is.False);
                Assert.That(inventory.OccupiedHands, Is.EqualTo(HandMask.Left));
                Assert.That(held.DropCount, Is.Zero);
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(item); }
        }
    }
}
