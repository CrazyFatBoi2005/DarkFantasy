using DarkFantasy.Locomotion;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider), typeof(FarmPigPose))]
    public sealed class FarmPig : NetworkBehaviour
    {
        [SerializeField] private Collider ground;
        [SerializeField] private Transform[] pasture;
        [SerializeField] private Vector3 mudSpot;
        [SerializeField] private bool rightShoulder;
        [SerializeField] private bool startsAtMud;

        private readonly NetworkVariable<double> networkWallow = new(-1);
        private readonly NetworkVariable<bool> networkCoated = new(false);
        private readonly Collider[] contacts = new Collider[24];
        private Rigidbody motor;
        private BoxCollider shape;
        private FarmPigPose pose;
        private FarmPigMud mud;
        private Bounds roamBounds;
        private Vector3 destination, detour, previousPosition;
        private bool moving, visitingMud, diverting, coated;
        private int stopsBeforeMud, lastPoint = -1;
        private float speed, idleUntil, stalled, gaitDistance, gaitWeight;
        private AnimalFootsteps footsteps;
        private double wallow = -1;

        public bool RightShoulder => rightShoulder;
        public bool IsMuddy => IsSpawned ? networkCoated.Value : coated;
        public float WallowAge => StartTime < 0 ? -1f : Mathf.Max(0f, (float)(Clock - StartTime));
        private double StartTime => IsSpawned ? networkWallow.Value : wallow;
        private double Clock => IsSpawned ? NetworkManager.ServerTime.Time : Time.timeAsDouble;

        public void SetPen(Collider floor, Transform[] destinations, Vector3 bath, bool right, bool visitFirst)
        {
            ground = floor;
            pasture = destinations;
            mudSpot = bath;
            rightShoulder = right;
            startsAtMud = visitFirst;
        }

        private void Awake()
        {
            motor = GetComponent<Rigidbody>();
            shape = GetComponent<BoxCollider>();
            pose = GetComponent<FarmPigPose>();
            mud = GetComponent<FarmPigMud>();
            previousPosition = transform.position;
            stopsBeforeMud = startsAtMud ? 0 : 1;
            roamBounds = new Bounds(mudSpot, Vector3.zero);
            roamBounds.Encapsulate(previousPosition);
            if (pasture != null)
                foreach (var point in pasture) if (point) roamBounds.Encapsulate(point.position);
            roamBounds.Expand(new Vector3(1.4f, 3f, 1.2f));
        }

        private void OnEnable() => PlayerControllerMotion.RegisterWalkAroundBody(shape);
        private void OnDisable() => PlayerControllerMotion.UnregisterWalkAroundBody(shape);

        private void FixedUpdate()
        {
            if (!ground || pasture == null || pasture.Length == 0) return;
            if (Unity.Netcode.NetworkManager.Singleton && (!IsSpawned || !IsServer)) return;
            float dt = Time.fixedDeltaTime;
            if (wallow >= 0d)
            {
                if (Clock - wallow < FarmPigPose.Duration) return;
                coated = true;
                if (IsSpawned) networkCoated.Value = true;
                SetWallow(-1);
                stopsBeforeMud = Random.Range(1, 4);
                Pause(.35f);
                return;
            }
            if (!moving)
            {
                if (Time.time < idleUntil) return;
                visitingMud = stopsBeforeMud == 0;
                if (visitingMud) destination = mudSpot;
                else
                {
                    int index = lastPoint < 0 ? Random.Range(0, pasture.Length)
                        : (lastPoint + Random.Range(1, pasture.Length)) % pasture.Length;
                    lastPoint = index;
                    destination = pasture[index].position;
                }
                speed = Random.Range(.53f,.84f);
                moving = true;
            }
            Vector3 target = diverting ? detour : destination;
            var delta = Vector3.ProjectOnPlane(target - motor.position, Vector3.up);
            if (delta.sqrMagnitude < .11f * .11f)
            {
                if (diverting) { diverting = false; stalled = 0f; return; }
                if (visitingMud) SetWallow(Clock);
                else stopsBeforeMud--;
                Pause(Random.Range(.7f, 2f));
                return;
            }

            Vector3 forward = delta.normalized;
            Quaternion heading = Quaternion.LookRotation(forward) * Quaternion.Euler(0f, -9f, 0f);
            var rotation = Quaternion.RotateTowards(motor.rotation, heading, 155f * dt);
            bool turned = Clear(motor.position, rotation);
            if (turned) motor.MoveRotation(rotation);
            if (turned && Quaternion.Angle(rotation, heading) > 35f) return;

            float step = Mathf.Min(delta.magnitude, dt * speed);
            // Back out along the open path when there is insufficient room to pivot beside a cage.
            var next = motor.position + forward * (turned ? step : step * .55f);
            var travelRotation = turned ? rotation : motor.rotation;
            if (Clear(next + forward * .07f, travelRotation) && GroundAt(next, out next))
            {
                motor.MovePosition(next);
                stalled = 0f;
                return;
            }
            stalled += dt;
            if (stalled < .28f) return;
            if (!diverting && TryDetour(forward)) return;
            if (stalled > 1.15f)
            {
                // Leave a crowded bathing spot and try again after another pasture stop.
                if (visitingMud) stopsBeforeMud = 1;
                Pause(Random.Range(.7f, 1.45f));
            }
        }

        private void SetWallow(double start)
        {
            wallow = start;
            if (IsSpawned) networkWallow.Value = start;
        }

        private void Pause(float seconds)
        {
            moving = diverting = false;
            stalled = 0f;
            idleUntil = Time.time + seconds;
        }

        private bool TryDetour(Vector3 forward)
        {
            for (int i = 0; i < 4; i++)
            {
                float angle = (62f + i / 2 * 35f) * (i % 2 == 0 ? 1f : -1f);
                var side = Quaternion.Euler(0f, angle, 0f) * forward;
                var next = motor.position + side * .85f;
                var rotation = Quaternion.LookRotation(side);
                if (!Clear(motor.position + side * .4f, rotation) || !Clear(next, rotation) || !GroundAt(next, out detour)) continue;
                diverting = true;
                stalled = 0f;
                return true;
            }
            return false;
        }

        private bool GroundAt(Vector3 p, out Vector3 next)
        {
            if (roamBounds.Contains(p) && ground.Raycast(new Ray(p + Vector3.up, Vector3.down), out var hit, 2f) &&
                Mathf.Abs(hit.point.y - motor.position.y) < .28f)
            {
                next = hit.point + Vector3.up * .014f;
                return true;
            }
            next = default;
            return false;
        }

        private bool Clear(Vector3 root, Quaternion rotation)
        {
            var scale = transform.lossyScale;
            var center = root + rotation * Vector3.Scale(shape.center, scale);
            var half = Vector3.Scale(shape.size * .5f, scale) + new Vector3(.025f, 0f, .025f);
            int count = Physics.OverlapBoxNonAlloc(center, half, contacts, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (contacts[i] != shape && contacts[i] != ground) return false;
            return count < contacts.Length;
        }

        private void LateUpdate()
        {
            float step = Vector3.Distance(transform.position, previousPosition);
            previousPosition = transform.position;
            float dt = Mathf.Max(Time.deltaTime, .0001f);
            if (step < .3f) gaitDistance += step;
            gaitWeight = Mathf.MoveTowards(gaitWeight, Mathf.Clamp01(step / dt / .5f), 7f * dt);
            float age = WallowAge;
            pose.Apply(age, rightShoulder, gaitDistance, gaitWeight);
            if (age < 0f) footsteps.Advance(gameObject, step, .22f, "Pig");
            shape.center = pose.HullCenter;
            mud.Present(age, rightShoulder, IsMuddy, gaitDistance, step, mudSpot);
        }
    }
}
