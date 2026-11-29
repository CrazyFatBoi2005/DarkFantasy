using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// First-person camera riding the player character's own head.
    ///
    /// Position comes from the Head bone the ProceduralRig and the springs animate, so the
    /// pelvis bob, the sway, the landing squat and the head-nod pump all reach the eye — that
    /// IS being inside the body. But raw bone motion at the eye is motion sickness with extra
    /// steps, so two dials sit between the bone and the lens:
    ///
    /// <c>headMotion</c> — how much of the bone's travel the camera takes, 0 (parked at a fixed
    /// eye height on the capsule, the classic floating FP camera) to 1 (bolted to the skull).
    /// The blend REFERENCE is the same fixed eye point, so turning the dial never moves the
    /// average eye height, only the amplitude around it.
    ///
    /// <c>positionSmoothTime</c> — a low-pass on what survives the blend, because the pose
    /// clock's 12 fps steps live in the bone and the eye must never step with them: the feet
    /// stepping is the look, the WORLD stepping is a headache.
    ///
    /// Rotation is deliberately clean: body yaw times look pitch, nothing from the skeleton.
    /// A rotating eye is an order of magnitude more nauseating than a translating one, so the
    /// skeleton's pitch/roll stay on the body where the player SEES them (hands, shadow) and
    /// off the horizon. If a later test wants horizon lean, it gets its own dial; it does not
    /// get smuggled in through this one.
    ///
    /// Runs at execution order 150 — STRICTLY after ProceduralRig, which is itself at 100, not
    /// at the default 0. Equal order values leave Unity's relative order unspecified per
    /// session and per build, so "the same number" is a coin flip, not an ordering: sampling
    /// the head before the rig writes it reads yesterday's pose one frame late, a one-frame
    /// rubber-band on every landing that would come and go between machines. CameraProbe sits
    /// at 200, after this.
    /// </summary>
    [DefaultExecutionOrder(150)]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "DarkFantasy.Locomotion", sourceAssembly: "Assembly-CSharp", sourceClassName: "PlayerHeadCamera")]
    public class PlayerHeadCamera : MonoBehaviour
    {
        [Header("Wiring")]
        [Tooltip("The possessed body's mover — pitch and the root transform come from it.")]
        [SerializeField] private PlayerBodyMover mover;
        [SerializeField] private Animator rigAnimator;

        [Header("Eye")]
        [Tooltip("How much of the head bone's VERTICAL motion reaches the eye — the walk bob, the landing squat. 0 a fixed eye height, 1 bolted to the skull. Horizontal is not dialled: fore-aft and lateral excursion always follow the bone in full, because at a sprint the whole body leans and a lens that follows only part of the lean is overtaken by the player's own face — the twelfth play test's 'при шифте голову видно'.")]
        [Range(0f, 1f)]
        [SerializeField] private float headMotion = 0.6f;

        [Tooltip("Low-pass on the eye position, seconds. Soaks the pose clock's 12 fps steps out of what the bone passes through the blend.")]
        [SerializeField] private float positionSmoothTime = 0.06f;

        [Tooltip("Where the eye line sits, as a fraction of the rig's own Height. 0.85 puts it mid-face on this big-headed rig. Derived off the body, not typed in metres: the Head BONE is at the skull's BASE — 64% of height on this rig — and mounting the eye there reads as a creature a head shorter than it is.")]
        [Range(0.5f, 1f)]
        [SerializeField] private float eyeHeightFactor = 0.85f;

        [Tooltip("How far the lens sits FORWARD of the head bone's axis, as a fraction of the measured HeadSize. The head is NOT hidden — every player sees every character whole, own shadow included — so the lens has to live at the face's surface, outside the skull. Play-tested on this rig: 0.55 still catches the brow and nose at hard down-pitch; 0.7 (0.48 m) is clean at straight, 75 down and 70 up. Too large and the eye floats visibly ahead of the silhouette other players see.")]
        [Range(0.3f, 0.9f)]
        [SerializeField] private float eyeForwardFactor = 0.7f;

        [Tooltip("Artist trim on top of the derived eye point, metres in the body's frame: x right, y up, z forward.")]
        [SerializeField] private Vector3 eyeOffset = Vector3.zero;

        [Tooltip("Cap on how far the forward boom tilts with the look, degrees. The camera's rotation always pitches to the full limit — this only stops the eye POINT from diving with it: past ~30 the lever's end drops below the chin into the torso, which no cast can catch because it happens inside the player's own capsule.")]
        [Range(0f, 60f)]
        [SerializeField] private float boomPitchDegrees = 25f;

        [Tooltip("What the lens refuses to enter. The eye point rides ahead of the face, outside this body's own capsule, so pressed face-to-face with another player — whose capsule now covers their skull — or nose-first into a wall, the lens would clip inside them. A spherecast from the skull axis pulls it back to the obstruction instead. Own capsule is skipped automatically: the cast starts inside it.")]
        [SerializeField] private LayerMask obstructionMask = ~0;

        [Header("Watcher stair smoothing")]
        [Tooltip("World-space vertical response on grounded steps. Does not delay horizontal movement or jump displacement.")]
        [SerializeField, Range(.05f,.4f)] private float groundedHeightResponse = .18f;
        private WatcherUhpaLocomotion watcher;
        private GroundedCameraHeight groundHeight;
        [Header("Separate skull")]
        [SerializeField, Range(0f, 1f), Tooltip("Eye line within the actual detached skull mesh, from bottom to top.")]
        private float skullEyeLine = .6f;
        [SerializeField, Min(0f), Tooltip("Distance beyond the detached skull's face, in body-local metres.")]
        private float skullFaceClearance = .04f;

        [Header("Body")]
        [Tooltip("Emergency-only: shrink the head bone out of the lens. OFF by design — one body, seen whole by everyone, own shadow included. Turn on only if a model change buries the lens and the forward factor cannot reach the face surface.")]
        [SerializeField] private bool hideHead;

        private Transform head;
        private ProceduralRig postureRig;
        private CharacterController capsule;
        private DarkFantasy.Stealth.CrawlCapsule posture;
        private Camera lens;
        private readonly CameraWallClamp wallClamp = new CameraWallClamp();
        private Vector3 smoothedLocalEye;
        private Vector3 eyeVelocity;
        private float restEyeHeight;
        private float headBoneRestHeight;
        private float eyeForward = 0.35f;
        private Vector3 eyeOrigin;
        private bool seeded;
        private Vector3 headRestScale = Vector3.one;

        private void Awake()
        {
            if (mover == null)
            {
                mover = GetComponentInParent<PlayerBodyMover>();
            }

            if (mover != null) { postureRig = mover.GetComponent<ProceduralRig>(); capsule = mover.GetComponent<CharacterController>(); }
            watcher = mover != null ? mover.GetComponent<WatcherUhpaLocomotion>() : null;
            lens = GetComponent<Camera>();

            if (rigAnimator == null && mover != null)
            {
                rigAnimator = mover.GetComponentInChildren<Animator>();
            }

            if (rigAnimator != null)
            {
                head = DarkFantasy.Locomotion.CharacterBones.Resolve(rigAnimator, HumanBodyBones.Head);
            }

            if (head != null)
            {
                headRestScale = head.localScale;

                // Both measured in the bind pose, the only frame they can be. The bone height is
                // where the head bone RESTS; the eye line is derived off the whole body, because
                // on this rig the Head bone sits at the skull's BASE — 1.16 m on a 1.81 m body —
                // and an eye mounted there is a neck-height camera: the tenth play test's "игрок
                // слишком низкий". The difference between the two rides the blend, so bone
                // motion still animates the eye; the LINE it animates around is the derived one.
                headBoneRestHeight = mover != null
                    ? head.position.y - mover.transform.position.y
                    : head.localPosition.y;

                RigMetrics metrics = mover != null ? mover.Metrics : default;
                restEyeHeight = metrics.IsValid
                    ? metrics.Height * Mathf.Clamp(eyeHeightFactor, 0.5f, 1f)
                    : headBoneRestHeight;

                // The face surface, derived like the height: the skull is HeadSize tall and about
                // as deep, so a fraction of it along the body's forward lands the lens just proud
                // of the face — outside the visible head that everyone, including this player's
                // own shadow, keeps.
                eyeForward = metrics.IsValid
                    ? metrics.HeadSize * Mathf.Clamp(eyeForwardFactor, 0.3f, 0.9f)
                    : 0.35f;

                // A split skull is absent from the torso skin: its HeadSize can be negative.
                var floatingSkull = rigAnimator.GetComponent<WatcherFloatingSkull>();
                var skull = floatingSkull != null ? floatingSkull.SkullRenderer : null;
                if (mover != null && skull != null && skull.localBounds.extents.sqrMagnitude > 0f)
                {
                    var localSkull = BoundsInBody(skull, mover.transform);
                    var eye = ResolveSkullEye(localSkull, skullEyeLine, skullFaceClearance);
                    restEyeHeight = eye.y;
                    eyeOrigin = new Vector3(eye.x, 0f, localSkull.center.z);
                    eyeForward = eye.z - localSkull.center.z;
                }
            }
        }

        public static Vector3 ResolveSkullEye(Bounds skull, float eyeLine, float clearance)
            => new Vector3(skull.center.x, Mathf.Lerp(skull.min.y, skull.max.y, Mathf.Clamp01(eyeLine)),
                skull.max.z + Mathf.Max(0f, clearance));

        private static Bounds BoundsInBody(Renderer renderer, Transform body)
        {
            var local = renderer.localBounds;
            var result = new Bounds(body.InverseTransformPoint(renderer.transform.TransformPoint(local.center)), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = local.center + Vector3.Scale(local.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                result.Encapsulate(body.InverseTransformPoint(renderer.transform.TransformPoint(corner)));
            }
            return result;
        }
        private void OnEnable()
        {
            // Re-seed on every enable: after an un-possess/re-possess round trip the stored
            // offset describes a pose from minutes ago, and easing out of it is the camera
            // swimming to its mount on the first frames back.
            seeded = false;
            groundHeight = default;
            eyeVelocity = Vector3.zero;
        }

        private void OnDisable()
        {
            if (head != null)
            {
                head.localScale = headRestScale;
            }
        }

        private void LateUpdate()
        {
            if (mover == null || head == null)
            {
                return;
            }

            if (!mover.isActiveAndEnabled)
            {
                // Un-possessed. Writing anything here would fight whatever controller took the
                // camera back, with a pitch frozen at its last possessed value — the mouse
                // reading as dead. Hand the head back too; disabling this component does the
                // same via OnDisable, but nothing enforces the two being disabled together.
                if (head.localScale.x < 0.9f)
                {
                    head.localScale = headRestScale;
                }

                return;
            }

            Transform body = mover.transform;

            if (hideHead)
            {
                // Every frame, not once: the Animator or a future clip may write scale back,
                // and a one-frame skull in the lens is exactly the artefact this exists to stop.
                head.localScale = Vector3.one * 0.0001f;
            }
            else if (head.localScale.x < 0.9f)
            {
                head.localScale = headRestScale;
            }

            // Blended and SMOOTHED in the body's own frame, then carried by the capsule raw.
            // The low-pass exists to soak the pose clock's 12 fps steps, and those live in the
            // bone's offset FROM the body — the capsule's own translation must pass through
            // untouched, or the eye trails every motion by v * smoothTime: ~0.3 m below the
            // eye line in the first tenth of a jump at this rig's 5.5 m/s take-off, and a
            // wandering lag on plain walking. In-place, headMotion 0 is now exactly the fixed
            // eye it promises: the local target is a constant, the filter has nothing to chew.
            // Both ends of the blend sit on the derived eye POINT — the eye line up, the face
            // surface forward; the bone end adds the bone's live excursion from its own rest. So
            // headMotion changes how much the walk breathes in the lens, never how tall the
            // character feels and never whether the skull is in frame.
            //
            // The face offset PITCHES WITH THE LOOK, like an eye socket on a skull: pitched down,
            // a body-forward offset would sweep the near plane back through the chin and fill the
            // frame with skull interior — rotated with the pitch, the lens arcs down OVER the
            // chin and stays proud of the face at every angle the pitch limit allows.
            // The face offset turns with the WHOLE gaze — yaw then pitch — like an eye socket on
            // a skull that both nods and scans: the head can lead the body by LookYaw now, and a
            // lens that stayed on the body's axis would hang beside the turned face.
            //
            // But the boom takes only a CLAMPED share of the pitch. Rotated by the full ±75 the
            // 0.48 m lever dives half a metre — the lens lands at chest height a hand-width in
            // front of the spine, inside the player's own torso, and the spherecast cannot save
            // it (a cast that starts inside the own capsule ignores it). Frozen at ±25 the lever
            // keeps most of its length forward — proud of the chest, outside the shoulder at any
            // legal yaw — while the camera's ROTATION keeps pitching to the real limit, so
            // looking straight down still looks straight down.
            Vector3 trim = GazeTrim();
            Vector3 localOffset = trim + Vector3.up * restEyeHeight;
            Vector3 boneLocal = body.InverseTransformPoint(head.position)
                                + trim
                                + Vector3.up * (restEyeHeight - headBoneRestHeight);

            // Locomotion must not drag the viewpoint behind the animated shoulders.
            // Keep the eye on the body frame; only posture height is animated.
            float crawl = watcher != null && watcher.UhpaOwnsPose ? watcher.CrawlWeight
                : postureRig != null ? postureRig.CrawlWeight : 0f;
            float crouch = watcher != null && watcher.UhpaOwnsPose ? watcher.CrouchWeight
                : postureRig != null ? postureRig.CrouchWeight : 0f;
            Vector3 target = localOffset;
            if (posture == null && mover != null) posture = mover.GetComponent<DarkFantasy.Stealth.CrawlCapsule>();
            // Use the fixed low heights during both directions of the blend: the collider changes immediately.
            float crawlEye = posture != null ? posture.TopFor(DarkFantasy.Stealth.LowPosture.Crawl) - .12f : boneLocal.y;
            float crouchEye = posture != null ? posture.TopFor(DarkFantasy.Stealth.LowPosture.Crouch) - .12f : boneLocal.y;
            float eye = Mathf.Lerp(Mathf.Lerp(restEyeHeight, crouchEye, crouch), crawlEye, crawl);
            target.y = postureRig?.SeatedHipHeight != null ? boneLocal.y : eye + trim.y;
            if (watcher != null && watcher.UhpaOwnsPose && crawl > 0f)
            {
                // The UHPA crawl carries the head about half a metre ahead of the capsule axis. Height stays on the
                // capsule (never above the low roof), but the eye follows the head bone across the floor plane,
                // faded in and out with the same blend as the pose.
                Vector3 headLocal = body.InverseTransformPoint(head.position);
                target.x = Mathf.Lerp(target.x, headLocal.x + trim.x, crawl);
                target.z = Mathf.Lerp(target.z, headLocal.z + trim.z, crawl);
            }
            if (!seeded)
            {
                smoothedLocalEye = target;
                seeded = true;
            }
            // No horizontal inertia, including when turning the gaze.
            smoothedLocalEye.x = target.x;
            smoothedLocalEye.z = target.z;
            smoothedLocalEye.y = Mathf.SmoothDamp(smoothedLocalEye.y, target.y,
                ref eyeVelocity.y, .08f, Mathf.Infinity, Time.deltaTime);

            // The skull can lean outside the physical body. Sweep from its protected capsule instead.
            // Clamp after smoothing: a wall is an immediate limit, never an eased camera target.
            Vector3 eyeWorld = body.TransformPoint(smoothedLocalEye);
            if (watcher != null)
                eyeWorld.y = groundHeight.Step(eyeWorld.y, body.position, mover.IsGrounded,
                    groundedHeightResponse, Time.deltaTime, watcher.AppliedSupportHeight);
            Vector3 anchor = CameraWallClamp.BodyAnchor(body, capsule, eyeWorld);
            eyeWorld = wallClamp.Resolve(body, anchor, eyeWorld, CameraWallClamp.NearPlaneRadius(lens), obstructionMask);
            Quaternion eyeRotation = LookRotation(body);
            if (handoverRemaining > 0f)
            {
                // Coming back from a ragdoll the lens hangs where the skull left it: ease onto the living eye.
                handoverRemaining = Mathf.Max(0f, handoverRemaining - Time.deltaTime);
                float t = handoverSeconds > 0f ? 1f - handoverRemaining / handoverSeconds : 1f;
                t = t * t * (3f - 2f * t);
                eyeWorld = Vector3.Lerp(handoverPosition, eyeWorld, t);
                eyeRotation = Quaternion.Slerp(handoverRotation, eyeRotation, t);
            }
            transform.position = eyeWorld;
            if (mover.TryGetComponent<PlayerRagdoll>(out var fall))
                eyeRotation *= fall.FallCameraShake();
            transform.rotation = eyeRotation;
        }

        private Vector3 handoverPosition;
        private Quaternion handoverRotation;
        private float handoverRemaining, handoverSeconds;
        /// <summary>Start from this world pose and ease onto the eye over the given time (ragdoll hand-over).</summary>
        public void BeginHandoverBlend(Vector3 position, Quaternion rotation, float seconds)
        {
            handoverPosition = position; handoverRotation = rotation;
            handoverSeconds = handoverRemaining = Mathf.Max(0f, seconds);
        }

        /// <summary>The face offset for the current gaze — the boom the eye rides, in the
        /// body's frame. See the comment at its use in LateUpdate for the pitch clamp.</summary>
        private Vector3 GazeTrim()
        {
            float boomPitch = Mathf.Clamp(mover.LookPitch, -boomPitchDegrees, boomPitchDegrees);
            return eyeOffset + eyeOrigin
                   + Quaternion.AngleAxis(mover.LookYaw, Vector3.up)
                     * Quaternion.AngleAxis(boomPitch, Vector3.right)
                     * (Vector3.forward * eyeForward);
        }

        private Quaternion LookRotation(Transform body)
        {
            return Quaternion.AngleAxis(body.eulerAngles.y + mover.LookYaw, Vector3.up)
                   * Quaternion.AngleAxis(mover.LookPitch, Vector3.right);
        }

        /// <summary>
        /// Where the eye will sit and look once the body is upright — the stand-up blend's
        /// destination. The rise animation carries the DISABLED camera toward exactly this pose,
        /// so the frame this component re-enables (OnEnable reseeds, the first LateUpdate
        /// snaps the filter to its target) the lens is already there and the handover is
        /// seamless. Uses the same trim and rotation the live camera computes, so the two can
        /// never drift apart.
        /// </summary>
        public bool TryGetStandingEyePose(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = default;
            if (mover == null)
            {
                return false;
            }

            Transform body = mover.transform;
            position = body.TransformPoint(GazeTrim() + Vector3.up * restEyeHeight);
            rotation = LookRotation(body);
            return true;
        }
    }

    // Filter only grounded world height: local-only damping inherits every capsule stair snap.
    public struct GroundedCameraHeight
    {
        private bool seeded, wasGrounded;
        private float height, velocity;
        private Vector3 previousRoot;
        public float Step(float target, Vector3 root, bool grounded, float response, float dt, float supportHeight = 0f)
        {
            if (!seeded || (root-previousRoot).sqrMagnitude>1f)
            {
                seeded=true;height=target;velocity=0;
            }
            else if (dt>0)
            {
                // Carry airborne root displacement immediately; ease only the remaining eye offset.
                height += grounded ? supportHeight : root.y - previousRoot.y;
                if (grounded!=wasGrounded) velocity=0;
                height=Mathf.SmoothDamp(height,target,ref velocity,grounded?response:.08f,Mathf.Infinity,dt);
            }
            previousRoot=root;wasGrounded=grounded;
            return height;
        }
    }

}
