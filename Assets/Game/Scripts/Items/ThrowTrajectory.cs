using UnityEngine;

namespace DarkFantasy.Items
{
    public readonly struct ThrowImpact
    {
        public readonly int PointCount;
        public readonly bool HasHit;
        public readonly Vector3 Point;
        public readonly Vector3 Normal;

        public ThrowImpact(int count, bool hasHit, Vector3 point, Vector3 normal)
        {
            PointCount = count;
            HasHit = hasHit;
            Point = point;
            Normal = normal;
        }
    }

    /// <summary>Bounded, allocation-free sweeps. No bounces or prediction of moving obstacles.</summary>
    public sealed class ThrowTrajectory
    {
        public const int MaxSegments = 64;
        private const int StepsPerSegment = 3;
        private readonly RaycastHit[] hits = new RaycastHit[64];
        private readonly Collider[] overlaps = new Collider[64];
        public Vector3[] Points { get; } = new Vector3[MaxSegments + 1];

        private static bool Ignore(Collider collider, Transform owner, Transform item) =>
            collider == null || (owner != null && collider.transform.IsChildOf(owner))
            || (item != null && (collider.transform.IsChildOf(item)
                || Physics.GetIgnoreLayerCollision(item.gameObject.layer, collider.gameObject.layer)));

        /// <summary>Find a clear origin connected to the camera eye, never through a wall.</summary>
        public bool TryFindOrigin(Vector3 eye, Vector3 desired, float radius, Transform owner,
            Transform item, out Vector3 origin, int layerMask = ~0)
        {
            origin = eye;
            radius = Mathf.Max(.01f, radius);
            if (!Fits(eye, radius, owner, item, layerMask)) return false;
            Vector3 delta = desired - eye;
            float distance = delta.magnitude;
            if (distance > 1e-6f)
            {
                int count = Physics.SphereCastNonAlloc(eye, radius, delta / distance, hits,
                    distance, layerMask, QueryTriggerInteraction.Ignore);
                if (count == hits.Length) return false;
                float travel = distance;
                for (int i = 0; i < count; i++)
                {
                    if (!Ignore(hits[i].collider, owner, item))
                        travel = Mathf.Min(travel, Mathf.Max(0f, hits[i].distance - .015f));
                }
                origin = eye + delta / distance * travel;
            }
            return Fits(origin, radius, owner, item, layerMask);
        }

        private bool Fits(Vector3 point, float radius, Transform owner, Transform item, int layerMask)
        {
            int count = Physics.OverlapSphereNonAlloc(point, radius, overlaps, layerMask,
                QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (!Ignore(overlaps[i], owner, item)) return false;
            return true;
        }

        public ThrowImpact Trace(ThrowLaunch launch, Transform owner, Transform item,
            float fixedStep, float horizon, int layerMask = ~0)
        {
            // Preview runs in LateUpdate: include objects and characters moved since physics.
            Physics.SyncTransforms();
            Vector3 position = launch.Origin;
            Vector3 velocity = launch.Velocity;
            Points[0] = position;
            // A bulky item held on its side can pass a window that its enclosing sphere cannot.
            var held = item ? item.GetComponent<HeldItem>() : null;
            BoxCollider box = held ? held.ThrowPreviewBox : null;
            var rotation = box ? box.transform.rotation : Quaternion.identity;
            Vector3 half = default, boxOffset = default;
            if (box)
            {
                var scale = box.transform.lossyScale;
                half = Vector3.Scale(box.size*.5f,
                    new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z)));
                if (box.attachedRigidbody is { } body)
                    boxOffset = box.transform.TransformPoint(box.center) - body.transform.TransformPoint(body.centerOfMass);
            }
            int overlapCount = box
                ? Physics.OverlapBoxNonAlloc(position+boxOffset,half,overlaps,rotation,layerMask,QueryTriggerInteraction.Ignore)
                : Physics.OverlapSphereNonAlloc(position,launch.Radius,overlaps,layerMask,QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlapCount; i++)
            {
                if (Ignore(overlaps[i], owner, item)) continue;
                Vector3 point = overlaps[i].ClosestPoint(position);
                Vector3 normal = position - point;
                return new ThrowImpact(1, true, point,
                    normal.sqrMagnitude > 1e-8f ? normal.normalized : Vector3.up);
            }
            // Saturated queries have unknown omitted hits. Stop conservatively rather than
            // showing a path through an obstacle we could not inspect.
            if (overlapCount == overlaps.Length)
                return new ThrowImpact(1, true, position, Vector3.up);

            fixedStep = Mathf.Clamp(fixedStep, .001f, .1f);
            int remaining = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(fixedStep, horizon) / fixedStep),
                1, MaxSegments * StepsPerSegment);
            int count = 1;
            while (remaining > 0)
            {
                Vector3 from = position;
                int steps = Mathf.Min(StepsPerSegment, remaining);
                remaining -= steps;
                for (int j = 0; j < steps; j++)
                    ThrowMath.Step(ref position, ref velocity, launch.Gravity, launch.Damping, fixedStep);

                Vector3 delta = position - from;
                float distance = delta.magnitude;
                if (distance > 1e-6f)
                {
                    int hitCount = box
                        ? Physics.BoxCastNonAlloc(from+boxOffset,half,delta/distance,hits,rotation,distance,layerMask,QueryTriggerInteraction.Ignore)
                        : Physics.SphereCastNonAlloc(from,launch.Radius,delta/distance,hits,distance,layerMask,QueryTriggerInteraction.Ignore);
                    int nearest = -1;
                    float nearestDistance = float.MaxValue;
                    for (int i = 0; i < hitCount; i++)
                    {
                        if (Ignore(hits[i].collider, owner, item) || hits[i].distance >= nearestDistance) continue;
                        nearest = i;
                        nearestDistance = hits[i].distance;
                    }
                    if (hitCount == hits.Length)
                    {
                        Points[count++] = from;
                        return new ThrowImpact(count, true, from, -delta.normalized);
                    }
                    if (nearest >= 0)
                    {
                        RaycastHit hit = hits[nearest];
                        Points[count++] = from + delta.normalized * hit.distance;
                        return new ThrowImpact(count, true, hit.point, hit.normal);
                    }
                }
                Points[count++] = position;
            }
            return new ThrowImpact(count, false, position, Vector3.up);
        }
    }
}
