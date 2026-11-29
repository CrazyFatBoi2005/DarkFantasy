using System.Collections.Generic;
using DarkFantasy.Equipment;

namespace DarkFantasy.Castle
{
    /// <summary>Player-facing description of an equipment definition, built only from its real stats and effects.</summary>
    public static class CastleItemText
    {
        public static void ConfigurePedestalPlaceholder(DarkFantasy.Inspection.InspectableItem item)
            => item.Configure(item.ItemId, CastleLocale.Text("item.inspect.default.title"), CastleLocale.Text("item.inspect.default.simple"),
                CastleLocale.Text("item.inspect.default.attentive"), CastleLocale.Text("item.inspect.default.insightful"));

        public readonly struct Info
        {
            public readonly string Name, Slot, Effects;
            public Info(string name, string slot, string effects) { Name = name; Slot = slot; Effects = effects; }
        }

        public static string SlotName(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Head: return CastleLocale.Text("item.slot.head");
                case EquipmentSlot.Torso: return CastleLocale.Text("item.slot.torso");
                case EquipmentSlot.LeftHand: return CastleLocale.Text("item.slot.left_hand");
                case EquipmentSlot.RightHand: return CastleLocale.Text("item.slot.right_hand");
                case EquipmentSlot.LeftFoot: return CastleLocale.Text("item.slot.left_foot");
                case EquipmentSlot.RightFoot: return CastleLocale.Text("item.slot.right_foot");
                case EquipmentSlot.Waist: return CastleLocale.Text("item.slot.waist");
                case EquipmentSlot.Shoulders: return CastleLocale.Text("item.slot.shoulders");
                case EquipmentSlot.Neck: return CastleLocale.Text("item.slot.neck");
                case EquipmentSlot.LeftForearm: return CastleLocale.Text("item.slot.left_forearm");
                case EquipmentSlot.RightForearm: return CastleLocale.Text("item.slot.right_forearm");
                case EquipmentSlot.Bracers: return CastleLocale.Text("item.slot.bracers");
                case EquipmentSlot.Pants: return CastleLocale.Text("item.slot.pants");
                case EquipmentSlot.Amulet: return CastleLocale.Text("item.slot.amulet");
                default: return CastleLocale.Text("item.slot.unknown");
            }
        }

        public static string StatName(Characteristic stat)
        {
            switch (stat)
            {
                case Characteristic.Strength: return CastleLocale.Text("item.stat.strength");
                case Characteristic.Dexterity: return CastleLocale.Text("item.stat.dexterity");
                case Characteristic.Constitution: return CastleLocale.Text("item.stat.constitution");
                case Characteristic.Intelligence: return CastleLocale.Text("item.stat.intelligence");
                case Characteristic.Wisdom: return CastleLocale.Text("item.stat.wisdom");
                default: return CastleLocale.Text("item.stat.charisma");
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
                if (v != 0) lines.Add(CastleLocale.Format("item.stat.effect", StatName((Characteristic)i), Signed(v)));
            }
            for (int i = 0; i < definition.EffectCount; i++)
            {
                var effect = definition.EffectAt(i);
                if (effect != null && !string.IsNullOrWhiteSpace(effect.Description)) lines.Add(effect.Description);
            }
            if (definition.Id == CharismaRule.ItemId)
                lines.Add(CastleLocale.Text("item.effect.charisma"));
            return lines.Count == 0 ? CastleLocale.Text("item.effect.none") : string.Join("\n", lines);
        }

        public static Info Describe(EquipmentDefinition definition, ushort fallbackId)
        {
            if (definition == null) return new Info(CastleLocale.Format("item.fallback.name", fallbackId), CastleLocale.Text("item.slot.unknown"), CastleLocale.Text("item.fallback.description"));
            return new Info(definition.DisplayName, SlotName(definition.Slot), Effects(definition));
        }
    }
}
