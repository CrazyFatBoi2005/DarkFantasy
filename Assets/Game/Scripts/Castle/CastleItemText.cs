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
                case EquipmentSlot.Head: return "Голова";
                case EquipmentSlot.Torso: return "Торс";
                case EquipmentSlot.LeftHand: return "Левая рука";
                case EquipmentSlot.RightHand: return "Правая рука";
                case EquipmentSlot.LeftFoot: return "Левая нога";
                case EquipmentSlot.RightFoot: return "Правая нога";
                case EquipmentSlot.Waist: return "Пояс";
                case EquipmentSlot.Shoulders: return "Плечи";
                case EquipmentSlot.Neck: return "Шея";
                case EquipmentSlot.LeftForearm: return "Левое предплечье";
                case EquipmentSlot.RightForearm: return "Правое предплечье";
                case EquipmentSlot.Bracers: return "Наручи";
                case EquipmentSlot.Pants: return "Штаны";
                case EquipmentSlot.Amulet: return "Амулет";
                default: return "—";
            }
        }

        public static string StatName(Characteristic stat)
        {
            switch (stat)
            {
                case Characteristic.Strength: return "Сила";
                case Characteristic.Dexterity: return "Ловкость";
                case Characteristic.Constitution: return "Телосложение";
                case Characteristic.Intelligence: return "Интеллект";
                case Characteristic.Wisdom: return "Мудрость";
                default: return "Харизма";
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
                lines.Add("Надетый, удваивает вес вашего голоса в групповом разговоре. Копии не складываются.");
            return lines.Count == 0 ? "Особых свойств нет." : string.Join("\n", lines);
        }

        public static Info Describe(EquipmentDefinition definition, ushort fallbackId)
        {
            if (definition == null) return new Info("Предмет " + fallbackId, "—", "Описание недоступно.");
            return new Info(definition.DisplayName, SlotName(definition.Slot), Effects(definition));
        }
    }
}
