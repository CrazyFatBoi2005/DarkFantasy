using System;
using System.Collections.Generic;
using DarkFantasy.Hints;
using Unity.Netcode.Components;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class FarmSheepRound
    {
        [Serializable]
        private struct QuarantineSlot
        {
            public Transform opening, door, seat;
            public BoxCollider interactionVolume;
            public HintSignal signal;
        }

        [Header("Surface sheep yard")]
        [SerializeField] private FarmPushGate pastureGate, healthyGate;
        [SerializeField] private BoxCollider healthyEnclosure;
        [SerializeField] private BoxCollider[] healthyTiePosts = Array.Empty<BoxCollider>();
        private bool focusedTie;
        internal IReadOnlyList<BoxCollider> TiePosts => healthyTiePosts;
        [SerializeField] private Transform pastureExit, pastureMouth, healthyMouth, healthyExit;
        [SerializeField] private Transform[] pastureWalk = Array.Empty<Transform>();
        [SerializeField] private Transform[] healthyWalk = Array.Empty<Transform>();
        [SerializeField] private QuarantineSlot[] quarantine = Array.Empty<QuarantineSlot>();
        [SerializeField] private HintSignal healthySignal;
        [SerializeField, Min(.1f)] private float roamSpeed = .65f;
        [SerializeField, Min(1f)] private float tetherRadius = 2.6f;

        private struct Roam
        {
            public Transform Target;
            public float NextChoice, LastProgress;
            public float TetherDetourUntil;
            public int Choices;
            public Vector3 Detour;
            public bool HasDetour;
            public Vector3? TetherDestination;
        }

        private Roam[] roam;
        private int pastureExiter = -1;
        private float pastureExitDeadline;
        private Quaternion[] cageOpenRotations;
        private bool[] cageAudioClosed;
        private float[] cageSafeToCloseAt;
        private const float CageClearanceDelay = .2f;
        private readonly Dictionary<ulong, HintSignal> destinationHints = new();

        private void InitializeYard()
        {
            roam = new Roam[animals.Length];
            if (pastureGate) pastureGate.SetFlock(animals);
            if (healthyGate) healthyGate.SetFlock(animals);
            // Removing a scene cage can leave an empty serialized slot.
            quarantine = Array.FindAll(quarantine, slot => slot.opening && slot.door && slot.seat);
            // Old authoring tools still create the original one-cage layout.
            if (quarantine.Length == 0 && cage && cageDoor && cageSeat)
                quarantine = new[] { new QuarantineSlot { opening = cage, door = cageDoor, seat = cageSeat } };
            cageOpenRotations = new Quaternion[quarantine.Length];
            cageAudioClosed = new bool[quarantine.Length];
            cageSafeToCloseAt = new float[quarantine.Length];
            for (int i = 0; i < quarantine.Length; i++)
            {
                var door = quarantine[i].door;
                // Keep the closed stop; mirror each authored open pose to reverse the closing swing.
                cageOpenRotations[i] = Quaternion.Inverse(door.localRotation);
                door.localRotation = cageOpenRotations[i];
            }
        }

        private void AdvancePastureTraffic()
        {
            if (!pastureGate || !pastureGate.Open || !pastureMouth || !pastureExit)
            {
                pastureExiter = -1;
                return;
            }

            bool Eligible(int i)
            {
                var sheep = animals[i];
                var position = sheep.transform.position;
                return flock[i].Status == Step.Waiting && !sheep.IsAnomalous && OnPastureSide(position) &&
                    (!healthyEnclosure || !InsidePen(healthyEnclosure, position));
            }
            const float handoffSeconds = 12f;
            if (pastureExiter >= 0 && Eligible(pastureExiter) && Time.time < pastureExitDeadline) return;

            // A single sheep claims the narrow approach; other sheep keep grazing until it clears the gate.
            int previous = pastureExiter;
            pastureExiter = -1;
            float best = float.PositiveInfinity;
            for (int i = 0; i < flock.Count; i++)
            {
                if (i == previous || !Eligible(i)) continue;
                var distance = (animals[i].transform.position - pastureMouth.position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                pastureExiter = i;
            }
            if (pastureExiter < 0 && previous >= 0 && Eligible(previous)) pastureExiter = previous;
            pastureExitDeadline = Time.time + handoffSeconds;
            if (pastureExiter >= 0) roam[pastureExiter] = default;
        }

        private const float BodyClearance = .55f;

        private bool OnPastureSide(Vector3 position)
            => Vector3.Dot(position - pastureGate.transform.position,
                Vector3.ProjectOnPlane(pastureExit.position - pastureMouth.position, Vector3.up).normalized) < BodyClearance;

        private void AdvanceRoaming(int index, SheepState state)
        {
            if (animals[index].IsAnomalous || pastureWalk.Length == 0 || healthyWalk.Length == 0) return;
            var sheep = animals[index];
            var p = sheep.transform.position;
            ref var walk = ref roam[index];
            bool inHealthy = healthyEnclosure && InsidePen(healthyEnclosure, p);
            if (state.Status == Step.Delivered && healthyEnclosure && !inHealthy)
                flock[index] = new SheepState { Owner = Nobody };

            float now = Time.time;
            if (walk.Target &&
                (walk.Target == pastureMouth && index != pastureExiter ||
                 walk.Target == pastureExit && !pastureGate.Open ||
                 walk.Target == healthyExit && !healthyGate.Open))
            {
                walk.Target = null;
                walk.HasDetour = false;
            }
            if (walk.Target)
            {
                var destination = walk.HasDetour ? walk.Detour : walk.Target.position;
                var to = Vector3.ProjectOnPlane(destination - p, Vector3.up);
                bool arrived = to.sqrMagnitude < .12f * .12f;
                if (walk.HasDetour && arrived)
                {
                    walk.HasDetour = false;
                    walk.LastProgress = now;
                }
                else if (arrived || now - walk.LastProgress > 2.25f)
                {
                    walk.Target = null;
                    walk.HasDetour = false;
                    walk.NextChoice = now + UnityEngine.Random.Range(.7f, 2f);
                }
                else if (sheep.Walk(destination, ground, roamSpeed, float.PositiveInfinity, Time.deltaTime))
                    walk.LastProgress = now;
                else if (!walk.HasDetour && sheep.TryRoamingDetour(destination, ground, out walk.Detour))
                    walk.HasDetour = true;
                return;
            }

            if (now < walk.NextChoice) return;
            if (index == pastureExiter)
            {
                walk.Target = CrossVia(p, pastureMouth, pastureExit);
                walk.LastProgress = now;
                return;
            }
            bool tryExit = (++walk.Choices % 3) != 0;
            if (inHealthy)
            {
                if (healthyGate.Open && tryExit)
                    walk.Target = CrossVia(p, healthyMouth, healthyExit);
                else walk.Target = healthyWalk[UnityEngine.Random.Range(0, healthyWalk.Length)];
            }
            else if (OnPastureSide(p))
                walk.Target = pastureWalk[UnityEngine.Random.Range(0, pastureWalk.Length)];

            walk.LastProgress = now;
            walk.NextChoice = now + .5f;
        }

        private static Transform CrossVia(Vector3 from, Transform mouth, Transform exit)
            => Vector3.ProjectOnPlane(from - mouth.position, Vector3.up).sqrMagnitude < .25f ? exit : mouth;

        private Vector3? TiePoint(int id)
        {
            if (id <= 0 || id > healthyTiePosts.Length || !healthyTiePosts[id - 1]) return null;
            var post = healthyTiePosts[id - 1];
            if (!post.enabled || !post.gameObject.activeInHierarchy) return null;
            var bounds = post.bounds;
            return new Vector3(bounds.center.x, bounds.min.y + .64f, bounds.center.z);
        }

        private bool TethersSettled
        {
            get
            {
                for (int i = 0; i < flock.Count; i++)
                {
                    int post = flock[i].TiePost;
                    if (post == 0) continue;
                    var position = animals[i].transform.position;
                    var knot = TiePoint(post);
                    if (!knot.HasValue || !InsideTetherPen(position) || !WithinTether(position, knot.Value))
                        return false;
                }
                return true;
            }
        }

        private bool InsideTetherPen(Vector3 position) => healthyEnclosure &&
            InsidePen(healthyEnclosure, position) && (!healthyGate || healthyGate.CanTieClearOfLeaves(position));

        private static Vector3 Horizontal(Vector3 delta) => Vector3.ProjectOnPlane(delta, Vector3.up);

        private bool WithinTether(Vector3 position, Vector3 knot) =>
            Horizontal(position - knot).sqrMagnitude <= tetherRadius * tetherRadius;

        private void AdvanceTetheredSheep(int index, int post)
        {
            var anchor = TiePoint(post);
            if (!anchor.HasValue || !healthyEnclosure) return;

            var sheep = animals[index];
            var position = sheep.transform.position;
            var knot = anchor.Value;
            ref var walk = ref roam[index];
            bool inside = InsideTetherPen(position);
            bool settled = inside && WithinTether(position, knot);
            bool ValidDestination(Vector3 point) => InsideTetherPen(point) && WithinTether(point, knot);
            float now = Time.time;

            if (!inside && healthyMouth && healthyExit)
            {
                walk.TetherDestination = null;
                MoveTetheredSheep(sheep, ref walk, TetherPenEntry(position), follow: true);
                return;
            }

            if (walk.TetherDestination is Vector3 previous &&
                (Horizontal(previous - position).sqrMagnitude < .12f * .12f || now - walk.LastProgress > 2.25f))
            {
                walk.TetherDestination = null;
                walk.HasDetour = false;
                walk.NextChoice = settled ? now + UnityEngine.Random.Range(.6f, 1.4f) : now;
            }

            if (!walk.TetherDestination.HasValue && now >= walk.NextChoice)
            {
                // Fence posts sit along the perimeter, so sample toward the pen interior.
                var inward = Horizontal(healthyEnclosure.bounds.center - knot).normalized;
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    var heading = Quaternion.AngleAxis(UnityEngine.Random.Range(-100f, 100f), Vector3.up) * inward;
                    var point = knot + heading * UnityEngine.Random.Range(.8f, tetherRadius * .92f);
                    point.y = position.y;
                    if (!ValidDestination(point) || Horizontal(point - position).sqrMagnitude < .55f * .55f)
                        continue;
                    walk.TetherDestination = point;
                    walk.LastProgress = now;
                    break;
                }
                walk.NextChoice = now + .5f;
            }

            if (walk.TetherDestination is Vector3 destinationInPen)
                MoveTetheredSheep(sheep, ref walk, destinationInPen, follow: !settled,
                    canStep: settled ? ValidDestination : null);
        }

        private Vector3 TetherPenEntry(Vector3 position)
        {
            // Use the authored opening and let the sheep push its leaves, even if the tie happened outside.
            var entry = Horizontal(healthyMouth.position - healthyExit.position);
            var inward = entry.normalized;
            var insideLanding = healthyMouth.position + inward * 1.3f;
            if (InsidePen(healthyEnclosure, position)) return insideLanding;
            var fromExit = Horizontal(position - healthyExit.position);
            float depth = Vector3.Dot(fromExit, inward);
            if (depth > -.45f && depth < entry.magnitude + 1.3f && (fromExit - inward * depth).sqrMagnitude < .85f * .85f)
                return insideLanding;

            // Outside the yard on the far side, stay beyond the fence while walking toward the gate.
            var pen = healthyEnclosure.transform;
            var local = pen.InverseTransformPoint(position) - healthyEnclosure.center;
            var half = healthyEnclosure.size * .5f;
            const float clearance = .8f;
            if (local.z > -half.z - .35f && (local.z >= half.z || Mathf.Abs(local.x) >= half.x))
            {
                float side = local.x < 0f ? -1f : 1f;
                float x = side * (half.x + clearance);
                float z = local.z >= half.z && Mathf.Abs(local.x) < half.x + .45f
                    ? half.z + clearance : -half.z - clearance;
                return pen.TransformPoint(healthyEnclosure.center + new Vector3(x, local.y, z));
            }
            return healthyExit.position;
        }

        private void MoveTetheredSheep(FarmSheepActor sheep, ref Roam walk, Vector3 destination, bool follow,
            Func<Vector3, bool> canStep = null)
        {
            if (walk.HasDetour && (Horizontal(walk.Detour - sheep.transform.position).sqrMagnitude < .14f * .14f ||
                Time.time > walk.TetherDetourUntil || canStep != null && !canStep(walk.Detour)))
                walk.HasDetour = false;
            var goal = walk.HasDetour ? walk.Detour : destination;
            if (sheep.Walk(goal, ground, follow ? 1.25f : roamSpeed, float.PositiveInfinity, Time.deltaTime, canStep: canStep))
                walk.LastProgress = Time.time;
            else if (!walk.HasDetour && sheep.TryTetherDetour(destination, ground, canStep, out walk.Detour))
            {
                walk.HasDetour = true;
                walk.TetherDetourUntil = Time.time + 2.2f;
            }
        }

        private int TiePostIndex(Collider collider) => collider is BoxCollider box
            ? Array.IndexOf(healthyTiePosts, box) : -1;

        private bool CanUseTiePost(int post, Transform player)
        {
            if (!TiePoint(post + 1).HasValue) return false;
            for (int i = 0; i < flock.Count; i++)
                if (flock[i].TiePost == post + 1) return false;

            var upright = healthyTiePosts[post];
            var origin = player.position + Vector3.up * 1.28f;
            var approach = upright.ClosestPoint(origin);
            var upper = upright.transform.TransformPoint(upright.center + Vector3.up * upright.size.y * .42f);
            return CanReach(player, approach, upright.transform) || CanReach(player, upper, upright.transform);
        }

        private void TryTieSheep(int index, int post, Transform player)
        {
            if (!CanUseTiePost(post, player)) return;
            Deliver(index, post + 1);
            PlayRopeContact(TiePoint(post + 1) ?? healthyTiePosts[post].transform.position);
        }

        private void PlayRopeContact(Vector3 position)
        {
            FarmAudio.World("Tie", position);
            SendWorldFarmCue(FarmCue.Tie, position);
        }

        private int FocusedCage(Ray ray, float solidDistance, Transform player, int sheep)
        {
            int closest = -1;
            float distance = Mathf.Min(solidDistance + .12f, reach);
            for (int i = 0; i < cageOccupants.Count; i++)
            {
                var slot = quarantine[i];
                if (!slot.interactionVolume || !CanCageSheep(sheep, i, player)) continue;
                if (!slot.interactionVolume.Raycast(ray, out var hit, distance)) continue;
                distance = hit.distance;
                closest = i;
            }
            return closest;
        }

        private bool CanCageSheep(int index, int slot, Transform player)
        {
            if (slot < 0 || slot >= cageOccupants.Count || cageOccupants[slot] != -1) return false;
            var opening = quarantine[slot].opening;
            var destination = opening.position + Vector3.up * .65f;
            return Vector3.Distance(animals[index].transform.position, opening.position) <= reach + 1.15f &&
                CanUseCageFromOutside(opening, player.position) && CanReach(player, destination, opening);
        }

        private void TryCageSheep(int index, int slotIndex, Transform player)
        {
            if (!CanCageSheep(index, slotIndex, player)) return;
            var slot = quarantine[slotIndex];
            var animal = animals[index].transform;
            animals[index].GetComponent<NetworkTransform>().Teleport(slot.seat.position, slot.seat.rotation, animal.localScale);
            cageSafeToCloseAt[slotIndex] = Time.time + CageClearanceDelay;
            cageOccupants[slotIndex] = -index - 2;
            Deliver(index);
        }

        private void AdvanceCageDoors()
        {
            for (int i = 0; i < cageOccupants.Count; i++)
            {
                int occupant = cageOccupants[i];
                if (occupant == -1) continue;

                var slot = quarantine[i];
                bool waiting = occupant < -1;
                bool closing = Quaternion.Angle(slot.door.localRotation, Quaternion.identity) > .5f;
                bool blocked = false;
                foreach (var client in NetworkManager.ConnectedClientsList)
                {
                    var player = client.PlayerObject;
                    if (!player) continue;
                    var body = player.GetComponent<CharacterController>();
                    var bounds = body && body.enabled ? body.bounds
                        : new Bounds(player.transform.position + Vector3.up * .9f, new Vector3(.72f, 1.8f, .72f));
                    if (!CageOverlapsPlayer(slot.opening, bounds, waiting || closing)) continue;
                    blocked = true;
                    break;
                }
                if (blocked)
                {
                    cageSafeToCloseAt[i] = Time.time + CageClearanceDelay;
                    if (!waiting) cageOccupants[i] = -occupant - 2;
                }
                else if (waiting && Time.time >= cageSafeToCloseAt[i])
                    cageOccupants[i] = -occupant - 2;
            }
        }

        public static bool CageOverlapsPlayer(Transform opening, Bounds body, bool includeDoorway)
        {
            var fromWorld = opening.worldToLocalMatrix;
            var center = fromWorld.MultiplyPoint3x4(body.center);
            var x = fromWorld.MultiplyVector(Vector3.right * body.extents.x);
            var y = fromWorld.MultiplyVector(Vector3.up * body.extents.y);
            var z = fromWorld.MultiplyVector(Vector3.forward * body.extents.z);
            var localExtents = new Vector3(
                Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
                Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
            var min = center - localExtents;
            var max = center + localExtents;
            float front = includeDoorway ? .42f : -.08f;
            return min.x < 1.16f && max.x > -1.16f && min.y < 1.82f && max.y > -.12f
                && min.z < front && max.z > -2.18f;
        }

        private void PresentCageDoors()
        {
            for (int i = 0; i < cageOccupants.Count; i++)
            {
                var door = quarantine[i].door;
                bool closed = cageOccupants[i] >= 0;
                if (closed != cageAudioClosed[i])
                {
                    cageAudioClosed[i] = closed;
                    FarmAudio.World("Gate", door.position);
                }
                var target = closed ? Quaternion.identity : cageOpenRotations[i];
                door.localRotation = Quaternion.RotateTowards(door.localRotation, target, 170f * Time.deltaTime);
            }
        }

        private HintSignal DestinationHint(bool anomaly)
        {
            if (!anomaly) return healthySignal;
            for (int i = 0; i < cageOccupants.Count; i++)
                if (cageOccupants[i] == -1) return quarantine[i].signal;
            return null;
        }

        private void ShowDestinationHint(ulong client, bool anomaly)
        {
            ReleaseDestinationHint(client);
            var signal = DestinationHint(anomaly);
            if (!signal) return;
            destinationHints.Add(client, signal);
            signal.ServerSetActiveFor(client, true);
        }

        private void ReleaseDestinationHint(ulong client)
        {
            if (destinationHints.Remove(client, out var signal) && signal) signal.ServerSetActiveFor(client, false);
        }
    }
}
