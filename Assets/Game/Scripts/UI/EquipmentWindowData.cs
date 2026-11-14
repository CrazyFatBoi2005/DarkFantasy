using System;
using DarkFantasy.Equipment;

namespace DarkFantasy.UI
{
    public sealed class EquipmentWindowData
    {
        public bool Ready, CanEdit, Pending;
        public uint Revision;
        public int ActiveHand;
        public EquipmentWindowHandItem[] Hands = new EquipmentWindowHandItem[2];
        public string ClassName, Error, Result;
        public int[] Characteristics = new int[6];
        public EquipmentWindowItem[] Owned = Array.Empty<EquipmentWindowItem>();
        public EquipmentWindowItem[] Slots = new EquipmentWindowItem[EquipmentRules.SlotCount];
    }

    public readonly struct EquipmentWindowItem
    {
        public readonly ushort Id;
        public readonly EquipmentSlot Slot;
        public readonly string Name, Description;
        public readonly bool Equipped;
        public readonly int[] Modifiers;
        public readonly string[] Effects;
        public EquipmentWindowItem(ushort id, EquipmentSlot slot, string name, bool equipped,
            int[] modifiers = null, string[] effects = null, string description = null)
        {
            Id = id; Slot = slot; Name = name; Description = description; Equipped = equipped;
            Modifiers = modifiers ?? Array.Empty<int>();
            Effects = effects ?? Array.Empty<string>();
        }
    }

    public sealed class EquipmentWindowSelection
    {
        public EquipmentSlot Slot { get; private set; } = EquipmentSlot.Head;
        public ushort ItemId { get; private set; }

        public static bool IsValidSlot(EquipmentSlot slot) => (int)slot >= 0 && (int)slot < EquipmentRules.SlotCount;

        public bool SelectSlot(EquipmentWindowData data, EquipmentSlot slot)
        {
            if (!IsValidSlot(slot)) return false;
            Slot = slot;
            ItemId = 0;
            Refresh(data);
            return true;
        }

        public bool SelectItem(EquipmentWindowData data, ushort id)
        {
            if (data == null || id == 0) return false;
            foreach (var item in data.Owned)
                if (item.Id == id && item.Slot == Slot) { ItemId = id; return true; }
            return false;
        }

        public void Refresh(EquipmentWindowData data)
        {
            if (data == null || !data.Ready) { ItemId = 0; return; }
            if (Item(data).Id != 0) return;
            ItemId = 0;
            if ((int)Slot < data.Slots.Length && SelectItem(data, data.Slots[(int)Slot].Id)) return;
            foreach (var item in data.Owned)
                if (item.Slot == Slot && item.Id != 0) { ItemId = item.Id; return; }
        }

        public EquipmentWindowItem Item(EquipmentWindowData data)
        {
            if (data != null && ItemId != 0)
                foreach (var item in data.Owned)
                    if (item.Id == ItemId && item.Slot == Slot) return item;
            return new EquipmentWindowItem(0, Slot, null, false);
        }
    }
}
