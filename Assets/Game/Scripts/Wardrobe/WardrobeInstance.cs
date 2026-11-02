using UnityEngine;

namespace DarkFantasy.Wardrobe
{
    /// <summary>Marks an equipped hierarchy so its meshes/bones never masquerade as base-model anchors.</summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class WardrobeInstance : MonoBehaviour { }
}
