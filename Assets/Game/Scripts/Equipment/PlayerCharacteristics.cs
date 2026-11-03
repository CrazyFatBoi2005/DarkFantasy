using System;
using System.Collections.Generic;
using DarkFantasy.Wardrobe;
using UnityEngine;

namespace DarkFantasy.Equipment
{
    [DisallowMultipleComponent]
    public sealed class PlayerCharacteristics : MonoBehaviour
    {
        [SerializeField] private ClassDefinition characterClass;
        [SerializeField] private CharacterWardrobe wardrobe;
        public ClassDefinition CharacterClass => characterClass;
        public CharacterWardrobe Wardrobe => wardrobe;
        public void SetClass(ClassDefinition definition) => characterClass = definition;
        public void BindWardrobe(CharacterWardrobe value) => wardrobe = value;
        private void Awake() { if (wardrobe == null) wardrobe = GetComponent<CharacterWardrobe>(); }

        public int Get(Characteristic stat, List<string> breakdown = null)
        {
            int total = characterClass != null ? characterClass.Get(stat) : 0;
            breakdown?.Add($"{(characterClass != null ? characterClass.DisplayName : "Base")}: {total:+0;-0;0}");
            foreach (WardrobeItem item in ActiveItems())
            {
                int amount = item.Modifiers.Get(stat);
                total = checked(total + amount);
                if (amount != 0) breakdown?.Add($"{item.DisplayName}: {amount:+0;-0;0}");
            }
            return total;
        }

        public DiceCheckResult Check(Characteristic stat, CheckContext context, int first, int second,
            int difficulty, List<string> breakdown = null)
        {
            int modifier = Get(stat, breakdown);
            bool advantage = false, disadvantage = false;
            foreach (WardrobeItem item in ActiveItems())
            {
                // Repeated references inside one definition are authoring mistakes, not extra copies.
                var seen = new HashSet<EquipmentEffect>();
                foreach (EquipmentEffect effect in item.Effects)
                {
                    if (effect == null || !seen.Add(effect) || !effect.Applies(stat, context)) continue;
                    switch (effect.Kind)
                    {
                        case CheckEffectKind.Bonus: modifier = checked(modifier + effect.Amount); break;
                        case CheckEffectKind.Advantage: advantage = true; break;
                        case CheckEffectKind.Disadvantage: disadvantage = true; break;
                        default: throw new InvalidOperationException("Unknown check effect kind.");
                    }
                    breakdown?.Add($"{item.DisplayName}: {effect.Description}");
                }
            }
            breakdown?.Add(advantage == disadvantage ? "One die" : advantage ? "Best of two" : "Worst of two");
            return DiceCheck.Resolve(first, second, advantage, disadvantage, modifier, difficulty);
        }

        private IReadOnlyList<WardrobeItem> ActiveItems() => wardrobe != null && wardrobe.isActiveAndEnabled
            ? wardrobe.GetEquippedItems() : Array.Empty<WardrobeItem>();
    }
}
