using DarkFantasy.Equipment;
using DarkFantasy.UI;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public sealed class EquipmentWindowSelectionTests
    {
        private static EquipmentWindowData Data()
        {
            var data = new EquipmentWindowData { Ready = true, CanEdit = true };
            for (int i = 0; i < data.Slots.Length; i++)
                data.Slots[i] = new EquipmentWindowItem(0, (EquipmentSlot)i, null, false);
            data.Owned = new[]
            {
                new EquipmentWindowItem(1, EquipmentSlot.Head, "Hat", true),
                new EquipmentWindowItem(2, EquipmentSlot.Head, "Hood", false),
                new EquipmentWindowItem(3, EquipmentSlot.RightHand, "Glove", false)
            };
            data.Slots[0] = data.Owned[0];
            return data;
        }

        [Test] public void SlotSelectionPrefersTheEquippedItemWithoutChangingEquipment()
        {
            var data = Data(); var selection = new EquipmentWindowSelection();
            Assert.That(selection.SelectSlot(data, EquipmentSlot.Head), Is.True);
            Assert.That(selection.ItemId, Is.EqualTo(1));
            Assert.That(data.Slots[0].Id, Is.EqualTo(1));
            Assert.That(data.Revision, Is.Zero);
        }
        [Test] public void AnEmptySlotCanPreviewAnOwnedCandidateWithoutEquippingIt()
        {
            var data = Data(); var selection = new EquipmentWindowSelection();
            selection.SelectSlot(data, EquipmentSlot.RightHand);
            Assert.That(selection.ItemId, Is.EqualTo(3));
            Assert.That(selection.Item(data).Equipped, Is.False);
            Assert.That(data.Slots[(int)EquipmentSlot.RightHand].Id, Is.Zero);
        }
        [Test] public void ChoosingAnotherItemDoesNotChangeTheConfirmedSlot()
        {
            var data = Data(); var selection = new EquipmentWindowSelection();
            selection.SelectSlot(data, EquipmentSlot.Head);
            Assert.That(selection.SelectItem(data, 2), Is.True);
            Assert.That(selection.ItemId, Is.EqualTo(2));
            Assert.That(data.Slots[0].Id, Is.EqualTo(1));
        }
        [Test] public void ItemsForOtherSlotsAndUnownedIdsCannotBecomeSelected()
        {
            var data = Data(); var selection = new EquipmentWindowSelection();
            selection.SelectSlot(data, EquipmentSlot.Head);
            Assert.That(selection.SelectItem(data, 3), Is.False);
            Assert.That(selection.SelectItem(data, 50), Is.False);
            Assert.That(selection.ItemId, Is.EqualTo(1));
        }
        [Test] public void ARefreshPreservesAnOwnedSelectionAcrossAnotherEquipmentChange()
        {
            var data = Data(); var selection = new EquipmentWindowSelection();
            selection.SelectSlot(data, EquipmentSlot.Head); selection.SelectItem(data, 2);
            data.Revision++;
            selection.Refresh(data);
            Assert.That(selection.ItemId, Is.EqualTo(2));
        }
        [Test] public void LosingOwnershipClearsTheOldSelectionAndFallsBackToAnAvailableItem()
        {
            var data = Data(); var selection = new EquipmentWindowSelection();
            selection.SelectSlot(data, EquipmentSlot.Head); selection.SelectItem(data, 2);
            data.Owned = new[] { data.Owned[0], data.Owned[2] };
            selection.Refresh(data);
            Assert.That(selection.ItemId, Is.EqualTo(1));
        }
        [Test] public void ASlotWithoutCompatibleOwnedItemsHasNoActionTarget()
        {
            var data = Data(); var selection = new EquipmentWindowSelection();
            selection.SelectSlot(data, EquipmentSlot.Neck);
            Assert.That(selection.ItemId, Is.Zero);
            Assert.That(selection.Item(data).Id, Is.Zero);
        }
        [Test] public void InvalidSlotsDoNotChangeSelectionAndUnavailableDataClearsTheItem()
        {
            var data = Data(); var selection = new EquipmentWindowSelection();
            selection.SelectSlot(data, EquipmentSlot.Head);
            Assert.That(selection.SelectSlot(data, (EquipmentSlot)255), Is.False);
            Assert.That(selection.Slot, Is.EqualTo(EquipmentSlot.Head));
            data.Ready = false; selection.Refresh(data);
            Assert.That(selection.ItemId, Is.Zero);
        }
    }
}
