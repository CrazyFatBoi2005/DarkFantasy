using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy
{
    [Serializable]
    public sealed class RouteBranch
    {
        [SerializeField] private Transform anchor;
        [SerializeField] private List<Transform> points = new List<Transform>();

        public Transform Anchor => anchor;
        public IReadOnlyList<Transform> Points => points;
    }
}
