using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Noise;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace DarkFantasy.FranksConveyor
{
    [DefaultExecutionOrder(190)]
    [RequireComponent(typeof(Rigidbody), typeof(NetworkArtifactCarry), typeof(AudioSource))]
    public sealed class HouseSheep : NetworkBehaviour
    {
        [SerializeField] private NoiseChannel noise;
        [SerializeField] private AudioClip bleat;
        [SerializeField, Min(.1f)] private float impactSpeed = 4.8f;
        [SerializeField, Min(.1f), Tooltip("Normal impact speed while carried. Walking is quiet; sprinting into a wall can make noise.")]
        private float carriedImpactSpeed = 4.55f;
        [Header("Presentation")]
        [SerializeField] private Animator gait;
        [SerializeField] private Transform head;
        [SerializeField, Min(.1f)] private float walkPlaybackSpeed = 1f;
        [SerializeField, Range(0f, 40f)] private float glanceDegrees = 23f;
        [SerializeField, Min(.1f)] private float glanceSeconds = 1.3f;
        [SerializeField] private Vector2 glanceInterval = new Vector2(2.4f, 5f);
        [Header("Office window")]
        [SerializeField] private Transform window;
        [SerializeField] private Vector3 openingHalf;
        [SerializeField, Min(.1f)] private float sillJamSeconds = .55f;
        private float sillJamTime;
        private enum Motion : byte { Idle, Walking, CarriedOrAirborne }
        private readonly NetworkVariable<Motion> motion = new NetworkVariable<Motion>();
        private readonly System.Random glances = new System.Random();
        private float glanceTime, nextGlance, glanceYaw;
        private Quaternion previousHead, baseHead;
        private bool posedHead;
        private Rigidbody body;
        private Collider shape;
        private HeldItem item;
        private NavMeshPath path;
        private Vector3[] corners;
        private int corner;
        private bool released, settled;
        private float nextPath, nextBleat;
        private byte lastBleat;
        private BoxCollider carryShape;
        private NetworkArtifactCarry carry;
        private readonly Collider[] overlaps = new Collider[24];
        private readonly RaycastHit[] sweeps = new RaycastHit[24];
        private Transform sampledHolder;
        private Vector3 previousCarryCenter, previousHolderPosition;
        private Quaternion previousCarryRotation;
        private float carryArmedAt;
        private bool touchingWhileHeld;

        public void Configure(NoiseChannel channel, AudioClip voice, Animator walk, Transform headBone)
        { noise = channel; bleat = voice; gait = walk; head = headBone; }

        public void ConfigureWindow(Transform centre, Vector3 halfSize)
        { window = centre; openingHalf = halfSize; }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            carryShape = GetComponent<BoxCollider>();
            shape = carryShape;
            carry = GetComponent<NetworkArtifactCarry>();
            item = GetComponent<HeldItem>();
            path = new NavMeshPath();
            if (gait)
            {
                gait.applyRootMotion = false;
                gait.speed = 0;
            }
            nextGlance = Time.time + glanceInterval.x;
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsServer) return;
            var walking = !ClearStalledWindow() && StepNavigation();
            motion.Value = walking ? Motion.Walking :
                item.IsHeld || released && !settled ? Motion.CarriedOrAirborne : Motion.Idle;
        }

        private bool ClearStalledWindow()
        {
            if (!window || !released || item.IsHeld || body.isKinematic ||
                body.linearVelocity.sqrMagnitude > .16f ||
                !shape.bounds.Intersects(new Bounds(window.position,Vector3.Scale(2f*openingHalf,window.lossyScale))))
            {
                sillJamTime = 0f;
                return false;
            }

            sillJamTime += Time.fixedDeltaTime;
            if (sillJamTime < sillJamSeconds) return true;

            // The sill isn't walkable. Unwedge only a stopped sheep, on the side its centre reached.
            var location = window.InverseTransformPoint(body.worldCenterOfMass);
            float side = location.x < 0f ? -1f : 1f;
            var facing = Quaternion.LookRotation(side*window.right,Vector3.up);
            var scale = transform.lossyScale;
            var half = Vector3.Scale(carryShape.size*.5f,scale);
            var offset = facing*Vector3.Scale(carryShape.center,scale);
            for (int attempt=0;attempt<2;attempt++)
            {
                var destination = window.TransformPoint(new Vector3(side*(1.25f+attempt*.90f),
                    location.y,0f));
                int count = Physics.OverlapBoxNonAlloc(destination+offset,half,overlaps,facing,~0,
                    QueryTriggerInteraction.Ignore);
                if (count == overlaps.Length) continue;
                bool free = true;
                for (int i=0;i<count;i++)
                    if (overlaps[i] && !overlaps[i].transform.IsChildOf(transform) &&
                        !Physics.GetIgnoreLayerCollision(gameObject.layer,overlaps[i].gameObject.layer))
                    { free = false; break; }
                if (!free) continue;

                body.position = destination;
                body.rotation = facing;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                settled = false;
                corners = null;
                sillJamTime = 0f;
                return true;
            }
            return true;
        }

        private bool StepNavigation()
        {
            if (item.IsHeld)
            {
                released = true;
                settled = false;
                corners = null;
                body.constraints = RigidbodyConstraints.None;
                return false;
            }
            if (!released || body.isKinematic || Mathf.Abs(body.linearVelocity.y) > .45f ||
                !Physics.Raycast(body.position, Vector3.down, out var ground, shape.bounds.extents.y + .16f,
                    ~0, QueryTriggerInteraction.Ignore) || ground.normal.y < .65f) return false;
            if (!settled)
            {
                if (body.linearVelocity.sqrMagnitude > .45f || body.angularVelocity.sqrMagnitude > 2f) return false;
                settled = true;
                body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                body.rotation = Quaternion.Euler(0, body.rotation.eulerAngles.y, 0);
            }

            if (corners == null || corner >= corners.Length)
            {
                if (Time.time < nextPath) return false;
                nextPath = Time.time + .30f;
                PickPath(ground.point);
                if (corners == null) return false;
            }

            var direction = Vector3.ProjectOnPlane(corners[corner] - body.position, Vector3.up);
            if (direction.sqrMagnitude < .055f)
            {
                ++corner;
                return false;
            }
            direction.Normalize();
            if (body.SweepTest(direction, out var obstacle, .14f, QueryTriggerInteraction.Ignore) && obstacle.normal.y < .55f)
            {
                corners = null;
                body.linearVelocity = Vector3.up * body.linearVelocity.y;
                return false;
            }
            body.MoveRotation(Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(direction),
                220f * Time.fixedDeltaTime));
            body.linearVelocity = direction * .95f + Vector3.up * body.linearVelocity.y;
            return true;
        }

        private void LateUpdate()
        {
            if (IsSpawned && IsServer) CheckHeldImpact();
            var state = item.IsHeld ? Motion.CarriedOrAirborne : motion.Value;
            if (gait) gait.speed = state == Motion.Walking ? walkPlaybackSpeed : 0;
            if (!head) return;

            // Pause and release do not always rewrite the Animator's pose. Track the unoffset head
            // so the last frame's glance never becomes the next frame's animation baseline.
            if (!posedHead || Quaternion.Angle(previousHead, head.localRotation) > .05f)
                baseHead = head.localRotation;

            if (state == Motion.CarriedOrAirborne)
            {
                glanceTime = 0;
                nextGlance = Time.time + glanceInterval.x;
            }
            else if (Time.time >= nextGlance)
            {
                glanceTime = Time.time;
                glanceYaw = (glances.Next(2) == 0 ? -1 : 1) *
                    Mathf.Lerp(glanceDegrees * .6f, glanceDegrees, (float)glances.NextDouble());
                nextGlance = Time.time + glanceSeconds +
                    Mathf.Lerp(glanceInterval.x, glanceInterval.y, (float)glances.NextDouble());
            }

            float t = glanceTime > 0 ? Mathf.Clamp01((Time.time - glanceTime) / glanceSeconds) : 0;
            float envelope = Mathf.Sin(t * Mathf.PI);
            var axis = head.parent.InverseTransformDirection(transform.up);
            head.localRotation = Quaternion.AngleAxis(glanceYaw * envelope * envelope, axis) * baseHead;
            previousHead = head.localRotation;
            posedHead = true;
        }

        private void PickPath(Vector3 feet)
        {
            corners = null;
            if (!NavMesh.SamplePosition(feet, out var start, .72f, NavMesh.AllAreas)) return;
            for (int attempt = 0; attempt < 18; ++attempt)
            {
                var direction = Random.insideUnitCircle.normalized;
                float distance = Random.Range(1.15f, 3.7f);
                var sample = start.position + new Vector3(direction.x, 0, direction.y) * distance;
                if (!NavMesh.SamplePosition(sample, out var end, .55f, NavMesh.AllAreas) ||
                    Mathf.Abs(end.position.y - start.position.y) > .45f ||
                    (end.position - start.position).sqrMagnitude < .95f ||
                    !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) ||
                    path.status != NavMeshPathStatus.PathComplete) continue;
                corners = path.corners;
                corner = corners.Length > 1 && Vector3.Distance(feet, start.position) < .21f ? 1 : 0;
                return;
            }
        }

        private void CheckHeldImpact()
        {
            var holder = item.IsHeld ? carry.Holder() : null;
            if (!holder)
            {
                sampledHolder = null;
                touchingWhileHeld = false;
                return;
            }

            var center = transform.TransformPoint(carryShape.center);
            var rotation = transform.rotation;
            var carrier = holder.transform;
            if (sampledHolder != carrier)
            {
                sampledHolder = carrier;
                previousCarryCenter = center;
                previousCarryRotation = rotation;
                previousHolderPosition = carrier.position;
                carryArmedAt = Time.time + .45f;
                touchingWhileHeld = false;
                return;
            }

            // The shared hold rig disables item colliders so the animal cannot push its own carrier.
            // Sample the original body shape after the two-hand pose is resolved.
            Physics.SyncTransforms();
            var size = Vector3.Scale(carryShape.size, transform.lossyScale);
            var half = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) * .5f;
            var travel = center - previousCarryCenter;
            int nearby = Physics.OverlapBoxNonAlloc(center, half, overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
            Collider contact = null;
            for (int i = 0; i < nearby; i++)
                if (CanHit(overlaps[i], carrier)) { contact = overlaps[i]; break; }

            var carrierTravel = carrier.position - previousHolderPosition;
            if (!touchingWhileHeld && Time.time >= carryArmedAt && Time.deltaTime > 0 && carrierTravel.sqrMagnitude < 1f)
            {
                float reach = travel.magnitude;
                RaycastHit closest = default;
                if (reach > .001f)
                {
                    int hits = Physics.BoxCastNonAlloc(previousCarryCenter, half, travel / reach, sweeps,
                        previousCarryRotation, reach, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < hits; i++)
                        if (CanHit(sweeps[i].collider, carrier) &&
                            (!closest.collider || sweeps[i].distance < closest.distance)) closest = sweeps[i];
                }

                // Use the carrier's pace; pose bobbing near the wall must not turn an ordinary walk into a sprint.
                var velocity = holder.IsOwner && carrier.TryGetComponent<PlayerBodyMover>(out var mover)
                    ? mover.WorldVelocity : carrierTravel / Time.deltaTime;
                velocity += Vector3.ClampMagnitude((travel - carrierTravel) / Time.deltaTime, .45f);
                if (closest.collider)
                {
                    var other = closest.rigidbody ? closest.rigidbody.GetPointVelocity(closest.point) : Vector3.zero;
                    ReportImpact(Vector3.Dot(velocity - other, -closest.normal), carriedImpactSpeed);
                }
                else if (contact)
                {
                    var point = contact.ClosestPoint(center);
                    var towards = point - center;
                    if (towards.sqrMagnitude < .0001f) towards = travel;
                    var turnTravel = point - center - previousCarryRotation * Quaternion.Inverse(rotation) * (point - center);
                    var other = contact.attachedRigidbody ? contact.attachedRigidbody.GetPointVelocity(point) : Vector3.zero;
                    ReportImpact(Vector3.Dot(velocity + turnTravel / Time.deltaTime - other, towards.normalized), carriedImpactSpeed);
                }
            }

            touchingWhileHeld = contact;
            previousCarryCenter = center;
            previousCarryRotation = rotation;
            previousHolderPosition = carrier.position;
        }

        private bool CanHit(Collider other, Transform carrier) =>
            other && other != carryShape && !other.transform.IsChildOf(carrier) && !other.transform.IsChildOf(transform)
            && !Physics.GetIgnoreLayerCollision(carryShape.gameObject.layer, other.gameObject.layer);

        private void OnCollisionEnter(Collision collision)
        {
            if (IsSpawned && IsServer && !item.IsHeld)
                ReportImpact(collision.relativeVelocity.magnitude, impactSpeed);
        }

        private void ReportImpact(float speed, float minimumSpeed)
        {
            if (speed < minimumSpeed || Time.time < nextBleat) return;
            nextBleat = Time.time + 1.1f;
            lastBleat = FarmAudio.NextBleat(lastBleat);
            BleatRpc(lastBleat);
            if (noise) noise.Confirm(new NoiseEvent(name, transform.position, NetworkManager.ServerTime.Time,
                Mathf.Clamp01(.56f + (speed - minimumSpeed) * .06f), NoiseKind.Creature));
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BleatRpc(byte variant)
        {
            var selected = FarmAudio.Bleat(variant, bleat);
            if (!selected) return;
            var source = GetComponent<AudioSource>();
            DarkFantasy.Audio.GameAudioSettings.RouteSfx(source);
            source.PlayOneShot(selected);
        }
    }
}
