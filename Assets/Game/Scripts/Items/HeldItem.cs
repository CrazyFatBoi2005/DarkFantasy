using UnityEngine;

namespace DarkFantasy.Items
{
    /// <summary>
    /// Marks a prop as something a dead hand can pick up, and owns the two things only the prop
    /// itself knows: where it is gripped, and what that grip does to the arm carrying it.
    ///
    /// Design B4 (2026-08-01): <b>the item knows the grip, the socket does not</b>. A socket that
    /// knew its items would need a table of every prop in the game; an item that knows its own
    /// grip is one child transform an artist drags into the palm by eye. Three fields is the whole
    /// contract — no mass, no interface, no category enum. Weight was deliberately left out: the
    /// carry pose is a number the artist sets per prop, and deriving it from mass would only add a
    /// curve to tune between them.
    ///
    /// Knowledge is NOT here. <c>DarkFantasy.Knowledge.ItemIdentity</c> sits on the same object
    /// and does the `?` rendering on its own; the two never talk.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeldItem : MonoBehaviour
    {
        [Tooltip("Where the palm takes hold. Its position is the contact point, its axes the way "
               + "the item lies in the hand. Empty falls back to the item's own origin.")]
        [SerializeField] private Transform grip;

        [Tooltip("Hands this occupies. 2 is authored now and refused at runtime until the left "
               + "socket exists — see B4 slice 2.")]
        [Range(1, 2)][SerializeField] private int handCount = 1;

        [Tooltip("Stance shift of the SHOULDER while this is carried, degrees on that spring's "
               + "swing axis. Zero keeps the pose the scene was tuned to. The spring carries the "
               + "arm there — this is a target, not a snap.")]
        [SerializeField] private float shoulderShiftDegrees;

        [Tooltip("Stance shift of the FOREARM while this is carried. A grip that needs the elbow "
               + "as well as the shoulder is just a second number — the pose channel is per bone.")]
        [SerializeField] private float forearmShiftDegrees;

        private Rigidbody body;
        private Collider[] colliders;
        private bool physicsCached;

        public Transform Grip => grip != null ? grip : transform;

        public int HandCount => handCount;

        /// <summary>
        /// Rides ON TOP of the arm's tuned pose through <c>ProceduralRig.SetPoseShift</c>, never
        /// replacing it. That is what makes "how much of the scene's -65 shoulder is carrying and
        /// how much is just how this corpse hangs" a question nobody has to answer: the shift is
        /// added whole, and zero means nothing changes.
        /// </summary>
        public float ShoulderShiftDegrees => shoulderShiftDegrees;

        /// <inheritdoc cref="ShoulderShiftDegrees"/>
        public float ForearmShiftDegrees => forearmShiftDegrees;

        public bool IsHeld { get; private set; }

        /// <summary>
        /// Snap into a hand socket. The item goes kinematic and stops colliding for as long as it
        /// is carried: a live collider on the end of an arm bone spends every frame shoving the
        /// player's own capsule, and a live rigidbody fights the bone for authority over the same
        /// transform. Both are the same bug wearing different hats — physics and animation each
        /// think they own the position.
        /// </summary>
        public void AttachTo(Transform socket)
        {
            if (socket == null)
            {
                return;
            }

            CachePhysics();

            if (body != null)
            {
                // Going kinematic is enough — Unity drops the stored velocities itself. Writing
                // them first only earns "Setting linear velocity of a kinematic body is not
                // supported" twice per pick-up for an item that was ALREADY parked kinematic in
                // the scene, which is how anything starting in a hand is authored.
                body.isKinematic = true;
            }

            SetCollidersEnabled(false);

            transform.SetParent(socket, false);

            Transform gripPoint = Grip;
            // Read the grip in the ROOT's frame rather than trusting localPosition: a grip nested
            // two levels down is a perfectly reasonable thing for an artist to make, and the
            // matrix walk costs nothing next to being wrong about it.
            Vector3 gripLocalPosition = transform.InverseTransformPoint(gripPoint.position);
            Quaternion gripLocalRotation = Quaternion.Inverse(transform.rotation) * gripPoint.rotation;

            HeldItemMath.LocalPoseUnderSocket(
                gripLocalPosition,
                gripLocalRotation,
                transform.localScale,
                out Vector3 localPosition,
                out Quaternion localRotation);

            transform.localPosition = localPosition;
            transform.localRotation = localRotation;

            IsHeld = true;
        }

        /// <summary>
        /// Leave the hand at the item's current world pose. <paramref name="launchVelocity"/> of
        /// zero is the "put it down" verb — it still falls, it just is not thrown.
        /// </summary>
        public void Release(Vector3 launchVelocity)
        {
            transform.SetParent(null, true);

            SetCollidersEnabled(true);

            if (body != null)
            {
                body.isKinematic = false;
                body.linearVelocity = launchVelocity;
            }

            IsHeld = false;
        }

        private void CachePhysics()
        {
            if (physicsCached)
            {
                return;
            }

            body = GetComponentInChildren<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>(true);
            physicsCached = true;
        }

        private void SetCollidersEnabled(bool value)
        {
            if (colliders == null)
            {
                return;
            }

            foreach (Collider target in colliders)
            {
                if (target != null)
                {
                    target.enabled = value;
                }
            }
        }
    }
}
