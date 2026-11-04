using System;
using UnityEngine;

namespace DarkFantasy.Equipment
{
    [CreateAssetMenu(menuName = "Dark Fantasy/Equipment/Catalog", fileName = "EquipmentCatalog")]
    public sealed class EquipmentCatalog : ScriptableObject
    {
        [SerializeField] private ClassDefinition[] classes = Array.Empty<ClassDefinition>();
        [SerializeField] private EquipmentDefinition[] items = Array.Empty<EquipmentDefinition>();
        private ClassDefinition[] classLookup;
        private EquipmentDefinition[] itemLookup;
        public int ClassCount => classes.Length;
        public int ItemCount => items.Length;
        public ClassDefinition ClassAt(int index) => classes[index];
        public EquipmentDefinition ItemAt(int index) => items[index];
        public ulong KnownMask { get; private set; }
        public uint Fingerprint { get; private set; }
        public string Error { get; private set; }
        public bool IsValid => EnsureReady();
        public ClassDefinition Class(ushort id) => EnsureReady() && id < classLookup.Length ? classLookup[id] : null;
        public EquipmentDefinition Item(ushort id) => EnsureReady() && id < itemLookup.Length ? itemLookup[id] : null;
        public bool EnsureReady()
        {
            if (classLookup != null) return Error == null;
            classLookup = new ClassDefinition[65]; itemLookup = new EquipmentDefinition[65];
            KnownMask = 0; Fingerprint = 2166136261;
            if (classes == null || items == null) return Fail("Catalog arrays are missing.");
            foreach (var definition in classes)
            {
                if (definition == null || definition.Id == 0 || definition.Id > 64 || classLookup[definition.Id] != null)
                    return Fail("Classes require unique stable IDs 1..64.");
                classLookup[definition.Id] = definition;
                for (int s = 0; s < 6; s++) if (Math.Abs((long)definition.Get((Characteristic)s)) > 20) return Fail("Class modifier exceeds supported range.");
            }
            foreach (var definition in items)
            {
                if (definition == null || definition.Id == 0 || definition.Id > 64 || itemLookup[definition.Id] != null)
                    return Fail("Items require unique stable IDs 1..64.");
                if (definition.ItemType == EquipmentType.Unspecified || !EquipmentRules.IsCompatible(EquipmentRules.SlotName(definition.Slot), definition.ItemType))
                    return Fail("Item slot/type mismatch.");
                for (int s = 0; s < 6; s++) if (Math.Abs((long)definition.Get((Characteristic)s)) > 20) return Fail("Item modifier exceeds supported range.");
                if (definition.EffectCount > 32) return Fail("An item supports at most 32 effects.");
                for (int e = 0; e < definition.EffectCount; e++)
                    if (definition.EffectAt(e) == null || !definition.EffectAt(e).IsValid) return Fail("Invalid equipment effect.");
                itemLookup[definition.Id] = definition; KnownMask |= 1UL << (definition.Id - 1);
            }
            // Order-independent contract hash covers effective gameplay data, not local art or names.
            for (ushort id = 1; id <= 64; id++)
            {
                var c = classLookup[id]; Mix(c == null ? 0 : id);
                if (c != null) for (int s = 0; s < 6; s++) Mix(c.Get((Characteristic)s));
                var item = itemLookup[id]; Mix(item == null ? 0 : id);
                if (item == null) continue;
                Mix((int)item.Slot); Mix((int)item.ItemType);
                for (int s = 0; s < 6; s++) Mix(item.Get((Characteristic)s));
                for (int e = 0; e < item.EffectCount; e++)
                {
                    var effect = item.EffectAt(e); Mix((int)effect.Kind); Mix(effect.Amount);
                    for (int s = 0; s < 6; s++) for (int ctx = 0; ctx < 5; ctx++) Mix(effect.Applies((Characteristic)s, (CheckContext)ctx) ? 1 : 0);
                }
            }
            return true;
        }
        private void Mix(int value) { unchecked { Fingerprint = (Fingerprint ^ (uint)value) * 16777619; } }
        private bool Fail(string error) { Error = error; return false; }
        private void OnEnable() { classLookup = null; Error = null; }
        private void OnValidate() { classLookup = null; Error = null; }
    }
}
