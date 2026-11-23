using System;
using UnityEngine;

namespace DarkFantasy.Paths
{
    [Serializable]
    public sealed class WaypointPathBranch : RouteBranch
    {
        [SerializeField] private Transform endAnchor;
        [SerializeField] private bool preserveSourceCurve;
        [SerializeField, Min(.05f)] private float width = 2;
        [SerializeField, Min(.01f)] private float edgeSoftness = .35f;
        [SerializeField, Range(0, 1)] private float smoothness = .65f;

        public override Transform EndAnchor => endAnchor;
        public bool PreserveSourceCurve => preserveSourceCurve;
        public float Width(WaypointPath path) => preserveSourceCurve ? width : path.Width;
        public float EdgeSoftness(WaypointPath path) => preserveSourceCurve ? edgeSoftness : path.EdgeSoftness;
        public float Smoothness(WaypointPath path) => preserveSourceCurve ? smoothness : path.Smoothness;
    }
}
