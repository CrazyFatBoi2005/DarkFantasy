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
        [Header("Gameplay")]
        [SerializeField] private string displayName;
        [SerializeField] private EquipmentType itemType;
        [SerializeField] private CharacteristicValues modifiers;
        [SerializeField] private EquipmentEffect[] effects = Array.Empty<EquipmentEffect>();
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public EquipmentType ItemType => itemType;
        public CharacteristicValues Modifiers => modifiers;
        public IReadOnlyList<EquipmentEffect> Effects => Array.AsReadOnly(effects ?? Array.Empty<EquipmentEffect>());

        public string SlotId;
        public WardrobeAttachmentMode AttachmentMode = WardrobeAttachmentMode.Rigid;
        public GameObject Prefab;
        public Vector3 LocalPosition;
        public Vector3 LocalEulerAngles;
        public Vector3 LocalScale = Vector3.one;
    }
}
