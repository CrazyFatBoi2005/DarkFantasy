using System.Collections.Generic;
using DarkFantasy.Equipment;
using DarkFantasy.UI;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public sealed class EquipmentHudLayoutTests
    {
        [Test] public void SevenVisibleCellsContainTwoHandPositionsAndExactlyFiveEquipmentSlots()
        {
            int hands = 0; var clothes = new HashSet<EquipmentSlot>();
            for (int i = 0; i < EquipmentHudLayout.CellCount; i++)
            {
                var cell = (EquipmentHudCell)i;
                if (EquipmentHudLayout.IsHand(cell)) hands++;
                if (EquipmentHudLayout.TryEquipmentSlot(cell, out var slot)) Assert.That(clothes.Add(slot), Is.True);
            }
            Assert.That(hands, Is.EqualTo(2));
            CollectionAssert.AreEquivalent(new[] { EquipmentSlot.Head, EquipmentSlot.Torso, EquipmentSlot.Bracers, EquipmentSlot.Pants, EquipmentSlot.Amulet }, clothes);
        }
        [Test] public void HeldItemsDoNotReuseTheLegacyGloveSlots()
        {
            Assert.That(EquipmentHudLayout.TryEquipmentSlot(EquipmentHudCell.HandPrimary, out _), Is.False);
            Assert.That(EquipmentHudLayout.TryEquipmentSlot(EquipmentHudCell.HandReserve, out _), Is.False);
            Assert.That((int)EquipmentSlot.LeftHand, Is.EqualTo(2));
            Assert.That((int)EquipmentSlot.RightHand, Is.EqualTo(3));
        }
        [Test] public void InvalidCellsNeverResolveToAnEquipmentSlot()
        {
            foreach (var cell in new[] { (EquipmentHudCell)(-1), (EquipmentHudCell)7, (EquipmentHudCell)200 })
            {
                Assert.That(EquipmentHudLayout.IsValid(cell), Is.False);
                Assert.That(EquipmentHudLayout.TryEquipmentSlot(cell, out _), Is.False);
            }
        }
        [Test] public void AnEmptyHandHasNoFabricatedIdentityOrName()
        {
            var data = new EquipmentWindowData();
            Assert.That(data.Hands.Length, Is.EqualTo(2));
            foreach (var hand in data.Hands) { Assert.That(hand.Occupied, Is.False); Assert.That(hand.Name, Is.Null); }
        }
        [Test] public void ThrowRecoveryRefreshesHandActionsWithoutAnItemOrRevisionChange()
        {
            var during = new EquipmentWindowData { Revision = 8 };
            var recovered = new EquipmentWindowData { Revision = 8 };
            during.Hands[1] = new EquipmentWindowHandItem(12, "Lantern", null, false, "Wait for the hand action to finish.");
            recovered.Hands[1] = new EquipmentWindowHandItem(12, "Lantern", null, true, null);
            Assert.That(EquipmentHudLayout.HandsChanged(during, recovered), Is.True);
            Assert.That(EquipmentHudLayout.HandsChanged(recovered, recovered), Is.False);
        }
        [Test] public void HandFeedbackAndActivePositionArePartOfThePresentationState()
        {
            var before = new EquipmentWindowData(); var after = new EquipmentWindowData();
            Assert.That(EquipmentHudLayout.HandsChanged(before, after), Is.False);
            after.ActiveHand = 1;
            Assert.That(EquipmentHudLayout.HandsChanged(before, after), Is.True);
            after.ActiveHand = 0;
            after.Hands[1] = new EquipmentWindowHandItem(0, null, null, false, "Hand not available.");
            Assert.That(EquipmentHudLayout.HandsChanged(before, after), Is.True);
        }    }
}
