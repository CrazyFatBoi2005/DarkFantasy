using UnityEngine;

namespace DarkFantasy.Wardrobe
{
    /// <summary>
    /// Identifies an attachment transform. Author this below a bone or any other model anchor;
    /// socket placement and scale belong to the model, not to a particular skeleton naming scheme.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WardrobeSocket : MonoBehaviour
    {
        public string SlotId;
    }
}
