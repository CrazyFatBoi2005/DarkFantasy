using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed class FarmSheepActor : MonoBehaviour
    {
        [SerializeField] private Transform head;
        [SerializeField] private Animator animator;
        [SerializeField] private Renderer appearance;
        [SerializeField] private Material humanEyes;
        [SerializeField, Min(.1f)] private float followSpeed = 1.65f;
        [SerializeField, Min(.1f)] private float slack = 1.55f;
        [SerializeField, Min(0f)] private float takeUp = .28f;
        [SerializeField, Min(.1f)] private float turnSpeed = 205f;
        private LineRenderer rope;
        private Vector3 previous;
        private float visualSpeed;
        private bool hasWritten, following;
        private Collider[] sheepColliders;
        public string LastObstruction { get; private set; }
        private bool blockedBySheep;
        private Vector3 shoveVelocity;
        internal bool CanAcceptShove { get; set; }
        private const float ShoveDrag = 4.6f;
        private const float BodyProbeRadius = .28f;
        private const float BodyProbeHeight = .52f;
        private const float ObstacleMargin = .2f;
        private readonly RaycastHit[] obstructionHits = new RaycastHit[16];
        private Quaternion baseHead, written;

        public Vector3 HeadPosition => head.position;
        public bool IsAnomalous => humanEyes;

        public Vector3 InspectionGrip(Vector3 shoulder)
        {
            // Choose the approach side in body space so turning the head does not switch ears.
            float side = transform.InverseTransformDirection(shoulder - head.position).x < 0f ? -1f : 1f;
            return head.position + head.rotation * new Vector3(side * .12f, .07f, -.08f);
        }

        public void Configure(Transform pivot, Animator gait, Renderer skin, Material eyes, Material ropeMaterial)
        {
            head = pivot; animator = gait; appearance = skin; humanEyes = eyes;
            var line = gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = ropeMaterial;
            line.startWidth = .029f; line.endWidth = .022f;
            line.positionCount = 10; line.enabled = false;
        }

        private void Awake()
        {
            previous = transform.position;
            rope = GetComponent<LineRenderer>();
            sheepColliders = GetComponentsInChildren<Collider>();
            if (appearance && humanEyes) appearance.sharedMaterial = humanEyes;
            if (animator) animator.speed = 0;
        }

        public static bool HasTension(float distance, float slackLength) => distance > slackLength;

        public static bool ShouldFollow(float distance, float rest, float takeUp, bool wasFollowing)
            => distance > rest + (wasFollowing ? 0f : takeUp);

        public void AllowPlayerPassage(CharacterController controller)
        {
            if (!controller) return;
            foreach (var collider in sheepColliders)
                if (collider) Physics.IgnoreCollision(collider,controller);
        }

        public void StopFollowing() => following = false;

        internal void FaceInspector(Vector3 inspector)
        {
            shoveVelocity = Vector3.zero;
            var look = Vector3.ProjectOnPlane(inspector - transform.position, Vector3.up);
            if (look.sqrMagnitude > .0001f) transform.rotation = Quaternion.LookRotation(look);
        }

        internal void AdvanceShove(Collider ground, float dt)
        {
            if (!CanAcceptShove) { shoveVelocity = Vector3.zero; return; }
            dt = Mathf.Min(dt, .05f);
            if (dt <= 0f || shoveVelocity.sqrMagnitude < .0064f) { shoveVelocity = Vector3.zero; return; }
            var direction = shoveVelocity.normalized;
            float distance = shoveVelocity.magnitude * (1f - Mathf.Exp(-ShoveDrag * dt)) / ShoveDrag;
            var start = transform.position;
            var obstruction = FindObstruction(start, direction, distance + .025f, ground, null, ignoreSeparatingFlockmates: true);
            if (obstruction || !TryFindGround(start + direction * distance, start.y, ground, out var next))
            {
                LastObstruction = obstruction ? obstruction.name : "shove terrain support";
                shoveVelocity = Vector3.zero;
                return;
            }
            transform.position = next;
            shoveVelocity *= Mathf.Exp(-ShoveDrag * dt);
            Physics.SyncTransforms();
        }

        private bool TryClearFlockmate(FarmSheepActor other, Vector3 forward, Collider ground, float distance, float speed)
        {
            var start = transform.position;
            var separation = Vector3.ProjectOnPlane(other.transform.position - start, Vector3.up);
            if (separation.sqrMagnitude < .001f) separation = forward;
            var lateral = Vector3.Cross(Vector3.up, forward);
            if (Vector3.Dot(separation, lateral) < 0f) lateral = -lateral;
            if (other.CanAcceptShove)
            {
                // Give the recipient one directional impulse. Do not accumulate force every rendered frame.
                var push = (separation.normalized + lateral * .65f).normalized * Mathf.Clamp(speed * 1.2f, .75f, 2.25f);
                if (other.shoveVelocity.sqrMagnitude < push.sqrMagnitude) other.shoveVelocity = push;
            }
            if (distance <= 0f) return false;
            for (int side = -1; side <= 1; side += 2)
            {
                var direction = (forward * .45f + lateral * side).normalized;
                if (FindObstruction(start, direction, distance + .04f, ground, null) ||
                    !TryFindGround(start + direction * distance, start.y, ground, out var next)) continue;
                transform.position = next;
                Physics.SyncTransforms();
                return true;
            }
            return false;
        }

        public void Follow(Transform leader, Collider ground, float dt)
        {
            LastObstruction = null;
            var delta = leader.position - transform.position; delta.y = 0;
            var separation = delta.magnitude;
            var rest = slack;
            following = ShouldFollow(separation, rest, takeUp, following);
            if (!following) return;
            Walk(leader.position, ground, followSpeed, separation - rest, dt, leader);
        }

        internal bool Walk(Vector3 destination, Collider ground, float speed, float maxStep, float dt, Transform leader = null)
        {
            LastObstruction = null;
            blockedBySheep = false;
            var p = transform.position;
            var delta = Vector3.ProjectOnPlane(destination - p, Vector3.up);
            if (delta.sqrMagnitude < .0001f) return false;
            var direction = delta.normalized;
            var target = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * dt);
            if (Quaternion.Angle(transform.rotation, target) > 55f) { LastObstruction = "turning"; return false; }
            var distance = Mathf.Min(speed * dt, maxStep, delta.magnitude);
            if (FindObstruction(p, direction, distance + ObstacleMargin, ground, leader) is Collider obstruction)
            {
                LastObstruction = obstruction.name;
                var flockmate = obstruction.GetComponentInParent<FarmSheepActor>();
                blockedBySheep = flockmate;
                return leader && flockmate && TryClearFlockmate(flockmate, direction, ground, distance, speed);
            }
            if (TryFindGround(p + direction * distance, p.y, ground, out var next))
            {
                transform.position = next;
                return true;
            }
            LastObstruction = "terrain support";
            return false;
        }

        internal bool TryRoamingDetour(Vector3 goal, Collider ground, out Vector3 detour)
        {
            detour = default;
            if (!blockedBySheep) return false;
            var p = transform.position;
            var forward = Vector3.ProjectOnPlane(goal - p, Vector3.up).normalized;
            const float distance = .9f;
            // Resume the original route after passing the flockmate. A fixed side preference
            // lets two sheep approaching head-on naturally pass on opposite sides.
            for (int i = 0; i < 6; i++)
            {
                float angle = (60f + (i / 2) * 30f) * (i % 2 == 0 ? 1f : -1f);
                var direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;
                if (!FindObstruction(p, direction, distance + ObstacleMargin, ground, null) &&
                    TryFindGround(p + direction * distance, p.y, ground, out detour)) return true;
            }
            return false;
        }

        private Collider FindObstruction(Vector3 position, Vector3 direction, float distance, Collider ground,
            Transform leader, bool ignoreSeparatingFlockmates = false)
        {
            int count = Physics.SphereCastNonAlloc(position + Vector3.up * BodyProbeHeight,
                BodyProbeRadius, direction, obstructionHits, distance, ~0, QueryTriggerInteraction.Ignore);
            Collider nearest = null;
            float nearestDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = obstructionHits[i];
                if (hit.distance >= nearestDistance || hit.collider == ground || hit.transform.IsChildOf(transform) ||
                    (leader && hit.transform.IsChildOf(leader))) continue;
                if (ignoreSeparatingFlockmates && hit.distance < .08f &&
                    hit.collider.GetComponentInParent<FarmSheepActor>() is FarmSheepActor other && other &&
                    Vector3.Dot(position - other.transform.position, direction) > 0f) continue;
                nearest = hit.collider;
                nearestDistance = hit.distance;
            }
            return nearest;
        }

        private static bool TryFindGround(Vector3 point, float previousHeight, Collider ground, out Vector3 next)
        {
            if (ground && ground.Raycast(new Ray(point + Vector3.up * 2f, Vector3.down), out var support, 4f)
                && Mathf.Abs(support.point.y - previousHeight) <= .35f)
            {
                next = support.point + Vector3.up * .025f;
                return true;
            }
            next = default;
            return false;
        }

        public void Present(bool inspected, Vector2 angles, Transform leader, Vector3? hitch = null)
        {
            var speed = Vector3.Distance(transform.position,previous) / Mathf.Max(Time.deltaTime,.001f);
            visualSpeed = Mathf.MoveTowards(visualSpeed,speed,Time.deltaTime*5f);
            if (animator) animator.speed = Mathf.Clamp01(visualSpeed/.8f);
            previous = transform.position;
            if (!hasWritten || Quaternion.Angle(written, head.localRotation) > .05f) baseHead = head.localRotation;
            var idle = humanEyes ? 0f : Mathf.Sin(Time.time * 3.5f) * (inspected ? 3f : 7f);
            var offset = Quaternion.AngleAxis(angles.x + idle, transform.up)
                * Quaternion.AngleAxis(angles.y, transform.right);
            head.localRotation = Quaternion.Inverse(head.parent.rotation) * offset * head.parent.rotation * baseHead;
            written = head.localRotation; hasWritten = true;
            rope.enabled = leader || hitch.HasValue;
            if (!rope.enabled) return;
            var a = head.position;
            var b = hitch ?? leader.TransformPoint(new Vector3(.35f, 1.05f, .25f));
            var sag = Mathf.Lerp(.38f,.035f,Mathf.InverseLerp(.8f,2.1f,Vector3.Distance(a,b)));
            for (int i = 0; i < rope.positionCount; i++)
            {
                var t = i / (float)(rope.positionCount - 1);
                rope.SetPosition(i, Vector3.Lerp(a, b, t) - Vector3.up * (4f * t * (1f - t) * sag));
            }
        }
    }
}
