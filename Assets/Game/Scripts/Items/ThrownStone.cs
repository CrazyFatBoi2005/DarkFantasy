using DarkFantasy.Locomotion;
using UnityEngine;

namespace DarkFantasy.Items
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HeldItem), typeof(Rigidbody))]
    public sealed class ThrownStone : MonoBehaviour
    {
        [Min(.1f)] [SerializeField] private float minimumImpactSpeed = 1f;
        [Min(.1f)] [SerializeField] private float flightSeconds = 5f;
        private HeldItem item;
        private Rigidbody body;
        private Transform thrower;
        private Vector3 incomingVelocity;
        private float expiresAt;
        public bool Armed { get; private set; }
        public Vector3 LastImpactVelocity { get; private set; }
        public Collider LastImpactCollider { get; private set; }
        public bool LastImpactWasHead { get; private set; }
        public bool LastImpactReported { get; private set; }

        private void OnEnable()
        {
            item = GetComponent<HeldItem>();
            body = GetComponent<Rigidbody>();
            item.PickedUp += Disarm;
            item.Launched += Arm;
        }

        private void OnDisable()
        {
            if (item != null) { item.PickedUp -= Disarm; item.Launched -= Arm; }
            Disarm();
        }

        private void Arm(ThrowLaunch launch, Transform owner)
        {
            LastImpactCollider = null;
            LastImpactWasHead = LastImpactReported = false;
            thrower = owner;
            incomingVelocity = launch.Velocity;
            // Sphere stones can use sweep CCD. Speculative contacts can otherwise consume
            // the throw on nearby geometry before any real impact reaches the character.
            if (body != null && !body.isKinematic) body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Armed = launch.Velocity.sqrMagnitude >= minimumImpactSpeed * minimumImpactSpeed;
            expiresAt = Time.time + flightSeconds;
        }

        private void Disarm() => Armed = false;

        private void FixedUpdate()
        {
            if (!Armed) return;
            if (Time.time >= expiresAt || item.IsHeld) { Disarm(); return; }
            // Cache before the solver reflects or removes the incoming velocity.
            incomingVelocity = body.linearVelocity;
        }

        private void OnCollisionEnter(Collision collision)
        {
            Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : body.position;
            TryImpact(collision.collider, point);
        }

        public bool TryImpact(Collider collider, Vector3 point)
        {
            if (!Armed || collider == null) return false;
            if (thrower != null && collider.transform.IsChildOf(thrower)) return false;
            LastImpactVelocity = incomingVelocity;
            LastImpactCollider = collider;
            Armed = false;
            PlayerImpactReceiver target = collider.GetComponentInParent<PlayerImpactReceiver>();
            if (target == null || target.Ragdoll == null || target.Ragdoll.Dead
                || incomingVelocity.sqrMagnitude < minimumImpactSpeed * minimumImpactSpeed) return false;
            bool head = collider == target.Ragdoll.HeadHitCollider || target.IsHeadContact(point, .1f);
            LastImpactWasHead = head;
            LastImpactReported = true;
            target.ReceiveStoneHit(incomingVelocity, point, head);
            return true;
        }
    }
}
