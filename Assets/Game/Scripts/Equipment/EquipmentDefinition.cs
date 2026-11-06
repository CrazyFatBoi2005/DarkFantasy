using UnityEngine;

namespace DarkFantasy.Equipment
{
    [CreateAssetMenu(menuName = "Dark Fantasy/Equipment/Definition", fileName = "Equipment")]
    public sealed class EquipmentDefinition : ScriptableObject
    {
        [SerializeField] private ushort id;
        [SerializeField] private string displayName;
        [SerializeField] private EquipmentSlot slot;
        [SerializeField] private EquipmentType itemType;
        [SerializeField] private CharacteristicValues modifiers;
        [SerializeField] private EquipmentEffect[] effects = System.Array.Empty<EquipmentEffect>();
        public ushort Id => id;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public EquipmentSlot Slot => slot;
        public EquipmentType ItemType => itemType;
        public int Get(Characteristic stat) => modifiers.Get(stat);
        public int EffectCount => effects == null ? 0 : effects.Length;
        public EquipmentEffect EffectAt(int index) => effects[index];
    }
}
