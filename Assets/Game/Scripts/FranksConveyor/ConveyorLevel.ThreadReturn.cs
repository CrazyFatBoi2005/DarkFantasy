using System.Collections.Generic;
using DarkFantasy.Skeleton;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorLevel
    {
        [Header("Thread return")]
        [SerializeField, Tooltip("Trigger boxes that mark irrecoverable falls.")]
        private BoxCollider[] threadFallAreas = System.Array.Empty<BoxCollider>();
        [SerializeField, Tooltip("Parent of the authored return supports. Direct children of a support mark landing points.")]
        private Transform threadReturnSupports;

        private ThreadReturnSupport[] supports = System.Array.Empty<ThreadReturnSupport>();
        private const float ReturnSeconds = .65f;

        private void LoadThreadReturnSupports()
        {
            if (threadReturnSupports) supports = threadReturnSupports.GetComponentsInChildren<ThreadReturnSupport>(true);
        }

        private BoxCollider FindThreadFallArea(Vector3 position)
        {
            foreach (var area in threadFallAreas)
                if (ThreadReturnSupport.Contains(area, position)) return area;
            return null;
        }

        private void OnDrawGizmosSelected()
        {
            var matrix = Gizmos.matrix;
            var color = Gizmos.color;
            Gizmos.color = Color.red;
            foreach (var area in threadFallAreas)
            {
                if (!area) continue;
                Gizmos.matrix = area.transform.localToWorldMatrix;
                Gizmos.DrawWireCube(area.center, area.size);
            }
            Gizmos.matrix = matrix;
            Gizmos.color = color;
        }

        private readonly Dictionary<ulong, List<int>> visitedPierSupport = new();
        private readonly Dictionary<ulong, (float ready, BoxCollider area)> pendingReturn = new();
        private readonly HashSet<ulong> failedReturn = new();
        private readonly List<ulong> finishedReturns = new();
        private readonly List<Vector3> landedThisTick = new();

        private bool LegacyWaterReturnApplies()
        {
            if (!player.TryGetComponent<SkeletonBody>(out var body)) return true;
            return !body.AshDead && !FindThreadFallArea(player.position);
        }

        void FixedUpdate()
        {
            if (!skeletonWorld || !skeletonWorld.Authority || supports.Length == 0) return;
            foreach (var body in skeletonWorld.Bodies)
            {
                if (!body || !body.gameObject.activeInHierarchy) continue;
                var skull = skeletonWorld.Part(body.BodyId * 3);
                if (!skull || skull.Returning) continue;
                if (skull.Location == PartLocation.World)
                {
                    RememberSupportsAt(body.BodyId, skull.transform.position);
                    continue;
                }
                if (skull.Location != PartLocation.Installed || skull.Target != body.BodyId || body.AshDead) continue;

                var position = body.transform.position;
                if (body.TryGetComponent<CharacterController>(out var controller) && controller.enabled)
                    RememberSupportsAt(body.BodyId, position, controller.isGrounded);
                var area = FindThreadFallArea(position);
                if (area && body.TryDie()) BeginPierReturn(skull, area);
            }

            landedThisTick.Clear();
            foreach (var entry in pendingReturn)
            {
                if (Time.fixedUnscaledTime < entry.Value.ready) continue;
                var skull = skeletonWorld.Part(entry.Key * 3);
                Vector3 destination = default;
                bool safe = skull && TryPierLanding(entry.Key, entry.Value.area, out destination);
                if (safe) landedThisTick.Add(destination);
                skeletonWorld.EndSkullReturn(skull, safe ? destination : null);
                if (!safe) ReportBlockedReturn(entry.Key);
                finishedReturns.Add(entry.Key);
            }
            foreach (var bodyId in finishedReturns) pendingReturn.Remove(bodyId);
            finishedReturns.Clear();
            landedThisTick.Clear();
        }

        private void OnEnable()
        {
            if (skeletonWorld && supports.Length > 0) skeletonWorld.RecoverLostSkull = TryReturnPierSkull;
        }

        private void OnDisable()
        {
            if (!skeletonWorld) return;
            if (skeletonWorld.RecoverLostSkull == TryReturnPierSkull) skeletonWorld.RecoverLostSkull = null;
            foreach (var id in pendingReturn.Keys) skeletonWorld.EndSkullReturn(skeletonWorld.Part(id * 3), null);
            pendingReturn.Clear();
        }

        private bool TryReturnPierSkull(SkeletonPartView skull)
        {
            var area = FindThreadFallArea(skull.transform.position);
            if (!isActiveAndEnabled || !area) return false;
            BeginPierReturn(skull, area);
            return true;
        }

        private void BeginPierReturn(SkeletonPartView skull, BoxCollider area)
        {
            if (pendingReturn.ContainsKey(skull.OriginalBodyId)) return;
            if (!TryPierLanding(skull.OriginalBodyId, area, out var destination))
            {
                ReportBlockedReturn(skull.OriginalBodyId);
                return;
            }
            if (skeletonWorld.BeginSkullReturn(skull, destination))
            {
                failedReturn.Remove(skull.OriginalBodyId);
                pendingReturn.Add(skull.OriginalBodyId, (Time.fixedUnscaledTime + ReturnSeconds, area));
            }
        }

        private void ReportBlockedReturn(ulong bodyId)
        {
            if (!failedReturn.Add(bodyId)) return;
            Debug.LogWarning($"[DarkFantasy] Thread return: no safe landing in the fall route for player {bodyId}.", this);
            Say("Нить не нашла свободную опору.");
        }

        private void RememberSupportsAt(ulong bodyId, Vector3 position, bool grounded = false)
        {
            for (int i = 0; i < supports.Length; i++)
            {
                if (!supports[i] || !supports[i].Contains(position)) continue;
                // The owner's grounded flag is not replicated to the host.
                if (grounded || Physics.Raycast(position + Vector3.up * .08f, Vector3.down,
                    out var floor, .3f, ~0, QueryTriggerInteraction.Ignore) && ThreadReturnSupport.IsStationaryFloor(floor))
                    RememberSupport(bodyId, i);
            }
        }

        private void RememberSupport(ulong bodyId, int index)
        {
            if (!visitedPierSupport.TryGetValue(bodyId, out var visited))
                visitedPierSupport.Add(bodyId, visited = new List<int>());
            if (visited.Count != 0 && visited[visited.Count - 1] == index) return;
            visited.Remove(index);
            visited.Add(index);
        }

        private bool TryPierLanding(ulong bodyId, BoxCollider area, out Vector3 position)
        {
            position = default;
            if (!area || !area.transform.parent) return false;
            var route = area.transform.parent;
            if (visitedPierSupport.TryGetValue(bodyId, out var visited))
                for (int i = visited.Count - 1; i >= 0; i--)
                {
                    var support = supports[visited[i]];
                    if (support && support.transform.IsChildOf(route) && support.TryLanding(out position, IsBlockedLanding))
                        return true;
                }
            // The first support in this route is safe to use before any visit.
            foreach (var support in supports)
                if (support && support.transform.IsChildOf(route)) return support.TryLanding(out position, IsBlockedLanding);
            return false;
        }

        private bool IsBlockedLanding(Vector3 position)
        {
            if (FindThreadFallArea(position)) return true;
            foreach (var landing in landedThisTick)
                if ((landing - position).sqrMagnitude < .4f * .4f) return true;
            return false;
        }

    }
}
