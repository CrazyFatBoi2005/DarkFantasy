using UnityEngine;
namespace DarkFantasy
{
    public sealed class FencePoint : MonoBehaviour
    {
        [SerializeField, Range(.25f, 3f)] private float heightMultiplier = 1;
        [Tooltip("Vertical offset from ground at this point. Interpolated along the route.")]
        [SerializeField] private float baseOffset;
        public float HeightMultiplier => heightMultiplier;
        public float BaseOffset => baseOffset;
    }
}
