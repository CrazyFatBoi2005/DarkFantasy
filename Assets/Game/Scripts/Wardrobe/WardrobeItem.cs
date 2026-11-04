using UnityEngine;
using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;

namespace DarkFantasy.Wardrobe
{
    /// <summary>A reusable rigid accessory or garment authored for a shared rest skeleton.</summary>
    [CreateAssetMenu(menuName = "Dark Fantasy/Wardrobe/Item", fileName = "WardrobeItem")]
    public sealed class WardrobeItem : ScriptableObject
    {
        [SerializeField] private EquipmentDefinition definition;
        public EquipmentDefinition Definition => definition;
        [Header("Legacy migration data (unused by gameplay)")]
        [SerializeField] private string displayName;
        [SerializeField] private EquipmentType itemType;
        [SerializeField] private CharacteristicValues modifiers;
        [SerializeField] private EquipmentEffect[] effects = Array.Empty<EquipmentEffect>();
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public EquipmentType ItemType => itemType;
        public CharacteristicValues Modifiers => modifiers;
        private System.Collections.ObjectModel.ReadOnlyCollection<EquipmentEffect> effectView;
        public IReadOnlyList<EquipmentEffect> Effects => effectView ?? (effectView = Array.AsReadOnly(effects ?? Array.Empty<EquipmentEffect>()));
        private void OnValidate() { effectView = null; }

        public string SlotId;
        public WardrobeAttachmentMode AttachmentMode = WardrobeAttachmentMode.Rigid;
        public GameObject Prefab;
        public Vector3 LocalPosition;
        public Vector3 LocalEulerAngles;
        public Vector3 LocalScale = Vector3.one;
    }
}
