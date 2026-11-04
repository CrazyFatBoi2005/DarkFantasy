using UnityEngine;

namespace DarkFantasy.Equipment
{
    [CreateAssetMenu(menuName = "Dark Fantasy/Equipment/Class", fileName = "Class")]
    public sealed class ClassDefinition : ScriptableObject
    {
        [SerializeField] private ushort id;
        public ushort Id => id;
        [Tooltip("Class-specific stealth bonus, separate from Dexterity. Prototype: Strongman -2, Rogue +2.")]
        [SerializeField] private int stealthModifier;
        public int StealthModifier => stealthModifier;
        [SerializeField] private string displayName;
        [SerializeField] private CharacteristicValues modifiers;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public int Get(Characteristic stat) => modifiers.Get(stat);
    }
}
