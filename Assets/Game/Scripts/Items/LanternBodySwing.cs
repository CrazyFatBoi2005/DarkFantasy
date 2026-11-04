using UnityEngine;

namespace DarkFantasy.Items
{
    // Runs after the hand pose and before the owner-view geometry is copied.
    [DefaultExecutionOrder(190), DisallowMultipleComponent, RequireComponent(typeof(HeldItem))]
    public sealed class LanternBodySwing : MonoBehaviour
    {
        [Header("Suspension")]
        [SerializeField, Tooltip("Pivot at the contact between the carry ring and lamp body.")]
        private Transform suspension;
        [SerializeField, Min(.1f)] private float frequency = 1.5f;
        [SerializeField, Range(.05f, 2f)] private float damping = .6f;
        [SerializeField, Range(0f, 70f)] private float maximumAngle = 18f;
        [SerializeField, Min(0f)] private float accelerationResponse = .5f;
        [SerializeField, Min(.01f)] private float accelerationSmoothing = .09f;

        private HeldItem item;
        private Vector3 previousPosition, previousVelocity, acceleration;
        private Vector2 angle, angularVelocity;
        private Quaternion rest;
        private bool sampled, wasHeld;

        private void Awake() { item = GetComponent<HeldItem>(); if (suspension != null) rest = suspension.localRotation; }
        private void OnEnable() { sampled = false; }
        private void OnDisable() { if (suspension != null) suspension.localRotation = rest; }

        private void LateUpdate()
        {
            if (suspension == null || item == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 position = suspension.position;
            bool reset = !sampled || wasHeld != item.IsHeld || Vector3.Distance(position, previousPosition) > 1f;
            if (reset)
            {
                previousPosition = position; previousVelocity = acceleration = Vector3.zero;
                angle = angularVelocity = Vector2.zero; sampled = true;
            }
            Vector3 velocity = (position - previousPosition) / dt;
            Vector3 measured = Vector3.ClampMagnitude((velocity - previousVelocity) / dt, 25f);
            acceleration = Vector3.Lerp(acceleration, measured, 1f - Mathf.Exp(-dt / accelerationSmoothing));
            previousPosition = position; previousVelocity = velocity; wasHeld = item.IsHeld;
            Vector2 target = Vector2.zero;
            if (item.IsHeld)
            {
                // The gait wrist is deliberately irregular; use the carrier's locomotion signal
                // instead of interpreting animated socket jitter as physical acceleration.
                var carrier = GetComponentInParent<Locomotion.PlayerZombieMover>();
                Vector3 force = carrier != null ? carrier.Acceleration : acceleration;
                Quaternion basis = carrier != null ? carrier.transform.rotation : transform.rotation;
                Vector3 up = Quaternion.Inverse(basis) * (Vector3.up * Mathf.Max(1f, Physics.gravity.magnitude)
                    + force * accelerationResponse);
                target = new Vector2(Mathf.Atan2(up.z, up.y), -Mathf.Atan2(up.x, up.y)) * Mathf.Rad2Deg;
            }
            Step(ref angle, ref angularVelocity, target, frequency, damping, maximumAngle, dt);
            suspension.localRotation = rest * Quaternion.Euler(angle.x, 0f, angle.y);
        }

        public static void Step(ref Vector2 angle, ref Vector2 velocity, Vector2 target,
            float frequency, float damping, float limit, float deltaTime)
        {
            target = Vector2.ClampMagnitude(target, Mathf.Max(0f, limit));
            float remaining = Mathf.Clamp(deltaTime, 0f, .1f);
            float omega = 2f * Mathf.PI * Mathf.Max(.1f, frequency);
            while (remaining > 0f)
            {
                float dt = Mathf.Min(remaining, 1f / 240f);
                velocity += ((target - angle) * (omega * omega) - 2f * Mathf.Max(.05f, damping) * omega * velocity) * dt;
                angle += velocity * dt;
                if (angle.magnitude > limit)
                {
                    angle = Vector2.ClampMagnitude(angle, Mathf.Max(0f, limit));
                    Vector2 normal = angle.normalized;
                    velocity -= normal * Mathf.Max(0f, Vector2.Dot(velocity, normal));
                }
                remaining -= dt;
            }
        }
    }
}
