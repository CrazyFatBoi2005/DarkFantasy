using System;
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
        private AnimalFootsteps footsteps;
        private AudioClip previousVoice;
        private AudioSource voice;
        private float nextVoice;
        private bool hasWritten, following;
        private Collider[] sheepColliders;
        public string LastObstruction { get; private set; }
        private bool blockedBySheep;
        private bool needsLeadDetour;
        private Vector3? leadDetour;
        private Transform currentLeader;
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

        private void Start() =>
            Interaction.InteractionVolume.Ensure(this, Interaction.InteractionVolume.FindPhysical(this));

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
                if (collider && !collider.isTrigger) Physics.IgnoreCollision(collider,controller);
        }

        public void StopFollowing()
        {
            following = false;
            leadDetour = null;
            currentLeader = null;
        }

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
            if (currentLeader != leader)
            {
                StopFollowing();
                currentLeader = leader;
            }

            LastObstruction = null;
            var delta = leader.position - transform.position;
            delta.y = 0;
            float separation = delta.magnitude;
            following = ShouldFollow(separation, slack, takeUp, following);
            if (!following)
            {
                leadDetour = null;
                return;
            }

            if (leadDetour.HasValue)
            {
                var toDetour = Vector3.ProjectOnPlane(leadDetour.Value - transform.position, Vector3.up);
                if (toDetour.sqrMagnitude > .01f &&
                    (Walk(leadDetour.Value, ground, followSpeed, separation - slack, dt, leader) || !needsLeadDetour))
                    return;
                leadDetour = null;
            }

            if (Walk(leader.position, ground, followSpeed, separation - slack, dt, leader) || !needsLeadDetour)
                return;
            if (TryDetour(leader.position, ground, leader, out var detour))
                leadDetour = detour;
        }

        internal bool Walk(Vector3 destination, Collider ground, float speed, float maxStep, float dt,
            Transform leader = null, Func<Vector3, bool> canStep = null)
        {
            LastObstruction = null;
            blockedBySheep = false;
            needsLeadDetour = false;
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
                if (flockmate)
                    return leader && TryClearFlockmate(flockmate, direction, ground, distance, speed);

                var gate = obstruction.GetComponentInParent<FarmPushGate>();
                if (gate && gate.TryPushFromSheep(p, direction, speed))
                    return false;
                needsLeadDetour = true;
                return false;
            }
            if (TryFindGround(p + direction * distance, p.y, ground, out var next))
            {
                if (canStep != null && !canStep(next)) return false;
                transform.position = next;
                return true;
            }
            LastObstruction = "terrain support";
            return false;
        }

        internal bool TryRoamingDetour(Vector3 goal, Collider ground, out Vector3 detour)
        {
            detour = default;
            return blockedBySheep && TryDetour(goal, ground, null, out detour);
        }

        internal bool TryTetherDetour(Vector3 goal, Collider ground, Func<Vector3, bool> canStep, out Vector3 detour)
        {
            detour = default;
            return (blockedBySheep || needsLeadDetour) && TryDetour(goal, ground, null, out detour, canStep);
        }

        private bool TryDetour(Vector3 goal, Collider ground, Transform leader, out Vector3 detour,
            Func<Vector3, bool> canStep = null)
        {
            detour = default;
            var p = transform.position;
            var forward = Vector3.ProjectOnPlane(goal - p, Vector3.up).normalized;
            const float distance = .9f;
            // Keep the chosen waypoint until the sheep has cleared the obstacle.
            for (int i = 0; i < 6; i++)
            {
                float angle = (60f + (i / 2) * 30f) * (i % 2 == 0 ? 1f : -1f);
                var direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;
                if (!FindObstruction(p, direction, distance + ObstacleMargin, ground, leader) &&
                    TryFindGround(p + direction * distance, p.y, ground, out detour) &&
                    (canStep == null || canStep(detour))) return true;
            }
            return false;
        }

        private Collider FindObstruction(Vector3 position, Vector3 direction, float distance, Collider ground,
            Transform leader, bool ignoreSeparatingFlockmates = false)
        {
            var probe = position + Vector3.up * BodyProbeHeight;
            int count = Physics.SphereCastNonAlloc(probe, BodyProbeRadius, direction,
                obstructionHits, distance, ~0, QueryTriggerInteraction.Ignore);
            Collider nearest = null;
            float nearestDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = obstructionHits[i];
                if (hit.distance >= nearestDistance || hit.collider == ground || hit.transform.IsChildOf(transform) ||
                    (leader && hit.transform.IsChildOf(leader))) continue;
                // A leaf can swing into the probe. Let the sheep step out on the near side of the solid.
                if (hit.distance <= .001f && hit.collider is BoxCollider box &&
                    !box.GetComponentInParent<FarmSheepActor>() && SeparatingFromBox(box, probe, direction)) continue;
                if (ignoreSeparatingFlockmates && hit.distance < .08f &&
                    hit.collider.GetComponentInParent<FarmSheepActor>() is FarmSheepActor other && other &&
                    Vector3.Dot(position - other.transform.position, direction) > 0f) continue;
                nearest = hit.collider;
                nearestDistance = hit.distance;
            }
            return nearest;
        }

        private static bool SeparatingFromBox(BoxCollider box, Vector3 probe, Vector3 direction)
        {
            var away = probe - box.ClosestPoint(probe);
            if (away.sqrMagnitude < .000001f)
            {
                var local = box.transform.InverseTransformPoint(probe) - box.center;
                var half = box.size * .5f;
                var room = Vector3.Scale(half - new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z)),
                    box.transform.lossyScale);
                Vector3 face = room.x <= room.z
                    ? Vector3.right * (local.x < 0f ? -1f : 1f)
                    : Vector3.forward * (local.z < 0f ? -1f : 1f);
                away = box.transform.TransformDirection(face);
            }
            away.y = 0;
            return Vector3.Dot(away.normalized, direction) > .05f;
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
            float travelled = Vector3.Distance(transform.position, previous);
            if (!inspected) footsteps.Advance(gameObject, travelled, .31f, "Sheep");
            if (nextVoice == 0f) nextVoice = Time.time + UnityEngine.Random.Range(5f, 18f);
            if (!inspected && Time.time >= nextVoice)
            {
                nextVoice = Time.time + UnityEngine.Random.Range(12f, 26f);
                var clip = FarmAudio.Pick("Animals/Voice", ref previousVoice);
                if (clip)
                {
                    if (!voice) voice = FarmAudio.Source(gameObject, true, 19f);
                    voice.PlayOneShot(clip, .39f);
                }
            }
            var speed = travelled / Mathf.Max(Time.deltaTime,.001f);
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
