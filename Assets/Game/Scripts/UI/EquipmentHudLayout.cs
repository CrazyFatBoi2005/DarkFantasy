using DarkFantasy.Equipment;

namespace DarkFantasy.UI
{
    public enum EquipmentHudCell { HandPrimary, HandReserve, Head, Torso, Bracers, Pants, Amulet }

    public static class EquipmentHudLayout
    {
        public const int CellCount = 7;
        public static bool IsHand(EquipmentHudCell cell) => cell == EquipmentHudCell.HandPrimary || cell == EquipmentHudCell.HandReserve;
        public static bool TryEquipmentSlot(EquipmentHudCell cell, out EquipmentSlot slot)
        {
            switch (cell)
            {
                case EquipmentHudCell.Head: slot = EquipmentSlot.Head; return true;
                case EquipmentHudCell.Torso: slot = EquipmentSlot.Torso; return true;
                case EquipmentHudCell.Bracers: slot = EquipmentSlot.Bracers; return true;
                case EquipmentHudCell.Pants: slot = EquipmentSlot.Pants; return true;
                case EquipmentHudCell.Amulet: slot = EquipmentSlot.Amulet; return true;
                default: slot = default; return false;
            }
        }
        public static string Name(EquipmentHudCell cell)
        {
            switch (cell)
            {
                case EquipmentHudCell.HandPrimary: return "Item 1";
                case EquipmentHudCell.HandReserve: return "Item 2";
                case EquipmentHudCell.Head: return "Head";
                case EquipmentHudCell.Torso: return "Body";
                case EquipmentHudCell.Bracers: return "Bracers";
                case EquipmentHudCell.Pants: return "Pants";
                case EquipmentHudCell.Amulet: return "Amulet";
                default: return "";
            }
        }
        public static bool HandsChanged(EquipmentWindowData previous, EquipmentWindowData current)
        {
            if (previous == null || current == null || previous.ActiveHand != current.ActiveHand || previous.Hands.Length != current.Hands.Length) return true;
            for (int i = 0; i < current.Hands.Length; i++)
            {
                var before = previous.Hands[i]; var after = current.Hands[i];
                if (before.Identity != after.Identity || before.Name != after.Name || before.Description != after.Description ||
                    before.CanActivate != after.CanActivate || before.BlockReason != after.BlockReason) return true;
            }
            return false;
        }
        public static bool IsValid(EquipmentHudCell cell) => (int)cell >= 0 && (int)cell < CellCount;
    }

    public readonly struct EquipmentWindowHandItem
    {
        public readonly int Identity;
        public readonly string Name, Description, BlockReason;
        public readonly bool CanActivate;
        public bool Occupied => Identity != 0;
        public EquipmentWindowHandItem(int identity, string name, string description, bool canActivate, string blockReason)
        { Identity = identity; Name = name; Description = description; CanActivate = canActivate; BlockReason = blockReason; }
    }
}
