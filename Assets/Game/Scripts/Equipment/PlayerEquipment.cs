using UnityEngine;

namespace DarkFantasy.Equipment
{
    [DisallowMultipleComponent]
    public sealed class PlayerEquipment : MonoBehaviour
    {
        [SerializeField] private ClassDefinition initialClass;
        [SerializeField] private EquipmentDefinition[] initialItems = System.Array.Empty<EquipmentDefinition>();
        private EquipmentState state;
        public EquipmentState State
        {
            get
            {
                if (state == null)
                {
                    state = new EquipmentState(); state.SetClass(initialClass);
                    if (initialItems != null) for (int i = 0; i < initialItems.Length; i++) state.Equip(initialItems[i]);
                }
                return state;
            }
        }
        public bool NetworkControlled { get; private set; }
        private void Awake() { var unused = State; }
        public bool SetClass(ClassDefinition definition) { if (NetworkControlled) return false; State.SetClass(definition); return true; }
        public bool Equip(EquipmentDefinition definition) => !NetworkControlled && State.Equip(definition);
        public bool Unequip(EquipmentSlot slot) { if (NetworkControlled || (int)slot >= EquipmentRules.SlotCount) return false; State.Unequip(slot); return true; }
        public void Clear() { if (!NetworkControlled) State.Clear(); }
        internal void BindNetwork() { NetworkControlled = true; }
        internal bool ApplyConfirmed(EquipmentSnapshot snapshot, EquipmentCatalog catalog) => State.Apply(snapshot, catalog);
    }
}
