using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy
{
    [DisallowMultipleComponent]
    public sealed class FenceRoute : MonoBehaviour
    {
        [SerializeField] private FenceBank bank;
        [SerializeField] private List<Transform> points = new List<Transform>();
        [SerializeField, HideInInspector] private List<RouteBranch> branches = new List<RouteBranch>();
        [SerializeField] private int seed = 123;
        [SerializeField, Min(.2f)] private float height = 1.2f;
        [SerializeField] private bool snapToGround = true;
        [SerializeField] private bool startPost = true;
        [SerializeField] private bool endPost = true;
        public bool StartPost => startPost;
        public bool EndPost => endPost;
        public float Height => height;
        public bool SnapToGround => snapToGround;
        [Tooltip("Only these terrain colliders can receive posts; generated fence collision is ignored.")]
        [SerializeField] private Collider[] ground = Array.Empty<Collider>();
        [SerializeField, Min(.1f)] private float rayAbove = 20;
        [SerializeField, Min(.1f)] private float rayBelow = 60;
        [SerializeField, Range(0, 60)] private float maxSlope = 35;
        [Tooltip("Reject a span when intermediate ground differs this much from its straight base line.")]
        [SerializeField, Min(.01f)] private float groundTolerance = .25f;
        [SerializeField, HideInInspector] private Transform generated;
        public FenceBank Bank => bank;
        public IReadOnlyList<Transform> Points => points;
        public IReadOnlyList<RouteBranch> Branches => branches;
        public int Seed => seed;
        public Collider[] Ground => ground;
        public float RayAbove => rayAbove;
        public float RayBelow => rayBelow;
        public float MaxSlope => maxSlope;
        public float GroundTolerance => groundTolerance;
        public Transform Generated => generated;
    }

}
