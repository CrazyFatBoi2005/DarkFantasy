using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Dark Fantasy/Environment Brush")]
    public sealed class EnvironmentBrush : MonoBehaviour
    {
        [Header("Placement")]
        [SerializeField] private GameObject[] prefabs = Array.Empty<GameObject>();
        [Tooltip("Disk radius in world metres, centred on the brush object.")]
        [SerializeField, Min(.1f)] private float radius = 5f;
        [Tooltip("Candidate placements per square metre before filtering.")]
        [SerializeField, Min(0)] private float density = .2f;
        [SerializeField] private int seed = 123;

        [Header("Surfaces")]
        [Tooltip("Raycasts only use these colliders.")]
        [SerializeField] private Collider[] surfaces = Array.Empty<Collider>();
        [Tooltip("Maximum vertical distance above or below the brush centre.")]
        [SerializeField, Min(.1f)] private float verticalReach = 5f;
        [SerializeField, Range(0, 89)] private float maximumSlope = 45f;

        [Header("Exclusions")]
        [Tooltip("Use boxes to reserve entrances, yards, and other areas.")]
        [SerializeField] private BoxCollider[] exclusions = Array.Empty<BoxCollider>();
        [Tooltip("Extra distance from roads and exclusions. Set to the radius of the larger prefabs in this brush.")]
        [SerializeField, Min(0)] private float clearance = .25f;
        [SerializeField, HideInInspector] private Transform generated;

        public IReadOnlyList<GameObject> Prefabs => prefabs;
        public float Radius => radius;
        public float Density => density;
        public int Seed => seed;
        public IReadOnlyList<Collider> Surfaces => surfaces;
        public float VerticalReach => verticalReach;
        public float MaximumSlope => maximumSlope;
        public IReadOnlyList<BoxCollider> Exclusions => exclusions;
        public float Clearance => clearance;
        public Transform Generated => generated;
    }
}
