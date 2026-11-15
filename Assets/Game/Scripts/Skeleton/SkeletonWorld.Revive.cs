using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Skeleton
{
    public sealed partial class SkeletonWorld
    {
        public const float ReviveSeconds = 5f;
        internal const float ReviveFloorClearance = .045f;
        private struct ReviveAttempt
        {
            public ulong Skull;
            public uint Revision;
            public double Start;
            public Vector3 Position, HelperPosition;
            public Quaternion Rotation;
        }

        private readonly Dictionary<ulong, ReviveAttempt> revives = new();
        private readonly List<ulong> changedRevives = new();
        internal double ReviveClock => Online ? NetworkManager.ServerTime.Time : Time.timeAsDouble;

        public bool CanStartRevive(ulong helperId)
        {
            var helper = Body(helperId);
            if (!helper || !helper.CanInteract || helper.Health <= 0f) return false;
            var part = Carried(helperId);
            if (!part || part.Slot != SkeletonSlot.Skull || part.OriginalBodyId == helperId) return false;
            var friend = Body(part.OriginalBodyId);
            return friend && friend.AshDead && TryReviveSpot(helper, friend, out _);
        }

        public void SetReviveHeld(ulong helper, bool held)
        {
            if (Authority) SetReviveHeldServer(helper, held, Online ? NetworkManager.LocalClientId : 0);
            else if (IsSpawned) ReviveHeldRpc(helper, held);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void ReviveHeldRpc(ulong helper, bool held, RpcParams rpc = default) =>
            SetReviveHeldServer(helper, held, rpc.Receive.SenderClientId);

        private void SetReviveHeldServer(ulong helperId, bool held, ulong sender)
        {
            var helper = Body(helperId);
            if (!Authorized(helper, sender)) return;
            if (!held)
            {
                if (revives.Remove(helperId)) Publish();
                return;
            }
            if (revives.ContainsKey(helperId) || !helper.CanInteract || helper.Health <= 0f) return;
            var part = state.Carried(helperId);
            if (part == null || part.Slot != SkeletonSlot.Skull || part.OriginalBody == helperId) return;
            var friend = Body(part.OriginalBody);
            if (!friend || !friend.AshDead || !TryReviveSpot(helper, friend, out var position)) return;
            revives.Add(helperId, new ReviveAttempt
            {
                Skull = part.Id, Revision = part.Revision,
                Start = System.Math.Max(.00001, ReviveClock),
                Position = position, HelperPosition = helper.transform.position,
                Rotation = helper.transform.rotation
            });
            Publish();
        }

        private void TickRevives()
        {
            if (revives.Count == 0) return;
            changedRevives.Clear();
            foreach (var pair in revives)
            {
                var helper = Body(pair.Key);
                var attempt = pair.Value;
                var part = state.Get(attempt.Skull);
                var friend = part == null ? null : Body(part.OriginalBody);
                if (!helper || !helper.CanInteract || helper.Health <= 0f || !friend || !friend.AshDead ||
                    part.Location != PartLocation.Carried || part.Target != pair.Key || part.Revision != attempt.Revision ||
                    (helper.transform.position - attempt.HelperPosition).sqrMagnitude > .16f ||
                    Quaternion.Angle(helper.transform.rotation, attempt.Rotation) > 32f)
                {
                    changedRevives.Add(pair.Key);
                    continue;
                }
                if (ReviveClock - attempt.Start < ReviveSeconds) continue;
                changedRevives.Add(pair.Key);
                if (!ClearReviveSpot(friend, attempt.Position)) continue;
                if (!state.Install(part.Id, part.Revision, pair.Key, friend.BodyId, false)) continue;

                float donation = helper.Health * .5f;
                helper.Health -= donation;
                friend.Health = donation;
                Part(part.Id)?.ResetDeathFlight();
                friend.FinishRevive(attempt.Position, attempt.Rotation);
            }
            if (changedRevives.Count == 0) return;
            foreach (var id in changedRevives) revives.Remove(id);
            Publish();
        }

        private bool TryReviveSpot(SkeletonBody helper, SkeletonBody friend, out Vector3 position)
        {
            var helperCapsule = helper.GetComponent<CharacterController>();
            var friendCapsule = friend.GetComponent<CharacterController>();
            float spacing = (helperCapsule ? helperCapsule.radius : .3f) +
                (friendCapsule ? friendCapsule.radius : .3f) + .08f;
            float firstDistance = Mathf.Max(.82f, spacing);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                var front = helper.transform.position + helper.transform.forward * (firstDistance + attempt * .18f);
                position = default;
                bool found = false;
                foreach (var hit in Physics.RaycastAll(front + Vector3.up, Vector3.down, 2f, groundMask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.normal.y < .65f || hit.collider.GetComponentInParent<SkeletonBody>() ||
                        hit.collider.GetComponentInParent<SkeletonPartView>()) continue;
                    var candidate = hit.point + Vector3.up * ReviveFloorClearance;
                    if (!ClearReviveSpot(friend, candidate)) continue;
                    if (!found || candidate.y > position.y) { position = candidate; found = true; }
                }
                if (found) return true;
            }
            position = default;
            return false;
        }

        private static bool ClearReviveSpot(SkeletonBody friend, Vector3 position)
        {
            var controller = friend.GetComponent<CharacterController>();
            float radius = controller ? Mathf.Max(.16f, controller.radius - .035f) : .25f;
            float height = controller ? controller.height : 1.65f;
            var lower = position + Vector3.up * (radius + .06f);
            var upper = position + Vector3.up * Mathf.Max(radius + .06f, height - radius);
            foreach (var shape in Physics.OverlapCapsule(lower, upper, radius, ~0, QueryTriggerInteraction.Ignore))
                if (!shape.transform.IsChildOf(friend.transform) && !shape.GetComponentInParent<SkeletonPartView>()) return false;
            return true;
        }
    }
}
