using DarkFantasy.Wardrobe;
using UnityEngine;

namespace DarkFantasy.Equipment
{
    [DisallowMultipleComponent, RequireComponent(typeof(PlayerEquipment))]
    public sealed class EquipmentVisuals : MonoBehaviour
    {
        [SerializeField] private CharacterWardrobe wardrobe;
        [SerializeField] private WardrobeItem[] appearances = System.Array.Empty<WardrobeItem>();
        private PlayerEquipment equipment;
        private readonly WardrobeItem[] rendered = new WardrobeItem[EquipmentRules.SlotCount];
        public string LastError { get; private set; }
        public CharacterWardrobe Wardrobe => wardrobe;
        public GameObject PreviewFor(EquipmentDefinition definition)
        {
            if (definition == null) return null;
            if (equipment != null && equipment.State.GetItem(definition.Slot) == definition && wardrobe != null)
            {
                var instance = wardrobe.GetEquippedInstance(EquipmentRules.SlotName(definition.Slot));
                if (instance != null) return instance;
            }
            if (appearances == null) return null;
            foreach (var visual in appearances)
                if (visual != null && visual.Definition == definition) return visual.Prefab;
            return null;
        }
        private void OnEnable()
        {
            equipment = GetComponent<PlayerEquipment>();
            if (wardrobe == null) wardrobe = GetComponent<CharacterWardrobe>();
            if (wardrobe != null) wardrobe.UnequipAll();
            System.Array.Clear(rendered, 0, rendered.Length);
            equipment.State.Changed += Refresh;
            Refresh();
        }
        private void OnDisable() { if (equipment != null) equipment.State.Changed -= Refresh; }
        public void Refresh()
        {
            if (equipment == null) equipment = GetComponent<PlayerEquipment>();
            if (wardrobe == null || !wardrobe.isActiveAndEnabled) { LastError = "Wardrobe view is unavailable."; return; }
            LastError = null;
            for (int i = 0; i < EquipmentRules.SlotCount; i++)
            {
                var definition = equipment.State.GetItem((EquipmentSlot)i);
                WardrobeItem visual = null;
                if (definition != null && appearances != null)
                    for (int j = 0; j < appearances.Length; j++)
                        if (appearances[j] != null && appearances[j].Definition == definition && EquipmentRules.TrySlot(appearances[j].SlotId, out var visualSlot) && visualSlot == definition.Slot) { visual = appearances[j]; break; }
                if (definition != null && visual == null) LastError = "No appearance for " + definition.DisplayName;
                if (visual == rendered[i] && (visual == null || wardrobe.GetEquippedInstance(visual.SlotId) != null)) continue;
                if (visual != null && wardrobe.Equip(visual)) rendered[i] = visual;
                else
                {
                    // Never leave the previous item's appearance after authoritative state changed.
                    string failure = visual == null ? (definition == null ? null : "No appearance for " + definition.DisplayName) : wardrobe.LastError;
                    wardrobe.Unequip(EquipmentRules.SlotName((EquipmentSlot)i)); rendered[i] = null;
                    if (definition != null) LastError = failure;
                }
            }
        }
    }
}
