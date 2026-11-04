namespace DarkFantasy.Equipment
{
    public enum EquipmentSlot : byte { Head, Torso, LeftHand, RightHand, LeftFoot, RightFoot, Waist, Shoulders, Neck, LeftForearm, RightForearm }
    public enum EquipmentType { Unspecified, Headwear, Garment, Gloves, Footwear, Belt, Shoulderwear, Neckwear, Bracers }

    public static class EquipmentRules
    {
        public const int SlotCount = 11;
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
                case "left-forearm": case "right-forearm": return EquipmentType.Bracers;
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
