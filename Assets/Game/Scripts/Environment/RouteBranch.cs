using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy
{
    [Serializable]
    public class RouteBranch
    {
        [SerializeField] private Transform anchor;
        [SerializeField] private List<Transform> points = new List<Transform>();

        public Transform Anchor => anchor;
        public virtual Transform EndAnchor => null;
        public IReadOnlyList<Transform> Points => points;

        // A branch can only attach to a point that already belongs to the route.
        public static bool TryGetChains(IReadOnlyList<Transform> main, IReadOnlyList<RouteBranch> branches,
            out List<IReadOnlyList<Transform>> chains, out string error)
        {
            chains = new List<IReadOnlyList<Transform>> { main };
            error = null;
            var knownPoints = new HashSet<Transform>();
            foreach (var point in main)
            {
                if (!point || (!knownPoints.Add(point) && branches.Count > 0))
                {
                    error = "Remove missing or repeated main route points before rebuilding.";
                    return false;
                }
            }

            for (int i = 0; i < branches.Count; i++)
            {
                var branch = branches[i];
                if (branch == null || !branch.Anchor || !knownPoints.Contains(branch.Anchor) || branch.Points.Count == 0)
                {
                    error = $"Branch {i + 1} needs an existing anchor and at least one new point.";
                    return false;
                }

                var chain = new List<Transform> { branch.Anchor };
                foreach (var point in branch.Points)
                {
                    if (!point || !knownPoints.Add(point))
                    {
                        error = $"Branch {i + 1} has a missing or repeated point.";
                        return false;
                    }
                    chain.Add(point);
                }
                chains.Add(chain);
            }

            return true;
        }
    }
}
