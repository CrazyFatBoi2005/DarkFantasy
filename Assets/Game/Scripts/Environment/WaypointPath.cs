using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Paths
{
    [DisallowMultipleComponent]
    public sealed class WaypointPath : MonoBehaviour
    {
        [Header("Route — rebuild explicitly in the Inspector")]
        [Tooltip("Ordered points of the main path. Add branches from a selected point using the route editor.")]
        [SerializeField] private List<Transform> points = new List<Transform>();
        [SerializeField, HideInInspector] private List<WaypointPathBranch> branches = new List<WaypointPathBranch>();
        [SerializeField, HideInInspector] private List<Transform> curveJunctions = new List<Transform>();
        [SerializeField, Min(.05f)] private float width = 2f;
        [Tooltip("Distance trimmed from each corner for a quadratic rounded bend. Zero gives straight segments.")]
        [SerializeField, HideInInspector, Min(0)] private float cornerRadius = 1.5f;
        [Tooltip("Maximum grid spacing along and across the path. Smaller values follow uneven ground more closely.")]
        [SerializeField, HideInInspector, Min(.05f)] private float sampleSpacing = .4f;
        [SerializeField, Range(0,1), Tooltip("How much each corner is rounded. Zero follows straight segments; one uses the largest local rounded bend.")]
        private float smoothness = .65f;
        [SerializeField, Min(.01f), Tooltip("Soft blend from road soil to surrounding ground, in metres.")]
        private float edgeSoftness = .35f;
        [SerializeField, HideInInspector] private Material material;
        [Tooltip("World meters per repeat along UV.y. UV.x spans the complete width.")]
        [SerializeField, HideInInspector, Min(.01f)] private float textureLength = 2f;

        [Header("Ground — explicit allow-list and layer filter")]
        [Tooltip("Only these colliders may receive the path. Props and other paths are never queried implicitly.")]
        [SerializeField] private Collider[] groundColliders = new Collider[0];
        [SerializeField] private LayerMask groundLayers = ~0;
        [Tooltip("Ray starts this far above each authored sample's height.")]
        [SerializeField, HideInInspector, Min(.01f)] private float rayHeight = 20f;
        [Tooltip("Ray can continue this far below the authored sample's height.")]
        [SerializeField, HideInInspector, Min(.01f)] private float rayDepth = 60f;
        [SerializeField, HideInInspector, Range(0, 85)] private float maximumSlope = 60f;
        [Tooltip("Visual offset above terrain, in world vertical meters. Existing ground keeps its collision.")]
        [SerializeField, HideInInspector, Min(0)] private float surfaceOffset = .025f;
        [Tooltip("Reject triangles whose midpoint/centroid differs from ground by more than this distance.")]
        [SerializeField, HideInInspector, Min(.001f)] private float maximumGroundDeviation = .12f;

        [SerializeField, HideInInspector] private Mesh generatedMesh;
        [SerializeField, HideInInspector] private string meshOwnerId;
        [SerializeField, HideInInspector] private string buildSignature;
        [SerializeField, HideInInspector] private string lastBuildMessage;

        public IReadOnlyList<Transform> Points => points;
        public IReadOnlyList<WaypointPathBranch> Branches => branches;
        public IReadOnlyList<Transform> CurveJunctions => curveJunctions;
        public float Width => width;
        public float Smoothness => smoothness;
        public float EdgeSoftness => edgeSoftness;
        public float CornerRadius => cornerRadius;
        public float SampleSpacing => sampleSpacing;
        public Material Material => material;
        public float TextureLength => textureLength;
        public IReadOnlyList<Collider> GroundColliders => groundColliders;
        public LayerMask GroundLayers => groundLayers;
        public float RayHeight => rayHeight;
        public float RayDepth => rayDepth;
        public float MaximumSlope => maximumSlope;
        public float SurfaceOffset => surfaceOffset;
        public float MaximumGroundDeviation => maximumGroundDeviation;
        public Mesh GeneratedMesh => generatedMesh;
        public string MeshOwnerId => meshOwnerId;
        public string BuildSignature => buildSignature;
        public string LastBuildMessage => lastBuildMessage;
        // This component is serialized authoring data only: no Awake/Update or runtime mesh allocation.
    }
}
