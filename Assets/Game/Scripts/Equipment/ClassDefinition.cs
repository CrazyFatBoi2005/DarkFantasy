using UnityEngine;

namespace DarkFantasy.Equipment
{
    [CreateAssetMenu(menuName = "Dark Fantasy/Equipment/Class", fileName = "Class")]
    public sealed class ClassDefinition : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField] private CharacteristicValues modifiers;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public int Get(Characteristic stat) => modifiers.Get(stat);
    }
}
