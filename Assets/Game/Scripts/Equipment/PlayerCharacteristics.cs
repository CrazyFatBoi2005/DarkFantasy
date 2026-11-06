using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Equipment
{
    [DisallowMultipleComponent, RequireComponent(typeof(PlayerEquipment))]
    public sealed class PlayerCharacteristics : MonoBehaviour
    {
        private PlayerEquipment equipment;
        public PlayerEquipment Equipment => equipment != null ? equipment : equipment = GetComponent<PlayerEquipment>();
        public ClassDefinition CharacterClass => Equipment.State.Class;
        public bool SetClass(ClassDefinition definition) => Equipment.SetClass(definition);
        public int Get(Characteristic stat, List<string> breakdown = null)
        { var state = Equipment.State; if (breakdown != null) state.Explain(stat, null, breakdown); return state.Get(stat); }
        public DiceCheckResult Check(Characteristic stat, CheckContext context, int first, int second,
            int difficulty, List<string> breakdown = null)
        {
            var state = Equipment.State;
            if (breakdown != null) state.Explain(stat, context, breakdown);
            return state.Check(stat, context, first, second, difficulty);
        }
    }
}
