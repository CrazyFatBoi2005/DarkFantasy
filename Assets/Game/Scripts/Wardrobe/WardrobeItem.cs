using UnityEngine;

namespace DarkFantasy.Wardrobe
{
    /// <summary>A reusable rigid accessory and its placement relative to a named model socket.</summary>
    [CreateAssetMenu(menuName = "Dark Fantasy/Wardrobe/Item", fileName = "WardrobeItem")]
    public sealed class WardrobeItem : ScriptableObject
    {
        public string SlotId;
        public GameObject Prefab;
        public Vector3 LocalPosition;
        public Vector3 LocalEulerAngles;
        public Vector3 LocalScale = Vector3.one;
    }
}
