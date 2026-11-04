using UnityEngine;

namespace DarkFantasy.Teeth
{
    /// <summary>Authored upper/lower dental arches, normalized to measured head size.</summary>
    [DisallowMultipleComponent]
    public sealed class ToothMouthLayout : MonoBehaviour
    {
        [Tooltip("Rebuild sockets after editing. Total capacity must not exceed 64.")]
        [Range(1, 32)] public int upperTeeth = 17;
        [Range(1, 32)] public int lowerTeeth = 16;
        [Tooltip("Head-bone offset in character right/up/forward axes, multiplied by measured head size.")]
        public Vector3 mouthOffset = new Vector3(0f, .063f, .37f);
        [Range(.02f, .8f)] public float rowWidth = .28f;
        [Range(.01f, .3f)] public float rowGap = .085f;
        [Range(.01f, .2f)] public float toothSize = .036f;
        [Tooltip("Small depth curve along each row; positive edges recede inside mouth.")]
        [Range(0f, .2f)] public float arcDepth = .16f;
    }
}
