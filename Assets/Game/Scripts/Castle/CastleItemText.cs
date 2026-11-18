using System.Collections.Generic;
using DarkFantasy.Equipment;

namespace DarkFantasy.Castle
{
    /// <summary>Plain Russian description of an equipment definition, built only from its real stats and effects.</summary>
    public static class CastleItemText
    {
        public readonly struct Info
        {
            public readonly string Name, Slot, Effects;
            public Info(string name, string slot, string effects) { Name = name; Slot = slot; Effects = effects; }
        }

        public static string SlotName(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Head: return "Head";
                case EquipmentSlot.Torso: return "Torso";
                case EquipmentSlot.LeftHand: return "Left hand";
                case EquipmentSlot.RightHand: return "Right hand";
                case EquipmentSlot.LeftFoot: return "Left foot";
                case EquipmentSlot.RightFoot: return "Right foot";
                case EquipmentSlot.Waist: return "Waist";
                case EquipmentSlot.Shoulders: return "Shoulders";
                case EquipmentSlot.Neck: return "Neck";
                case EquipmentSlot.LeftForearm: return "Left forearm";
                case EquipmentSlot.RightForearm: return "Right forearm";
                case EquipmentSlot.Bracers: return "Bracers";
                case EquipmentSlot.Pants: return "Pants";
                case EquipmentSlot.Amulet: return "Amulet";
                default: return "—";
            }
        }

        public static string StatName(Characteristic stat)
        {
            switch (stat)
            {
                case Characteristic.Strength: return "Strength";
                case Characteristic.Dexterity: return "Dexterity";
                case Characteristic.Constitution: return "Constitution";
                case Characteristic.Intelligence: return "Intelligence";
                case Characteristic.Wisdom: return "Wisdom";
                default: return "Charisma";
            }
        }

        public static string Signed(int value) => value > 0 ? "+" + value : value < 0 ? "−" + (-value) : "0";

        /// <summary>Stat changes and author-written effect lines of one definition, one per line.</summary>
        public static string Effects(EquipmentDefinition definition)
        {
            var lines = new List<string>();
            if (definition == null) return string.Empty;
            for (int i = 0; i < 6; i++)
            {
                int v = definition.Get((Characteristic)i);
                if (v != 0) lines.Add($"{StatName((Characteristic)i)} {Signed(v)}");
            }
            for (int i = 0; i < definition.EffectCount; i++)
            {
                var effect = definition.EffectAt(i);
                if (effect != null && !string.IsNullOrWhiteSpace(effect.Description)) lines.Add(effect.Description);
            }
            if (definition.Id == CharismaRule.ItemId)
                lines.Add("While worn, it doubles the weight of your vote in the group talk. Copies do not stack.");
            return lines.Count == 0 ? "No special properties." : string.Join("\n", lines);
        }

        public static Info Describe(EquipmentDefinition definition, ushort fallbackId)
        {
            if (definition == null) return new Info("Item " + fallbackId, "—", "No description.");
            return new Info(definition.DisplayName, SlotName(definition.Slot), Effects(definition));
        }
    }
}
