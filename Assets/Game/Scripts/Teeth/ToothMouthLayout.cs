using UnityEngine;

namespace DarkFantasy.Teeth
{
    /// <summary>Authoring values normalized to measured head size; not a balance-approved slot count.</summary>
    [DisallowMultipleComponent]
    public sealed class ToothMouthLayout : MonoBehaviour
    {
        [Tooltip("Prototype count only. Rebuild sockets in editor after editing. Maximum 32 per row.")]
        [Range(1, 32)] public int prototypeTeethPerRow = 4;
        [Tooltip("Head-bone offset in character right/up/forward axes, multiplied by measured head size.")]
        public Vector3 mouthOffset = new Vector3(0f, .14f, .42f);
        [Range(.02f, .8f)] public float rowWidth = .28f;
        [Range(.01f, .3f)] public float rowGap = .065f;
        [Range(.01f, .2f)] public float toothSize = .065f;
        [Tooltip("Small depth curve along each row; positive edges recede inside mouth.")]
        [Range(0f, .2f)] public float arcDepth = .035f;
    }
}
