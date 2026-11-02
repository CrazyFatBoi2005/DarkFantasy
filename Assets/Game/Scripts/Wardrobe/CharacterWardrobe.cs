using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Wardrobe
{
    /// <summary>
    /// Owns one rigid accessory per named slot. Model sockets define placement; no skeleton
    /// transforms, skin weights or animations are modified by equipping an accessory.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterWardrobe : MonoBehaviour, ISerializationCallbackReceiver
    {
        public Transform ModelRoot;
        public WardrobeItem[] InitialItems = Array.Empty<WardrobeItem>();

        /// <summary>Reason the most recent operation was rejected, or empty after success.</summary>
        public string LastError { get; private set; } = string.Empty;

        [Serializable]
        private sealed class Equipped
        {
            public string SlotId;
            public WardrobeItem Item;
            public GameObject Instance;
        }

        // Keep definitions even when a previous model hierarchy has already been destroyed:
        // Rebind can recreate its accessories on the next model.
        [SerializeField] private List<Equipped> savedEquipment = new List<Equipped>();
        [SerializeField] private bool initialized;
        [NonSerialized] private bool loaded;
        private readonly Dictionary<string, Equipped> equipped =
            new Dictionary<string, Equipped>(StringComparer.Ordinal);

        private void Awake()
        {
            EnsureLoaded();
            if (!initialized)
            {
                initialized = true;
                if (equipped.Count == 0 && InitialItems != null)
                    foreach (WardrobeItem item in InitialItems) Equip(item);
            }
        }

        private void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            equipped.Clear();
            foreach (Equipped entry in savedEquipment)
                if (entry != null && !string.IsNullOrWhiteSpace(entry.SlotId)) equipped[entry.SlotId] = entry;
        }

        public void OnBeforeSerialize() { }

        public void OnAfterDeserialize()
        {
            // Serialization callbacks may run off the main thread. Only invalidate the cache;
            // rebuild it lazily on the next public operation without using Unity APIs here.
            loaded = false;
        }

        private void SaveEquipment()
        {
            initialized = true;
            savedEquipment.Clear();
            savedEquipment.AddRange(equipped.Values);
        }

        public bool Equip(WardrobeItem item)
        {
            EnsureLoaded();
            if (!ValidateItem(item)) return false;
            if (!TryFindSocket(ModelRoot, item.SlotId, out Transform socket)) return false;

            GameObject replacement;
            if (!TryCreate(item, socket, out replacement)) return false;

            if (equipped.TryGetValue(item.SlotId, out Equipped previous))
                RemoveInstance(previous.Instance);
            equipped[item.SlotId] = new Equipped { SlotId = item.SlotId, Item = item, Instance = replacement };
            SaveEquipment();
            replacement.SetActive(item.Prefab.activeSelf);
            LastError = string.Empty;
            return true;
        }

        public bool Unequip(string slotId)
        {
            EnsureLoaded();
            if (string.IsNullOrWhiteSpace(slotId)) return Reject("A slot ID is required.");
            if (!equipped.TryGetValue(slotId, out Equipped entry))
                return Reject($"Nothing is equipped in slot '{slotId}'.");
            equipped.Remove(slotId);
            SaveEquipment();
            RemoveInstance(entry.Instance);
            LastError = string.Empty;
            return true;
        }

        public void UnequipAll()
        {
            EnsureLoaded();
            foreach (Equipped entry in equipped.Values) RemoveInstance(entry.Instance);
            equipped.Clear();
            SaveEquipment();
            LastError = string.Empty;
        }

        /// <summary>
        /// Validates and stages every replacement before changing the current outfit. On failure
        /// ModelRoot and all surviving accessories remain untouched. Works after the old model dies.
        /// </summary>
        public bool Rebind(Transform newModelRoot)
        {
            EnsureLoaded();
            if (newModelRoot == null) return Reject("A model root is required.");
            var sockets = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, Equipped> pair in equipped)
            {
                if (!ValidateItem(pair.Value.Item)) return false;
                if (!string.Equals(pair.Key, pair.Value.Item.SlotId, StringComparison.Ordinal))
                    return Reject($"Equipped item '{pair.Value.Item.name}' changed its slot ID; unequip it first.");
                if (!TryFindSocket(newModelRoot, pair.Key, out Transform socket)) return false;
                sockets.Add(pair.Key, socket);
            }

            var replacements = new Dictionary<string, Equipped>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, Equipped> pair in equipped)
            {
                if (!TryCreate(pair.Value.Item, sockets[pair.Key], out GameObject instance))
                {
                    foreach (Equipped staged in replacements.Values) RemoveInstance(staged.Instance);
                    return false;
                }
                replacements.Add(pair.Key, new Equipped { SlotId = pair.Key, Item = pair.Value.Item, Instance = instance });
            }

            foreach (Equipped previous in equipped.Values) RemoveInstance(previous.Instance);
            equipped.Clear();
            ModelRoot = newModelRoot;
            foreach (KeyValuePair<string, Equipped> pair in replacements)
            {
                equipped.Add(pair.Key, pair.Value);
                pair.Value.Instance.SetActive(pair.Value.Item.Prefab.activeSelf);
            }
            SaveEquipment();
            LastError = string.Empty;
            return true;
        }

        public GameObject GetEquippedInstance(string slotId)
        {
            EnsureLoaded();
            return slotId != null && equipped.TryGetValue(slotId, out Equipped entry)
                ? entry.Instance : null;
        }

        private bool TryFindSocket(Transform root, string slotId, out Transform target)
        {
            target = null;
            if (root == null) return Reject("A model root is required.");
            foreach (WardrobeSocket socket in root.GetComponentsInChildren<WardrobeSocket>(true))
            {
                // An accessory may itself expose sockets, but those are not base-model slots.
                if (IsInsideEquippedAccessory(socket.transform)) continue;
                if (!string.Equals(socket.SlotId, slotId, StringComparison.Ordinal)) continue;
                if (target != null) return Reject($"Model has duplicate sockets for slot '{slotId}'.");
                target = socket.transform;
            }
            return target != null || Reject($"Model has no socket for slot '{slotId}'.");
        }

        private bool IsInsideEquippedAccessory(Transform candidate)
        {
            foreach (Equipped entry in equipped.Values)
                if (entry.Instance != null && candidate.IsChildOf(entry.Instance.transform)) return true;
            return false;
        }

        private bool ValidateItem(WardrobeItem item)
        {
            if (item == null) return Reject("An item definition is required.");
            if (string.IsNullOrWhiteSpace(item.SlotId)) return Reject("The item needs a slot ID.");
            if (item.Prefab == null) return Reject($"Item '{item.name}' has no prefab.");
            if (!Finite(item.LocalPosition) || !Finite(item.LocalEulerAngles) || !Finite(item.LocalScale))
                return Reject($"Item '{item.name}' has a non-finite placement.");
            if (Mathf.Abs(item.LocalScale.x) < 0.000001f || Mathf.Abs(item.LocalScale.y) < 0.000001f
                || Mathf.Abs(item.LocalScale.z) < 0.000001f)
                return Reject($"Item '{item.name}' has a zero scale axis.");
            return true;
        }

        private bool TryCreate(WardrobeItem item, Transform socket, out GameObject instance)
        {
            instance = null;
            var staging = new GameObject("Wardrobe staging");
            staging.SetActive(false);
            try
            {
                instance = Instantiate(item.Prefab, staging.transform, false);
                instance.SetActive(false);
                instance.name = item.Prefab.name;
                instance.transform.SetParent(socket, false);
                instance.transform.localPosition = item.LocalPosition;
                instance.transform.localRotation = Quaternion.Euler(item.LocalEulerAngles);
                instance.transform.localScale = item.LocalScale;
                return true;
            }
            catch (Exception exception)
            {
                RemoveInstance(instance);
                instance = null;
                return Reject($"Cannot create item '{item.name}': {exception.Message}");
            }
            finally { RemoveInstance(staging); }
        }

        private bool Reject(string reason)
        {
            LastError = reason;
            return false;
        }

        private static bool Finite(Vector3 value)
        {
            return !float.IsNaN(value.x) && !float.IsInfinity(value.x)
                && !float.IsNaN(value.y) && !float.IsInfinity(value.y)
                && !float.IsNaN(value.z) && !float.IsInfinity(value.z);
        }

        private static void RemoveInstance(GameObject instance)
        {
            if (instance == null) return;
            instance.SetActive(false);
            if (Application.isPlaying) Destroy(instance);
            else DestroyImmediate(instance);
        }

        private void OnDestroy()
        {
            EnsureLoaded();
            // Accessories can live under a separate model root, so destroying the wardrobe
            // owner must also release those instances. Never destroy item definitions/prefabs.
            foreach (Equipped entry in equipped.Values) RemoveInstance(entry.Instance);
            equipped.Clear();
        }
    }
}
