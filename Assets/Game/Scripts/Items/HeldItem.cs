using System.Collections.Generic;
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
    /// grip contract. Item metadata is independent of that grip. Weight was deliberately left out: the
    /// carry pose is a number the artist sets per prop, and deriving it from mass would only add a
    /// curve to tune between them.
    ///
    /// Knowledge is NOT here. <c>DarkFantasy.Knowledge.ItemIdentity</c> sits on the same object
    /// and does the `?` rendering on its own; the two never talk.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeldItem : MonoBehaviour
    {
        [Header("Item metadata")]
        [SerializeField, Tooltip("Общее русское название предмета. Не является ID и не меняет условия квеста.")]
        private string displayName;
        [SerializeField, Tooltip("Категория предмета независима от возможности его осматривать и от слота экипировки.")]
        private ItemCategory itemCategory;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? ItemMetadata.DefaultName(itemCategory) : displayName;
        public ItemCategory Category => itemCategory;
        [SerializeField, Range(0f, 1f), Tooltip("Soft wrist sway while walking/turning. Zero disables it; authored grip and display anchor stay unchanged.")]
        private float carrySway;
        public float CarrySway => carrySway;

        [Tooltip("Where the palm takes hold. Its position is the contact point, its axes the way "
               + "the item lies in the hand. Empty falls back to the item's own origin.")]
        [SerializeField] private Transform grip;

        [Tooltip("1: ordinary one-hand item. 2: heavy, requires carry permission and two authored grips.")]
        [Range(1, 2)][SerializeField] private int handCount = 1;

        [Tooltip("Stance shift of the SHOULDER while this is carried, degrees on that spring's "
               + "swing axis. Zero keeps the pose the scene was tuned to. The spring carries the "
               + "arm there — this is a target, not a snap.")]
        [SerializeField] private float shoulderShiftDegrees;

        [Tooltip("Stance shift of the FOREARM while this is carried. A grip that needs the elbow "
               + "as well as the shoulder is just a second number — the pose channel is per bone.")]
        [SerializeField] private float forearmShiftDegrees;

        public event System.Action PickedUp;
        public event System.Action<ThrowLaunch, Transform> Launched;
        private Transform holder;
        private Rigidbody body;
        private Collider[] colliders;
        private bool physicsCached;
        private RigidbodyInterpolation releasedInterpolation;
        private bool[] colliderEnabled;
        private Bounds localThrowBounds;
        private bool hasIgnoredOwnerCollisions;
        private readonly List<OwnerCollision> ownerCollisions = new List<OwnerCollision>();

        private struct OwnerCollision
        {
            public Collider Item;
            public Collider Owner;
            public bool TemporarilyIgnored;
        }

        public Transform Grip => grip != null ? grip : transform;
        [SerializeField, Tooltip("Authored physical grip shared with the grip workshop. Empty preserves the legacy grip.")]
        private GripPoseProfile gripProfile;
        public GripPoseProfile GripProfile => gripProfile;
        public void SetGripProfile(GripPoseProfile profile) { gripProfile = profile; RefreshAuthoredGrip(); }
        public void RefreshAuthoredGrip()
        {
            if (!IsHeld || !gripProfile) return;
            transform.localPosition = gripProfile.ItemPosition;
            transform.localRotation = gripProfile.ItemRotation;
        }

        [Header("Physical carry orientation")]
        [SerializeField, Tooltip("Model orientation in the stabilized physical carry pose.")]
        [UnityEngine.Serialization.FormerlySerializedAs("viewEulerAngles")]
        private Vector3 carryEulerAngles;
        public Quaternion CarryRotation => Quaternion.Euler(carryEulerAngles);
        [SerializeField, Tooltip("Use this item's authored wrist position instead of the carrier default.")]
        private bool overrideCarryWristOffset;
        [SerializeField, Tooltip("Wrist from shoulder in arm lengths: right, up, forward. Solved by real arm IK without stretching.")]
        private Vector3 carryWristOffset = new Vector3(.08f,.08f,.93f);
        [SerializeField, Tooltip("Keep wrist height relative to the smoothed eye while climbing stairs; actual arm reach still limits the pose.")]
        private bool stabilizeCarryEyeHeight;
        [SerializeField, Tooltip("Wrist height relative to the camera in metres; negative lowers the grip.")]
        private float carryEyeHeightOffset = -.3f;
        public bool StabilizeCarryEyeHeight => gripProfile ? gripProfile.EyeHeight : stabilizeCarryEyeHeight;
        public float CarryEyeHeightOffset => gripProfile ? gripProfile.EyeOffset : carryEyeHeightOffset;
        public Vector3 ResolveCarryWristOffset(Vector3 fallback) => gripProfile ? gripProfile.WristOffset : overrideCarryWristOffset ? carryWristOffset : fallback;
        [SerializeField, Min(0f), Tooltip("Handle contact radius in metres; zero uses the complete item volume for finger contact.")]
        private float gripContactRadius;
        public float GripContactRadius => gripContactRadius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y), Mathf.Abs(transform.lossyScale.z));
        [SerializeField, Tooltip("Use the anatomical palm contact instead of the legacy wrist socket.")]
        private bool usePalmContact;
        [SerializeField, Range(.2f, 1f)] private float palmContactAlong = .65f;
        [SerializeField, Min(0f)] private float palmSurfaceOffset = .012f;
        public bool UsePalmContact => gripProfile == null && usePalmContact;
        public float PalmContactAlong => palmContactAlong;
        public float PalmSurfaceOffset => palmSurfaceOffset;



        public int HandCount => handCount;
        [SerializeField, Tooltip("Bulky item: needs both hands, but can be lifted and thrown without the heavy-lift ability.")]
        private bool bulkyThrowable;
        public bool IsBulkyThrowable => handCount == 2 && bulkyThrowable;
        public bool CanThrow => handCount == 1 || IsBulkyThrowable;
        public bool UsesHeavyPlacement => handCount == 2 && !IsBulkyThrowable;
        [Tooltip("Left-hand contact point for a heavy object; the ordinary Grip is the right-hand contact.")]
        [SerializeField] private Transform secondaryGrip;
        public Transform SecondaryGrip => secondaryGrip;
        public bool HasTwoHandGrips => grip != null && secondaryGrip != null && grip != secondaryGrip;
        internal Bounds CarryLocalBounds { get { CachePhysics(); return localThrowBounds; } }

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
            ItemHands hands = socket.GetComponentInParent<ItemHands>();
            holder = hands != null ? hands.transform : socket.root;
            RestoreOwnerCollisions();
            CacheOwnerCollisions(socket);

            if (body != null)
            {
                // Going kinematic is enough — Unity drops the stored velocities itself. Writing
                // them first only earns "Setting linear velocity of a kinematic body is not
                // supported" twice per pick-up for an item that was ALREADY parked kinematic in
                // the scene, which is how anything starting in a hand is authored.
                // An interpolated Rigidbody owns the rendered world pose, even when kinematic.
                // Hand animation must own it exclusively until release.
                if (!IsHeld) releasedInterpolation = body.interpolation;
                body.interpolation = RigidbodyInterpolation.None;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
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
            if (gripProfile)
            {
                transform.localPosition = gripProfile.ItemPosition;
                transform.localRotation = gripProfile.ItemRotation;
            }
            if (body != null)
            {
                body.position = body.transform.position;
                body.rotation = body.transform.rotation;
            }

            IsHeld = true;
            SetInteractionAimEnabled(false);
            PickedUp?.Invoke();
        }

        /// <summary>Release with the predicted COM origin and velocity.</summary>
        public void Release(ThrowLaunch launch)
        {
            CachePhysics();
            // Re-enabling authored shapes can recompute automatic COM. Relocate only after
            // the normal release has restored collisions and made the body dynamic.
            Release(launch.Velocity);
            if (body != null)
            {
                Vector3 centre = body.transform.TransformPoint(body.centerOfMass);
                transform.position += launch.Origin - centre;
                body.position = body.transform.position;
                body.rotation = body.transform.rotation;
            }
            Launched?.Invoke(launch, holder);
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
                // The animated hand moves Transform while physics auto-sync is off. Commit
                // the release pose before making the body dynamic, or PhysX resumes at its
                // stale pose (which can be below the floor).
                body.position = body.transform.position;
                body.rotation = body.transform.rotation;
                body.isKinematic = false;
                if (IsHeld) body.interpolation = releasedInterpolation;
                body.linearVelocity = launchVelocity;
                body.angularVelocity = Vector3.zero;
                // Fast throws must not tunnel through the thin walls the preview detects.
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                IgnoreOwnerUntilSeparated();
            }

            IsHeld = false;
            SetInteractionAimEnabled(true);
        }

        /// <summary>Default on dynamic props; authored volume size is never overwritten at runtime.</summary>
        public DarkFantasy.Interaction.InteractionVolume EnsureInteractionVolume()
        {
            var physical = DarkFantasy.Interaction.InteractionVolume.FindPhysical(this);
            if (!physical || physical.isTrigger) return null;
            var existing = DarkFantasy.Interaction.InteractionVolume.ForPhysical(physical);
            if (existing) return existing;
            var volume = DarkFantasy.Interaction.InteractionVolume.Ensure(this, physical);
            volume.AddWorldPadding(name == "FarmNetworkLantern" ? new Vector3(.26f, .22f, .26f) : new Vector3(.36f, .30f, .36f));
            volume.Shape.enabled = !IsHeld;
            return volume;
        }

        private void Start() => EnsureInteractionVolume();

        private void CachePhysics()
        {
            if (physicsCached)
            {
                return;
            }

            body = GetComponentInChildren<Rigidbody>();
            colliders = System.Array.FindAll(GetComponentsInChildren<Collider>(true),
                collider => !collider.GetComponent<DarkFantasy.Interaction.InteractionVolume>());
            colliderEnabled = new bool[colliders.Length];
            // TorchItemSetup.ParkPhysics authors starting held items as kinematic with all
            // colliders disabled. That state is temporary, not an authored collision mask.
            bool parked = body != null && body.isKinematic && colliders.Length > 0;
            for (int i = 0; i < colliders.Length; i++)
                if (colliders[i].enabled) parked = false;
            bool hasBounds = false;
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                colliderEnabled[i] = collider.enabled || parked;
                if (!colliderEnabled[i] || collider.isTrigger) continue;
                Bounds bounds;
                if (collider is BoxCollider box) bounds = new Bounds(box.center, box.size);
                else if (collider is SphereCollider sphere)
                    bounds = new Bounds(sphere.center, Vector3.one * (2f * sphere.radius));
                else if (collider is CapsuleCollider capsule)
                {
                    Vector3 size = Vector3.one * (2f * capsule.radius);
                    size[capsule.direction] = Mathf.Max(capsule.height, 2f * capsule.radius);
                    bounds = new Bounds(capsule.center, size);
                }
                else if (collider is MeshCollider mesh && mesh.sharedMesh != null)
                    bounds = mesh.sharedMesh.bounds;
                else continue;

                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 sign = new Vector3((corner & 1) == 0 ? -1f : 1f,
                        (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                    Vector3 point = transform.InverseTransformPoint(collider.transform.TransformPoint(
                        bounds.center + Vector3.Scale(bounds.extents, sign)));
                    if (!hasBounds) { localThrowBounds = new Bounds(point, Vector3.zero); hasBounds = true; }
                    else localThrowBounds.Encapsulate(point);
                }
            }
            if (!hasBounds) localThrowBounds = new Bounds(Vector3.zero, Vector3.one * .1f);
            physicsCached = true;
        }

        /// <summary>State shared by preview and release. The sphere encloses all authored colliders.</summary>
        public bool TryGetThrowLaunch(Vector3 velocity, out ThrowLaunch launch)
        {
            CachePhysics();
            if (body == null)
            {
                launch = default;
                return false;
            }
            // worldCenterOfMass reflects the last physics sync, not the current animated hand.
            Vector3 origin = body.transform.TransformPoint(body.centerOfMass);
            Vector3 scale = transform.lossyScale;
            scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            float radius = Vector3.Scale(localThrowBounds.extents, scale).magnitude
                + Vector3.Distance(origin, transform.TransformPoint(localThrowBounds.center));
            velocity = Vector3.ClampMagnitude(velocity, body.maxLinearVelocity);
            launch = new ThrowLaunch(origin, velocity, body.useGravity ? Physics.gravity : Vector3.zero,
                body.linearDamping, radius);
            return true;
        }

        internal BoxCollider ThrowPreviewBox
        {
            get
            {
                if (!IsBulkyThrowable) return null;
                CachePhysics();
                return colliders.Length == 1 ? colliders[0] as BoxCollider : null;
            }
        }

        public bool TryGetCarryBounds(out Vector3 localCentre, out float worldRadius)
        {
            CachePhysics();
            localCentre = localThrowBounds.center;
            Vector3 scale = transform.lossyScale;
            scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            worldRadius = Vector3.Scale(localThrowBounds.extents, scale).magnitude;
            if (colliders.Length == 1 && colliders[0] is SphereCollider sphere)
            {
                localCentre = transform.InverseTransformPoint(sphere.transform.TransformPoint(sphere.center));
                Vector3 sphereScale = sphere.transform.lossyScale;
                worldRadius = sphere.radius * Mathf.Max(Mathf.Abs(sphereScale.x),
                    Mathf.Max(Mathf.Abs(sphereScale.y), Mathf.Abs(sphereScale.z)));
            }
            return worldRadius > 0f;
        }

        private void CacheOwnerCollisions(Transform socket)
        {
            ownerCollisions.Clear();
            ItemHands hands = socket.GetComponentInParent<ItemHands>();
            if (hands == null) return;
            Collider[] owners = hands.GetComponentsInChildren<Collider>(true);
            foreach (Collider mine in colliders)
            foreach (Collider other in owners)
            {
                if (mine == null || other == null || mine.isTrigger || other.isTrigger
                    || other.transform.IsChildOf(transform)) continue;
                ownerCollisions.Add(new OwnerCollision { Item = mine, Owner = other });
            }
        }

        private void IgnoreOwnerUntilSeparated()
        {
            for (int i = 0; i < ownerCollisions.Count; i++)
            {
                OwnerCollision pair = ownerCollisions[i];
                if (pair.Item == null || pair.Owner == null || !pair.Item.enabled || !pair.Owner.enabled
                    || Physics.GetIgnoreCollision(pair.Item, pair.Owner)) continue;
                Physics.IgnoreCollision(pair.Item, pair.Owner, true);
                pair.TemporarilyIgnored = true;
                hasIgnoredOwnerCollisions = true;
                ownerCollisions[i] = pair;
            }
        }

        private void FixedUpdate()
        {
            if (!hasIgnoredOwnerCollisions) return;
            hasIgnoredOwnerCollisions = false;
            for (int i = 0; i < ownerCollisions.Count; i++)
            {
                OwnerCollision pair = ownerCollisions[i];
                if (!pair.TemporarilyIgnored) continue;
                if (pair.Item != null && pair.Owner != null && pair.Item.enabled && pair.Owner.enabled
                    && pair.Item.bounds.Intersects(pair.Owner.bounds))
                {
                    hasIgnoredOwnerCollisions = true;
                    continue;
                }
                RestorePair(ref pair);
                ownerCollisions[i] = pair;
            }
        }

        private static void RestorePair(ref OwnerCollision pair)
        {
            if (pair.TemporarilyIgnored && pair.Item != null && pair.Owner != null)
                Physics.IgnoreCollision(pair.Item, pair.Owner, false);
            pair.TemporarilyIgnored = false;
        }

        private void RestoreOwnerCollisions()
        {
            hasIgnoredOwnerCollisions = false;
            for (int i = 0; i < ownerCollisions.Count; i++)
            {
                OwnerCollision pair = ownerCollisions[i];
                RestorePair(ref pair);
                ownerCollisions[i] = pair;
            }
        }

        private void OnDisable() => RestoreOwnerCollisions();
        private void OnDestroy() => RestoreOwnerCollisions();

        private void SetInteractionAimEnabled(bool enabled)
        {
            foreach (var volume in GetComponentsInChildren<DarkFantasy.Interaction.InteractionVolume>(true))
                volume.Shape.enabled = enabled;
        }

        private void SetCollidersEnabled(bool value)
        {
            if (colliders == null)
            {
                return;
            }

            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null) colliders[i].enabled = value && colliderEnabled[i];
            }
        }
    }
}
