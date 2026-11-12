using System.Collections.Generic;
using DarkFantasy.Stealth;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Plays the Watcher's motion-capture clips and puts the result on the visible skeleton.
    ///
    /// The clips run in one Animator Controller on a hidden copy of the skeleton (bones only). After the older
    /// procedural systems have written their pose in LateUpdate, this component blends the clip pose over it with
    /// <see cref="Weight"/>. The weight is 1 for every action that already has clips and 0 for the actions that do
    /// not, so those keep working as before until their clips arrive. The hidden copy exists because the procedural
    /// runtime removes the humanoid Avatar from the visible Animator while it owns the pose; clips cannot play there
    /// at the same time.
    ///
    /// This component never moves the character. The CharacterController does; the movement loops play in place and
    /// their playback rate follows the real ground speed, so the feet do not slide.
    /// </summary>
    [DefaultExecutionOrder(110), DisallowMultipleComponent]
    public sealed class WatcherClipAnimation : MonoBehaviour
    {
        public const string VelocityXParameter = "VelocityX";
        public const string VelocityZParameter = "VelocityZ";
        public const string MovingParameter = "Moving";
        public const string CycleRateParameter = "CycleRate";
        public const string IdleState = "Idle";
        public const string LocomotionState = "Locomotion";

        private static readonly int VelocityX = Animator.StringToHash(VelocityXParameter);
        private static readonly int VelocityZ = Animator.StringToHash(VelocityZParameter);
        private static readonly int Moving = Animator.StringToHash(MovingParameter);
        private static readonly int CycleRate = Animator.StringToHash(CycleRateParameter);
        private static readonly int Locomotion = Animator.StringToHash(LocomotionState);

        [SerializeField] private WatcherMotionSet motionSet;

        [Header("Layer weight")]
        [Tooltip("Master switch of the clip pose. 0 shows only the older procedural pose, which helps to find the source of a bad pose.")]
        [SerializeField, Range(0f, 1f)] private float masterWeight = 1f;
        [Tooltip("Seconds to fade the clip pose in when a clip-driven action starts.")]
        [SerializeField, Min(.01f)] private float fadeInSeconds = .2f;
        [Tooltip("Seconds to fade the clip pose out when an action without clips starts.")]
        [SerializeField, Min(.01f)] private float fadeOutSeconds = .15f;

        [Header("Movement")]
        [Tooltip("Ground speed in metres per second above which the body counts as moving.")]
        [SerializeField, Min(0f)] private float movingSpeed = .25f;
        [Tooltip("Seconds the blend parameters take to follow the real velocity.")]
        [SerializeField, Min(0f)] private float velocityDamping = .1f;
        [Tooltip("Lowest and highest playback rate used to match the feet to the ground speed.")]
        [SerializeField] private Vector2 cycleRateRange = new Vector2(.6f, 1.45f);
        [Tooltip("Largest angle in degrees between the movement direction and a recorded clip direction that the clips may cover.")]
        [SerializeField, Range(0f, 90f)] private float coveredAngle = 35f;
        [Tooltip("Body turn rate in degrees per second above which a standing body counts as turning in place.")]
        [SerializeField, Min(0f)] private float turnInPlaceRate = 25f;
        [Tooltip("Seconds the turn-in-place state is kept after the body stops turning.")]
        [SerializeField, Min(0f)] private float turnInPlaceHold = .35f;

        [Header("Ground contact")]
        [Tooltip("Layers that count as ground under the body.")]
        [SerializeField] private LayerMask groundMask = ~0;
        [Tooltip("Weight of the layer that holds a planted foot on its spot. 0 shows the plain clip pose.")]
        [SerializeField, Range(0f, 1f)] private float footPlantingWeight = 1f;

        [Header("Joint limits")]
        [Tooltip("Smallest angle in degrees between thigh and shin. A clip that folds the knee further is opened to this angle. 0 switches the limit off.")]
        [SerializeField, Range(0f, 90f)] private float minimumKneeAngle = 32f;

        private PlayerZombieMover mover;
        private WatcherUhpaLocomotion procedural;
        private ZombieRagdoll ragdoll;
        private StealthTarget stealth;
        private WatcherLegLoss legLoss;
        private Animator clipAnimator;
        private Transform clipRoot;
        private Transform[] clipBones, bodyBones;
        private int hipsIndex = -1;
        private float weight;
        private float turningUntil;
        private bool moving;
        private float cycleRate = 1f;
        private readonly List<AnimatorClipInfo> clipInfo = new List<AnimatorClipInfo>(16);
        private readonly RaycastHit[] groundHits = new RaycastHit[8];
        private WatcherFootPlanting footPlanting;
        private Transform[] kneeChain;
        private CharacterController controller;
        private Vector3 clipRootRest;
        private float groundOffset;
        private bool hasGroundOffset;
        private Vector3 lastPosition;
        private bool hasLastPosition;
        private const float TeleportDistance = 1.5f;

        /// <summary>Share of the clip pose on the visible skeleton this frame, 0 to 1.</summary>
        public float Weight => Smooth(weight) * masterWeight;
        /// <summary>Playback rate of the movement loop that matches the feet to the ground speed.</summary>
        public float CurrentCycleRate => cycleRate;
        public bool Ready => clipAnimator != null;
        public WatcherMotionSet MotionSet => motionSet;
        public Animator ClipAnimator => clipAnimator;
        public float MasterWeight { get => masterWeight; set => masterWeight = Mathf.Clamp01(value); }
        public float FootPlantingWeight { get => footPlantingWeight; set => footPlantingWeight = Mathf.Clamp01(value); }
        public WatcherFootPlanting FootPlanting => footPlanting;
        /// <summary>Height of the ground under the body relative to the player's origin, in metres. The
        /// CharacterController rests a few centimetres above the floor; the clip pose is lowered by this much.</summary>
        public float GroundOffset => groundOffset;

        public void Configure(WatcherMotionSet set) => motionSet = set;

        /// <summary>
        /// THE ownership rule: the clips own the pose only for a healthy body that stands or moves on the ground, in a
        /// direction the clips cover, while no action without clips is under way.
        /// </summary>
        public static bool ClipsOwnPose(bool grounded, bool physicsPose, bool crawling, bool traversing, bool legMissing,
            bool poseFading, bool directionCovered, bool turningInPlace)
            => grounded && !physicsPose && !crawling && !traversing && !legMissing && !poseFading && directionCovered
               && !turningInPlace;

        private void Start()
        {
            mover = GetComponent<PlayerZombieMover>();
            procedural = GetComponent<WatcherUhpaLocomotion>();
            ragdoll = GetComponent<ZombieRagdoll>();
            stealth = GetComponent<StealthTarget>();
            controller = GetComponent<CharacterController>();
            if (motionSet == null || motionSet.Controller == null || motionSet.Avatar == null || mover == null) return;
            BuildClipSkeleton();
        }

        // A bones-only copy of the model, in the same place under the player, with its own Animator.
        private void BuildClipSkeleton()
        {
            Animator model = null;
            foreach (var candidate in GetComponentsInChildren<Animator>())
                if (candidate.GetComponentInChildren<SkinnedMeshRenderer>() != null) { model = candidate; break; }
            if (model == null) return;
            var skeleton = new HashSet<Transform>();
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var bone in skin.bones)
                    for (var joint = bone; joint != null && joint != model.transform; joint = joint.parent)
                        skeleton.Add(joint);
            if (skeleton.Count == 0) return;

            var root = new GameObject("Watcher clip skeleton");
            clipRoot = root.transform;
            clipRoot.SetParent(model.transform.parent, false);
            clipRoot.SetLocalPositionAndRotation(model.transform.localPosition, model.transform.localRotation);
            clipRoot.localScale = model.transform.localScale;
            clipRootRest = clipRoot.localPosition;
            root.SetActive(false);
            var copies = new List<Transform>();
            var originals = new List<Transform>();
            Copy(model.transform, clipRoot, skeleton, originals, copies);
            clipAnimator = root.AddComponent<Animator>();
            clipAnimator.avatar = motionSet.Avatar;
            clipAnimator.runtimeAnimatorController = motionSet.Controller;
            clipAnimator.applyRootMotion = false;
            clipAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            root.SetActive(true);
            bodyBones = originals.ToArray();
            clipBones = copies.ToArray();
            var hips = clipAnimator.GetBoneTransform(HumanBodyBones.Hips);
            hipsIndex = hips != null ? copies.IndexOf(hips) : -1;
            if (hipsIndex < 0)
            {
                Debug.LogError("[DarkFantasy] The Watcher clip skeleton has no humanoid hips; clip animation is off.", this);
                Destroy(root);
                clipAnimator = null;
                return;
            }
            footPlanting = root.AddComponent<WatcherFootPlanting>();
            footPlanting.Initialize(clipAnimator);
            kneeChain = new[]
            {
                clipAnimator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), clipAnimator.GetBoneTransform(HumanBodyBones.LeftLowerLeg),
                clipAnimator.GetBoneTransform(HumanBodyBones.LeftFoot),
                clipAnimator.GetBoneTransform(HumanBodyBones.RightUpperLeg), clipAnimator.GetBoneTransform(HumanBodyBones.RightLowerLeg),
                clipAnimator.GetBoneTransform(HumanBodyBones.RightFoot)
            };
        }

        // The floor under the body. The CharacterController keeps a small gap above it, and a clip assumes the floor
        // is exactly at the root, so the clip skeleton is placed on the real floor.
        private void UpdateGround(float dt)
        {
            Vector3 origin = transform.position + Vector3.up * .6f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, 1.4f, groundMask, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                if (groundHits[i].collider.transform.IsChildOf(transform)) continue;
                if (groundHits[i].point.y > best) best = groundHits[i].point.y;
            }
            float target = float.IsNegativeInfinity(best) || !mover.IsGrounded
                ? -(controller != null ? controller.skinWidth : 0f)
                : Mathf.Clamp(best - transform.position.y, -.3f, .1f);
            groundOffset = hasGroundOffset ? Mathf.Lerp(groundOffset, target, 1f - Mathf.Exp(-dt / .05f)) : target;
            hasGroundOffset = true;
            clipRoot.localPosition = clipRootRest + Vector3.up * groundOffset;
            footPlanting.Weight = footPlantingWeight;
            footPlanting.BodyVelocity = mover.WorldVelocity;
            footPlanting.GroundHeight = transform.position.y + groundOffset;
        }

        private static void Copy(Transform source, Transform target, HashSet<Transform> skeleton, List<Transform> originals,
            List<Transform> copies)
        {
            for (int i = 0; i < source.childCount; i++)
            {
                var child = source.GetChild(i);
                if (!skeleton.Contains(child)) continue;
                var copy = new GameObject(child.name).transform;
                copy.SetParent(target, false);
                copy.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
                copy.localScale = child.localScale;
                originals.Add(child);
                copies.Add(copy);
                Copy(child, copy, skeleton, originals, copies);
            }
        }

        // After the mover (order 0) has moved the body, before the Animator evaluates this frame.
        private void Update()
        {
            if (clipAnimator == null) return;
            float dt = Time.deltaTime;
            // A teleport: the held feet belong to the old place.
            if (hasLastPosition && (transform.position - lastPosition).sqrMagnitude > TeleportDistance * TeleportDistance)
            {
                footPlanting.Release();
                hasGroundOffset = false;
            }
            lastPosition = transform.position;
            hasLastPosition = true;
            UpdateGround(dt);
            Vector3 local = transform.InverseTransformDirection(mover.WorldVelocity);
            var planar = new Vector2(local.x, local.z);
            float speed = planar.magnitude;
            // The body counts as moving only while the player asks for movement. Once the keys are released the pose
            // starts to settle into the stand while the body still brakes, so both end together. Hysteresis keeps the
            // state from flickering around the speed threshold.
            moving = mover.MoveInput.sqrMagnitude > 1e-4f && speed > (moving ? movingSpeed * .6f : movingSpeed);
            // Without an idle clip the stand state is empty (it would show the bind pose), so the Animator stays in
            // the movement loop while the clip pose fades out and the older system shows the stand.
            clipAnimator.SetBool(Moving, moving || motionSet.Idle == null);
            clipAnimator.SetFloat(VelocityX, planar.x, velocityDamping, dt);
            clipAnimator.SetFloat(VelocityZ, planar.y, velocityDamping, dt);
            cycleRate = Mathf.Lerp(cycleRate, MatchedCycleRate(speed), 1f - Mathf.Exp(-dt / .08f));
            clipAnimator.SetFloat(CycleRate, cycleRate);
        }

        // Rate that makes the blended loop cover the real ground speed. One blended loop lasts the weighted mean of
        // the clip lengths and covers the weighted mean of the clip strides.
        private float MatchedCycleRate(float speed)
        {
            if (speed < movingSpeed * .6f || clipAnimator.GetCurrentAnimatorStateInfo(0).shortNameHash != Locomotion) return 1f;
            clipInfo.Clear();
            clipAnimator.GetCurrentAnimatorClipInfo(0, clipInfo);
            Vector2 stride = Vector2.zero;
            float duration = 0f;
            for (int i = 0; i < clipInfo.Count; i++)
            {
                if (!motionSet.TryFind(clipInfo[i].clip, out var clip)) continue;
                stride += clip.Velocity * (clip.Length * clipInfo[i].weight);
                duration += clip.Length * clipInfo[i].weight;
            }
            if (duration < 1e-4f) return 1f;
            float natural = stride.magnitude / duration;
            if (natural < 1e-3f) return 1f;
            return Mathf.Clamp(speed / natural, cycleRateRange.x, cycleRateRange.y);
        }

        // After the procedural pose (WatcherUhpaLocomotion 50, ProceduralRig 100), before the head, item and camera
        // layers (120 and later), which keep working on top of whichever pose is under them.
        private void LateUpdate()
        {
            if (clipAnimator == null) return;
            float dt = Time.deltaTime;
            bool owns = masterWeight > 0f && OwnsPoseNow();
            weight = Mathf.MoveTowards(weight, owns ? 1f : 0f, dt / (owns ? fadeInSeconds : fadeOutSeconds));
            float w = Weight;
            if (w <= 0f) return;
            if (minimumKneeAngle > 0f)
            {
                LimitKnee(kneeChain[0], kneeChain[1], kneeChain[2], minimumKneeAngle);
                LimitKnee(kneeChain[3], kneeChain[4], kneeChain[5], minimumKneeAngle);
            }
            // The clip skeleton stands on the real floor; the visible model does not move, so its hips get the same drop.
            var hips = bodyBones[hipsIndex];
            Vector3 hipsPosition = clipBones[hipsIndex].localPosition
                                   + hips.parent.InverseTransformVector(Vector3.up * groundOffset);
            if (w >= 1f)
            {
                for (int i = 0; i < bodyBones.Length; i++) bodyBones[i].localRotation = clipBones[i].localRotation;
                hips.localPosition = hipsPosition;
                return;
            }
            for (int i = 0; i < bodyBones.Length; i++)
                bodyBones[i].localRotation = Quaternion.Slerp(bodyBones[i].localRotation, clipBones[i].localRotation, w);
            hips.localPosition = Vector3.Lerp(hips.localPosition, hipsPosition, w);
        }

        /// <summary>
        /// Opens a knee that a clip folds past what a knee can do. <paramref name="minimumAngle"/> is the smallest
        /// allowed angle in degrees between thigh and shin. Only the shin turns, about the knee's own bending axis.
        /// </summary>
        public static void LimitKnee(Transform thigh, Transform shin, Transform foot, float minimumAngle)
        {
            Vector3 toHip = thigh.position - shin.position, toFoot = foot.position - shin.position;
            float angle = Vector3.Angle(toHip, toFoot);
            if (angle >= minimumAngle || angle < 1e-3f) return;
            Vector3 axis = Vector3.Cross(toHip, toFoot);
            if (axis.sqrMagnitude < 1e-10f) return;
            shin.rotation = Quaternion.AngleAxis(minimumAngle - angle, axis.normalized) * shin.rotation;
        }

        private bool OwnsPoseNow()
        {
            if (!mover.enabled || mover.ExternalMotion) return false;
            if (legLoss == null) legLoss = GetComponent<WatcherLegLoss>();
            bool physicsPose = ragdoll != null && (ragdoll.Dead || ragdoll.KnockedDown || ragdoll.Rising);
            bool crawling = (stealth != null && (stealth.SneakRequested || stealth.CrawlIntent))
                            || (procedural != null && procedural.CrawlWeight > 0f);
            bool traversing = mover.JumpPending
                              || (procedural != null && procedural.Traversal != null
                                  && procedural.Traversal.Current != WatcherTraversal.Stage.None);
            bool fading = procedural != null && procedural.PoseFading;
            Vector3 local = transform.InverseTransformDirection(mover.WorldVelocity);
            var planar = new Vector2(local.x, local.z);
            // Standing is covered only by an idle clip of the Watcher's own; moving, by a clip for that direction.
            // A direction between two clips, such as a diagonal, is covered by their blend.
            bool covered = moving
                ? motionSet.AngleToNearestClip(planar) <= coveredAngle || motionSet.Brackets(planar)
                : motionSet.Idle != null;
            // The controller has no turn-in-place states yet (their clips are not in the project), so a standing turn
            // stays with the procedural turn steps.
            if (!moving && Mathf.Abs(mover.YawRate) * Mathf.Rad2Deg > turnInPlaceRate)
                turningUntil = Time.time + turnInPlaceHold;
            bool turning = !moving && Time.time < turningUntil;
            return ClipsOwnPose(mover.IsGrounded, physicsPose, crawling, traversing,
                legLoss != null && legLoss.AnyMissing, fading, covered, turning);
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private void OnDestroy()
        {
            if (clipRoot != null) Destroy(clipRoot.gameObject);
        }
    }
}
