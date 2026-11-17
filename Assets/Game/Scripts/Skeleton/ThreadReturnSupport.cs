using UnityEngine;

namespace DarkFantasy.Skeleton
{
    [RequireComponent(typeof(BoxCollider))]
    [DisallowMultipleComponent]
    public sealed class ThreadReturnSupport : MonoBehaviour
    {
        private const float SkullRadius = .16f;
        private const float FloorTolerance = .2f;
        private const float LandingSpread = .45f;
        private const float ClearanceRadius = SkullRadius + .018f;
        private static readonly Vector3[] LandingOffsets =
        {
            Vector3.right * LandingSpread, Vector3.left * LandingSpread,
            Vector3.forward * LandingSpread, Vector3.back * LandingSpread
        };
        private BoxCollider volume;

        private void Awake() => volume = GetComponent<BoxCollider>();
        public bool Contains(Vector3 position) => isActiveAndEnabled && Contains(volume, position);

        public static bool Contains(BoxCollider box, Vector3 position)
        {
            if (!box || !box.enabled || !box.gameObject.activeInHierarchy) return false;
            var local = box.transform.InverseTransformPoint(position) - box.center;
            var half = box.size * .5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        public static bool IsStationaryFloor(RaycastHit floor) =>
            floor.normal.y >= .85f && !floor.rigidbody && !floor.collider.GetComponentInParent<CharacterController>() &&
            !floor.collider.GetComponentInParent<DarkFantasy.FranksConveyor.RuneFreightLift>();

        public bool TryLanding(out Vector3 position, System.Predicate<Vector3> blocked = null)
        {
            position = default;
            var box = volume ? volume : GetComponent<BoxCollider>();
            if (!isActiveAndEnabled || !box.enabled) return false;
            foreach (Transform point in transform)
                if (point.gameObject.activeInHierarchy && TryLandingAt(point.position, blocked, out position))
                    return true;

            // Keep authored markers first; spread the queue locally when all exact points are busy.
            foreach (Transform point in transform)
            {
                if (!point.gameObject.activeInHierarchy) continue;
                foreach (var offset in LandingOffsets)
                {
                    var candidate = point.position + offset;
                    if (Contains(box, candidate) && TryLandingAt(candidate, blocked, out position)) return true;
                }
            }
            return false;
        }

        private static bool TryLandingAt(Vector3 marker, System.Predicate<Vector3> blocked, out Vector3 position)
        {
            position = default;
            var origin = marker + Vector3.up * FloorTolerance;
            if (!Physics.Raycast(origin, Vector3.down, out var floor, 2 * FloorTolerance, ~0, QueryTriggerInteraction.Ignore)
                || !IsStationaryFloor(floor)) return false;
            var landing = floor.point + Vector3.up * (SkullRadius + .045f);
            if (blocked?.Invoke(landing) == true || Physics.CheckSphere(landing, ClearanceRadius, ~0, QueryTriggerInteraction.Ignore))
                return false;
            position = landing;
            return true;
        }

        public bool TryReserveLanding(System.Predicate<Vector3> blocked, out Vector3 position, out Collider[] transientOverlaps)
        {
            transientOverlaps = null;
            if (TryLanding(out position, blocked)) return true;
            var box = volume ? volume : GetComponent<BoxCollider>();
            if (!isActiveAndEnabled || !box.enabled) return false;
            foreach (Transform point in transform)
            {
                if (!point.gameObject.activeInHierarchy) continue;
                for (int ring = 0; ring <= 3; ring++)
                    for (int x = -ring; x <= ring; x++)
                        for (int z = -ring; z <= ring; z++)
                        {
                            if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                            var marker = point.position + new Vector3(x, 0, z) * LandingSpread;
                            if (!Contains(box, marker)) continue;
                            if (!TryReserveAt(marker, blocked, out var candidate, out var contact)) continue;
                            if (contact.Length == 0)
                            {
                                position = candidate;
                                transientOverlaps = null;
                                return true;
                            }
                            if (transientOverlaps != null) continue;
                            position = candidate;
                            transientOverlaps = contact;
                        }
            }
            return transientOverlaps != null;
        }

        private static bool TryReserveAt(Vector3 marker, System.Predicate<Vector3> blocked,
            out Vector3 position, out Collider[] overlaps)
        {
            position = default;
            overlaps = null;
            foreach (var hit in Physics.RaycastAll(marker + Vector3.up * FloorTolerance, Vector3.down,
                2 * FloorTolerance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!IsStationaryFloor(hit) || IsTransientBlocker(hit.collider)) continue;
                var candidate = hit.point + Vector3.up * (SkullRadius + .045f);
                if (blocked?.Invoke(candidate) == true) continue;
                var contact = Physics.OverlapSphere(candidate, ClearanceRadius, ~0, QueryTriggerInteraction.Ignore);
                if (System.Array.Exists(contact, collider => !IsTransientBlocker(collider))) continue;
                position = candidate;
                overlaps = contact;
                return true;
            }
            return false;
        }

        private static bool IsTransientBlocker(Collider collider) =>
            collider.GetComponentInParent<SkeletonBody>() || collider.GetComponentInParent<SkeletonPartView>() ||
            collider.GetComponentInParent<DarkFantasy.Items.HeldItem>();

        private void Reset() => GetComponent<BoxCollider>().isTrigger = true;

        private void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider>();
            if (!box) return;
            var previous = Gizmos.matrix;
            var color = Gizmos.color;
            Gizmos.color = Color.cyan;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.center, box.size);
            Gizmos.matrix = previous;
            foreach (Transform point in transform)
                if (point.gameObject.activeInHierarchy) Gizmos.DrawWireSphere(point.position, SkullRadius);
            Gizmos.color = color;
        }
    }
}
