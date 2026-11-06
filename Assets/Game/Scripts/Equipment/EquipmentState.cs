using System;
using System.Collections.Generic;

namespace DarkFantasy.Equipment
{
    public sealed class EquipmentState
    {
        private readonly EquipmentDefinition[] slots = new EquipmentDefinition[EquipmentRules.SlotCount];
        private readonly int[] totals = new int[6], bonuses = new int[30];
        private readonly bool[] advantages = new bool[30], disadvantages = new bool[30];
        public ClassDefinition Class { get; private set; }
        public uint Revision { get; private set; }
        public event Action Changed;
        public EquipmentDefinition GetItem(EquipmentSlot slot) => slots[SlotIndex(slot)];
        public int Get(Characteristic stat) => totals[StatIndex(stat)];
        public void SetClass(ClassDefinition definition) { if (Class == definition) return; Class = definition; Rebuild(); }
        public bool Equip(EquipmentDefinition definition)
        {
            if (definition == null || definition.ItemType == EquipmentType.Unspecified ||
                !EquipmentRules.IsCompatible(EquipmentRules.SlotName(definition.Slot), definition.ItemType)) return false;
            int i = SlotIndex(definition.Slot);
            if (slots[i] == definition) return true;
            slots[i] = definition; Rebuild(); return true;
        }
        public void Unequip(EquipmentSlot slot) { int i = SlotIndex(slot); if (slots[i] == null) return; slots[i] = null; Rebuild(); }
        public void Clear() { Array.Clear(slots, 0, slots.Length); Rebuild(); }
        public bool Apply(EquipmentSnapshot snapshot, EquipmentCatalog catalog)
        {
            if (!snapshot.Validate(catalog)) return false;
            Class = snapshot.ClassId == 0 ? null : catalog.Class(snapshot.ClassId);
            for (int i = 0; i < slots.Length; i++) slots[i] = catalog.Item(snapshot.Get((EquipmentSlot)i));
            Rebuild(); return true;
        }
        public DiceCheckResult Check(Characteristic stat, CheckContext context, int first, int second, int difficulty, int situationalModifier = 0, bool situationalDisadvantage = false)
        {
            int s = StatIndex(stat), c = (int)context;
            if (c < 0 || c >= 5) throw new ArgumentOutOfRangeException(nameof(context));
            int i = s * 5 + c;
            return DiceCheck.Resolve(first, second, advantages[i], disadvantages[i] || situationalDisadvantage, totals[s] + bonuses[i] + situationalModifier, difficulty);
        }
        public void Explain(Characteristic stat, CheckContext? context, List<string> into)
        {
            if (into == null) return;
            into.Add($"{(Class != null ? Class.DisplayName : "База")}: {(Class != null ? Class.Get(stat) : 0):+0;-0;0}");
            for (int i = 0; i < slots.Length; i++)
            {
                var item = slots[i]; if (item == null) continue;
                int amount = item.Get(stat); if (amount != 0) into.Add($"{item.DisplayName}: {amount:+0;-0;0}");
                if (!context.HasValue) continue;
                for (int e = 0; e < item.EffectCount; e++)
                {
                    var effect = item.EffectAt(e);
                    if (effect != null && !Duplicate(item, e) && effect.Applies(stat, context.Value)) into.Add($"{item.DisplayName}: {effect.Description}");
                }
            }
        }
        private void Rebuild()
        {
            Array.Clear(bonuses, 0, bonuses.Length); Array.Clear(advantages, 0, advantages.Length); Array.Clear(disadvantages, 0, disadvantages.Length);
            for (int s = 0; s < 6; s++) totals[s] = Class != null ? Class.Get((Characteristic)s) : 0;
            for (int i = 0; i < slots.Length; i++)
            {
                var item = slots[i]; if (item == null) continue;
                for (int s = 0; s < 6; s++) totals[s] += item.Get((Characteristic)s);
                for (int e = 0; e < item.EffectCount; e++)
                {
                    var effect = item.EffectAt(e); if (effect == null || Duplicate(item, e)) continue;
                    for (int s = 0; s < 6; s++) for (int c = 0; c < 5; c++)
                    {
                        if (!effect.Applies((Characteristic)s, (CheckContext)c)) continue;
                        int index = s * 5 + c;
                        switch (effect.Kind)
                        {
                            case CheckEffectKind.Bonus: bonuses[index] += effect.Amount; break;
                            case CheckEffectKind.Advantage: advantages[index] = true; break;
                            case CheckEffectKind.Disadvantage: disadvantages[index] = true; break;
                        }
                    }
                }
            }
            Revision++; Changed?.Invoke();
        }
        private static bool Duplicate(EquipmentDefinition item, int index)
        { for (int i = 0; i < index; i++) if (item.EffectAt(i) == item.EffectAt(index)) return true; return false; }
        private static int SlotIndex(EquipmentSlot slot)
        { int i = (int)slot; if (i < 0 || i >= EquipmentRules.SlotCount) throw new ArgumentOutOfRangeException(nameof(slot)); return i; }
        private static int StatIndex(Characteristic stat)
        { int i = (int)stat; if (i < 0 || i >= 6) throw new ArgumentOutOfRangeException(nameof(stat)); return i; }
    }
}
