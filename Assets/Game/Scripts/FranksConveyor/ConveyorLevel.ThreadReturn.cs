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
        [SerializeField, Tooltip("One protected stationary support under each fall route. It must stay open even when ordinary supports close.")]
        private ThreadReturnSupport[] threadReturnReserves = System.Array.Empty<ThreadReturnSupport>();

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
        private readonly List<(SkeletonPartView skull, BoxCollider area)> fallingThisTick = new();

        private bool LegacyWaterReturnApplies()
        {
            if (!player.TryGetComponent<SkeletonBody>(out var body)) return true;
            return !body.AshDead && !FindThreadFallArea(player.position);
        }

        void FixedUpdate()
        {
            if (!skeletonWorld || !skeletonWorld.Authority) return;
            SyncCheckpointMembers();
            if (TryResetDeadParty()) return;
            if (supports.Length == 0) return;
            foreach (var body in skeletonWorld.Bodies)
            {
                if (!body || !body.gameObject.activeInHierarchy || GuardCheckpointFall(body)) continue;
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
                if (area && body.TryDie()) fallingThisTick.Add((skull, area));
            }

            if (TryResetDeadParty())
            {
                fallingThisTick.Clear();
                return;
            }
            foreach (var fall in fallingThisTick) BeginPierReturn(fall.skull, fall.area);
            fallingThisTick.Clear();
            landedThisTick.Clear();
            foreach (var entry in pendingReturn)
            {
                if (Time.fixedUnscaledTime < entry.Value.ready) continue;
                var skull = skeletonWorld.Part(entry.Key * 3);
                if (skull)
                {
                    if (!TryPierLanding(entry.Key, entry.Value.area, out var destination, out var overlaps))
                    {
                        ReportBlockedReturn(entry.Key);
                        continue;
                    }
                    landedThisTick.Add(destination);
                    skeletonWorld.EndSkullReturn(skull, destination, overlaps);
                }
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
            ReleaseNightBlackoutInput();
            hunt?.ReleaseGrab();
            if (partyFailure) partyFailure.Stop();
            if (skeletonWorld && skeletonWorld.Authority) FinishPartyRollback();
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
            if (!TryPierLanding(skull.OriginalBodyId, area, out var destination, out _))
            {
                ReportBlockedReturn(skull.OriginalBodyId);
                return;
            }
            if (skeletonWorld.BeginSkullReturn(skull, destination))
            {
                var returningBody = skeletonWorld.Body(skull.OriginalBodyId);
                if (returningBody) PlayPersonalFarmCue(FarmCue.Return, returningBody.transform);
                failedReturn.Remove(skull.OriginalBodyId);
                pendingReturn.Add(skull.OriginalBodyId, (Time.fixedUnscaledTime + ReturnSeconds, area));
            }
        }

        private void ReportBlockedReturn(ulong bodyId)
        {
            if (!failedReturn.Add(bodyId)) return;
            Debug.LogError($"[DarkFantasy] Thread return reserve has no valid floor/clearance for player {bodyId}. Check the route's reserve setup.", this);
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

        private bool TryPierLanding(ulong bodyId, BoxCollider area, out Vector3 position, out Collider[] transientOverlaps)
        {
            position = default;
            transientOverlaps = null;
            if (!area || !area.transform.parent) return false;
            var route = area.transform.parent;
            if (visitedPierSupport.TryGetValue(bodyId, out var visited))
                for (int i = visited.Count - 1; i >= 0; i--)
                {
                    var support = supports[visited[i]];
                    if (support && support.transform.IsChildOf(route) && support.TryLanding(out position, IsBlockedLanding))
                        return true;
                }
            foreach (var reserve in threadReturnReserves)
                if (reserve && reserve.transform.IsChildOf(route) &&
                    reserve.TryReserveLanding(IsBlockedLanding, out position, out transientOverlaps)) return true;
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
