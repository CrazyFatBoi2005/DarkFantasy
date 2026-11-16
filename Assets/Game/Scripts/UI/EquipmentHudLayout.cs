using DarkFantasy.Equipment;

namespace DarkFantasy.UI
{
    public enum EquipmentHudCell { HandPrimary, HandReserve, Head, Torso, Bracers, Pants, Amulet }

    public static class EquipmentHudLayout
    {
        public const int CellCount = 7;
        public const float OverviewPortraitHeight = 440f;
        public const float PortraitAspect = .7f;
        public static UnityEngine.Rect PortraitViewport(float axis, UnityEngine.Rect logicalScreen, float referenceHeight)
        {
            // Keep its raster edges outside the visible screen, including width-fitted browser layouts.
            float height = logicalScreen.height + 64;
            float width = UnityEngine.Mathf.Max(axis - logicalScreen.xMin, logicalScreen.xMax - axis) * 2 + 64;
            return new UnityEngine.Rect(axis - width * .5f, (referenceHeight - height) * .5f + 5, width, height);
        }
        // Use the free left margin before expanding the whole composition for the drawer.
        public static float DrawerShift(float drawerRight, float gap, float clothingLeft)
            => UnityEngine.Mathf.Max(0, drawerRight + gap - clothingLeft);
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
                case EquipmentHudCell.HandPrimary: return "Предмет 1";
                case EquipmentHudCell.HandReserve: return "Предмет 2";
                case EquipmentHudCell.Head: return "Голова";
                case EquipmentHudCell.Torso: return "Тело";
                case EquipmentHudCell.Bracers: return "Наручи";
                case EquipmentHudCell.Pants: return "Штаны";
                case EquipmentHudCell.Amulet: return "Амулет";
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
