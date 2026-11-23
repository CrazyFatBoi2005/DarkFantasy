using UnityEngine;
namespace DarkFantasy
{
    public sealed class FencePoint : MonoBehaviour
    {
        [SerializeField, Range(.25f, 3f)] private float heightMultiplier = 1;
        [Tooltip("Vertical offset from ground at this point. Interpolated along the route.")]
        [SerializeField] private float baseOffset;
        [SerializeField, Tooltip("Block walking through or stepping up the rails on spans starting at this point, including its branches.")]
        private bool solidToNext;
        public bool SolidToNext => solidToNext;
        public float HeightMultiplier => heightMultiplier;
        public float BaseOffset => baseOffset;
    }
}
