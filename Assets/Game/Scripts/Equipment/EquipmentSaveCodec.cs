using UnityEngine;

namespace DarkFantasy.Equipment
{
    /// <summary>Versioned save boundary; the game chooses persistence location and authenticated player identity.</summary>
    public static class EquipmentSaveCodec
    {
        public static string Encode(EquipmentSnapshot snapshot, EquipmentCatalog catalog)
        {
            if (!snapshot.Validate(catalog)) throw new System.ArgumentException("Cannot save invalid equipment.");
            return JsonUtility.ToJson(snapshot);
        }
        public static bool TryDecode(string json, EquipmentCatalog catalog, out EquipmentSnapshot snapshot)
        {
            snapshot = default;
            if (string.IsNullOrWhiteSpace(json) || json.Length > 4096) return false;
            try
            {
                var parsed = JsonUtility.FromJson<EquipmentSnapshot>(json);
                if (!parsed.Validate(catalog)) return false;
                snapshot = parsed; return true;
            }
            catch (System.ArgumentException) { return false; }
        }
    }
}
