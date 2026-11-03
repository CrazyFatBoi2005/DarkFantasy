namespace DarkFantasy.Equipment
{
    public enum EquipmentType { Unspecified, Headwear, Garment, Gloves, Footwear, Belt }

    public static class EquipmentRules
    {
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
