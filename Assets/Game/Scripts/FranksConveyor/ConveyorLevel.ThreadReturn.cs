using System.Collections.Generic;
using DarkFantasy.Skeleton;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorLevel
    {
        private Bounds lowerFallArea;
        private Bounds[] pierSupports = System.Array.Empty<Bounds>();

        private void ConfigureLowerReturns()
        {
            if (gameObject.scene.name != "FranksConveyor") return;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "Lower bunker | north bypass and south shift" || !root.activeSelf) continue;
                var lower = root.transform.position;
                // shortcut: bounds follow the current bunker layout; move them into scene anchors when covering the next sector.
                pierSupports = new[]
                {
                    new Bounds(lower + new Vector3(0, .35f, 7.62f), new Vector3(2.1f, 1.1f, 1.1f)),
                    new Bounds(lower + new Vector3(30, .35f, 18.83f), new Vector3(1.4f, 1.1f, 2f)),
                    new Bounds(lower + new Vector3(30, .35f, 31.58f), new Vector3(1.4f, 1.1f, 2f)),
                    new Bounds(lower + new Vector3(18, .35f, 44.75f), new Vector3(2.4f, 1.1f, 1.5f)),
                };
                lowerFallArea.SetMinMax(lower + new Vector3(-40, -1000, -5), lower + new Vector3(43, -1.25f, 66));
                break;
            }
        }

        private const float ReturnSeconds = .65f;
        private const float SkullRadius = .16f;
        private readonly Dictionary<ulong, List<int>> visitedPierSupport = new();
        private readonly Dictionary<ulong, float> pendingReturn = new();
        private readonly HashSet<ulong> failedReturn = new();
        private readonly List<ulong> finishedReturns = new();

        private bool LegacyWaterReturnApplies()
        {
            if (player.TryGetComponent<SkeletonBody>(out var body) && body.AshDead) return false;
            if (!lowerFallArea.Contains(player.position) || !body || !skeletonWorld) return true;
            return skeletonWorld.Authority && !visitedPierSupport.ContainsKey(body.BodyId);
        }

        void FixedUpdate()
        {
            if (!skeletonWorld || !skeletonWorld.Authority || pierSupports.Length == 0) return;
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
                if (!lowerFallArea.Contains(position) || !visitedPierSupport.ContainsKey(body.BodyId)) continue;
                if (!TryPierLanding(body.BodyId, out _)) ReportBlockedReturn(body.BodyId);
                else if (body.TryDie()) TryReturnPierSkull(skull);
            }

            foreach (var entry in pendingReturn)
            {
                if (Time.fixedUnscaledTime < entry.Value) continue;
                var skull = skeletonWorld.Part(entry.Key * 3);
                bool safe = TryPierLanding(entry.Key, out var destination);
                skeletonWorld.EndSkullReturn(skull, safe ? destination : null);
                if (!safe) ReportBlockedReturn(entry.Key);
                finishedReturns.Add(entry.Key);
            }
            foreach (var bodyId in finishedReturns) pendingReturn.Remove(bodyId);
            finishedReturns.Clear();
        }

        private void OnEnable()
        {
            if (skeletonWorld && pierSupports.Length > 0) skeletonWorld.RecoverLostSkull = TryReturnPierSkull;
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
            if (!isActiveAndEnabled || !lowerFallArea.Contains(skull.transform.position) || !visitedPierSupport.ContainsKey(skull.OriginalBodyId))
                return false;
            if (pendingReturn.ContainsKey(skull.OriginalBodyId)) return true;
            if (!TryPierLanding(skull.OriginalBodyId, out var destination))
            {
                ReportBlockedReturn(skull.OriginalBodyId);
                return true;
            }
            if (skeletonWorld.BeginSkullReturn(skull, destination))
            {
                failedReturn.Remove(skull.OriginalBodyId);
                pendingReturn.Add(skull.OriginalBodyId, Time.fixedUnscaledTime + ReturnSeconds);
            }
            return true;
        }

        private void ReportBlockedReturn(ulong bodyId)
        {
            if (!failedReturn.Add(bodyId)) return;
            Debug.LogWarning($"[DarkFantasy] Thread return: no safe lower pier landing for player {bodyId}.", this);
            Say("Нить не нашла свободную опору.");
        }

        private void RememberSupportsAt(ulong bodyId, Vector3 position, bool grounded = false)
        {
            for (int i = 0; i < pierSupports.Length; i++)
            {
                if (!pierSupports[i].Contains(position)) continue;
                // The owner's grounded flag is not replicated to the host.
                if (grounded || Physics.Raycast(position + Vector3.up * .08f, Vector3.down,
                    out var floor, .3f, ~0, QueryTriggerInteraction.Ignore) && IsStationaryFloor(floor))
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

        private bool TryPierLanding(ulong bodyId, out Vector3 position)
        {
            position = default;
            if (!visitedPierSupport.TryGetValue(bodyId, out var visited)) return false;
            for (int i = visited.Count - 1; i >= 0; i--)
                if (TryLanding(pierSupports[visited[i]], out position)) return true;
            return false;
        }

        private static bool IsStationaryFloor(RaycastHit floor) =>
            floor.normal.y >= .85f && !floor.rigidbody && !floor.collider.GetComponentInParent<RuneFreightLift>() &&
            !floor.collider.GetComponentInParent<CharacterController>();

        public static bool TryLanding(Bounds support, out Vector3 position)
        {
            // Three separate spots let simultaneous returns land without sharing a collider.
            for (int slot = 0; slot < 3; slot++)
            {
                var origin = support.center;
                origin.x += (slot == 0 ? 0 : slot == 1 ? -1 : 1) * support.extents.x * .75f;
                origin.y = support.max.y;
                if (!Physics.Raycast(origin, Vector3.down, out var floor, support.size.y, ~0, QueryTriggerInteraction.Ignore)
                    || floor.point.y > support.center.y - .15f || !IsStationaryFloor(floor)) continue;
                var landing = floor.point + Vector3.up * (SkullRadius + .045f);
                if (Physics.CheckSphere(landing, SkullRadius + .018f, ~0, QueryTriggerInteraction.Ignore)) continue;
                position = landing;
                return true;
            }

            position = default;
            return false;
        }
    }
}
