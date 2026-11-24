using UnityEngine;

namespace DarkFantasy
{
    public enum TraversalSpanShape
    {
        Stairs,
        Ramp
    }

    [DisallowMultipleComponent]
    public sealed class TraversalSpan : MonoBehaviour
    {
        public const float MinimumDepth = .01f;

        [Header("Landings")]
        [SerializeField, Tooltip("Walking-surface edge of the first landing, relative to this object.")]
        private Vector3 firstLanding;
        [SerializeField, Tooltip("Walking-surface edge of the second landing, relative to this object.")]
        private Vector3 secondLanding = new Vector3(0f, 1.12f, 2.4f);

        [Header("Geometry")]
        [SerializeField] private TraversalSpanShape shape;
        [SerializeField, Min(TraversalSpanLayout.MinimumWidth)] private float width = 1.6f;
        [SerializeField, Min(TraversalSpanLayout.MinimumRiserLimit), Tooltip("The number of steps is chosen so every riser is at or below this height.")]
        private float maximumRiser = .16f;
        [SerializeField, Min(MinimumDepth), Tooltip("Foundation depth below the lower stair landing, or thickness perpendicular to the ramp surface.")]
        private float depth = .2f;
        [SerializeField] private Material material;
        [SerializeField, HideInInspector] private Transform generated;

        public Vector3 FirstLanding => transform.TransformPoint(firstLanding);
        public Vector3 SecondLanding => transform.TransformPoint(secondLanding);
        public TraversalSpanShape Shape => shape;
        public float Depth => depth;
        public Material Material => material;
        public Transform Generated => generated;

        public bool TryMeasure(out TraversalSpanLayout layout, out string error)
            => TraversalSpanLayout.TryMeasure(FirstLanding, SecondLanding, width, shape == TraversalSpanShape.Ramp,
                maximumRiser, out layout, out error);
    }
}
