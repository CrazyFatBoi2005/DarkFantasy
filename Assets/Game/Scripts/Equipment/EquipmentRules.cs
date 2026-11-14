namespace DarkFantasy.Equipment
{
    public enum EquipmentSlot : byte
    {
        Head = 0, Torso = 1, LeftHand = 2, RightHand = 3, LeftFoot = 4, RightFoot = 5, Waist = 6,
        Shoulders = 7, Neck = 8, LeftForearm = 9, RightForearm = 10, Bracers = 11, Pants = 12, Amulet = 13
    }
    public enum EquipmentType { Unspecified, Headwear, Garment, Gloves, Footwear, Belt, Shoulderwear, Neckwear, Bracers, Trousers, Amulet }

    public static class EquipmentRules
    {
        public const byte SnapshotVersion = 3;
        public const int SlotCount = 14;
        public static string SlotName(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Head: return "head";
                case EquipmentSlot.Torso: return "torso";
                case EquipmentSlot.LeftHand: return "left-hand";
                case EquipmentSlot.RightHand: return "right-hand";
                case EquipmentSlot.LeftFoot: return "left-foot";
                case EquipmentSlot.RightFoot: return "right-foot";
                case EquipmentSlot.Waist: return "waist";
                case EquipmentSlot.Shoulders: return "shoulders";
                case EquipmentSlot.Neck: return "neck";
                case EquipmentSlot.LeftForearm: return "left-forearm";
                case EquipmentSlot.RightForearm: return "right-forearm";
                case EquipmentSlot.Bracers: return "bracers";
                case EquipmentSlot.Pants: return "pants";
                case EquipmentSlot.Amulet: return "amulet";
                default: return null;
            }
        }
        public static bool TrySlot(string name, out EquipmentSlot slot)
        {
            name = CanonicalSlot(name);
            for (int i = 0; i < SlotCount; i++)
                if (SlotName((EquipmentSlot)i) == name) { slot = (EquipmentSlot)i; return true; }
            slot = default; return false;
        }

        public static string CanonicalSlot(string slot)
        {
            switch (slot)
            {
                case "body": case "chest": return "torso";
                default: return slot;
            }
        }

        public static EquipmentType TypeForSlot(string slot)
        {
            switch (CanonicalSlot(slot))
            {
                case "head": return EquipmentType.Headwear;
                case "torso": return EquipmentType.Garment;
                case "left-hand": case "right-hand": return EquipmentType.Gloves;
                case "left-foot": case "right-foot": return EquipmentType.Footwear;
                case "waist": return EquipmentType.Belt;
                case "shoulders": return EquipmentType.Shoulderwear;
                case "neck": return EquipmentType.Neckwear;
                case "left-forearm": case "right-forearm": case "bracers": return EquipmentType.Bracers;
                case "pants": return EquipmentType.Trousers;
                case "amulet": return EquipmentType.Amulet;
                default: return EquipmentType.Unspecified;
            }
        }

        public static bool IsCompatible(string slot, EquipmentType type)
        {
            EquipmentType expected = TypeForSlot(slot);
            // Old visual-only definitions have no authored type; only known slots may infer it.
            return expected != EquipmentType.Unspecified &&
                (type == EquipmentType.Unspecified || type == expected);
        }
    }
}
