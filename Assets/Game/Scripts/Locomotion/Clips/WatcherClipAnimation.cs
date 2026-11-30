using System.Collections.Generic;
using DarkFantasy.Items;
using DarkFantasy.Stealth;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Plays the Watcher's motion-capture clips and puts the result on the visible skeleton.
    ///
    /// The clips run in one Animator Controller on a hidden copy of the skeleton (bones only). After the older
    /// procedural systems have written their pose in LateUpdate, this component blends the clip pose over it with
    /// <see cref="Weight"/>. The weight is 1 for every action that has clips (stand, movement in every direction,
    /// turn in place, jump, fall, landing) and 0 for the actions that do not (crawl, ledge climb, vault, leg loss,
    /// ragdoll), so those keep working as before until their clips arrive. The hidden copy exists because the
    /// procedural runtime removes the humanoid Avatar from the visible Animator while it owns the pose; clips cannot
    /// play there at the same time.
    ///
    /// The Animator Controller has states and no transitions. This component chooses the state from what the body
    /// really does and cross-fades to it, so the rules of every action are in one place.
    ///
    /// This component never moves the character. The CharacterController does. Movement loops play in place and
    /// their playback rate follows the real ground speed. A jump clip is placed on the real flight: its take-off,
    /// its highest point and its landing happen when the body's do.
    ///
    /// Three thin layers work on top of the clips, each with its own weight that can be set to 0:
    /// foot planting (<see cref="WatcherFootPlanting"/>), the knee limit, and chest facing, which keeps the chest
    /// toward the view while the hips turn into a sideways run or wait for a turn in place.
    /// </summary>
    [DefaultExecutionOrder(110), DisallowMultipleComponent]
    public sealed class WatcherClipAnimation : MonoBehaviour
    {
        public const string VelocityXParameter = "VelocityX";
        public const string VelocityZParameter = "VelocityZ";
        public const string CycleRateParameter = "CycleRate";
        /// <summary>Each one-shot state has its own clock parameter, named with this prefix and the state name. A state
        /// that fades out keeps its last value, so its pose holds still while the next state fades in.</summary>
        public const string ActionTimePrefix = "Time";
        public const string IdleState = "Idle";
        public const string LocomotionState = "Locomotion";
        public const string TurnLeftState = "TurnLeft";
        public const string TurnRightState = "TurnRight";
        public const string JumpStandingState = "JumpStanding";
        public const string JumpRunningState = "JumpRunning";
        public const string FallState = "Fall";
        public const string LandState = "Land";
        public const string LandHardState = "LandHard";

        /// <summary>What the clips show now.</summary>
        public enum Action : byte { Stand, Move, Turn, JumpStart, JumpFlight, Fall, Land }

        private static readonly int VelocityX = Animator.StringToHash(VelocityXParameter);
        private static readonly int VelocityZ = Animator.StringToHash(VelocityZParameter);
        private static readonly int CycleRate = Animator.StringToHash(CycleRateParameter);
        private static readonly int Idle = Animator.StringToHash(IdleState);
        private static readonly int Locomotion = Animator.StringToHash(LocomotionState);
        public const string LandRunningState = "LandRunning";
        private static readonly int FallHash = Animator.StringToHash(FallState);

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
        [Tooltip("Depth in metres of the short dip of the body when it lands at a run and keeps running. A thin layer over the run clips; 0 switches it off.")]
        [SerializeField, Range(0f, .2f)] private float landingDip = .12f;
        [Tooltip("Playback rate above which a blend of clips reaches toward faster clips instead of playing faster.")]
        [SerializeField, Range(1f, 1.5f)] private float calmCycleRate = 1.1f;
        [Tooltip("Largest factor by which the blend point may reach beyond the real velocity.")]
        [SerializeField, Range(1f, 2f)] private float maximumBlendReach = 1.6f;
        [Tooltip("Largest angle in degrees between the movement direction and a recorded clip direction that the clips may cover.")]
        [SerializeField, Range(0f, 90f)] private float coveredAngle = 35f;
        [Tooltip("Seconds of the blend between the stand and the movement loop.")]
        [SerializeField, Min(0f)] private float startStopBlend = .2f;

        [Header("Turn in place")]
        [Tooltip("Angle in degrees the view may turn away from the feet before the body steps round.")]
        [SerializeField, Range(10f, 120f)] private float turnStartAngle = 55f;
        [Tooltip("A smaller angle than the one above also starts a turn after the view has rested this many seconds.")]
        [SerializeField, Min(0f)] private float turnSettleSeconds = .7f;
        [Tooltip("Smallest angle in degrees that is worth a settling turn.")]
        [SerializeField, Range(0f, 60f)] private float turnSettleAngle = 25f;
        [Tooltip("Playback rate of the turn clip.")]
        [SerializeField, Range(.5f, 3f)] private float turnRate = 1.15f;
        [Tooltip("Largest angle in degrees the feet may stay behind the view. Past it the body is dragged round.")]
        [SerializeField, Range(30f, 150f)] private float maximumTurnLag = 95f;

        [Header("Jump and fall")]
        [Tooltip("Seconds without ground before a walk off an edge becomes a fall.")]
        [SerializeField, Min(0f)] private float fallDelay = .14f;
        [Tooltip("Ground speed in metres per second above which the running jump clip is used.")]
        [SerializeField, Min(0f)] private float runningJumpSpeed = 2f;
        [Tooltip("Downward speed in metres per second at touch-down below which a body that keeps moving does not play a landing: a step down, stairs at a run.")]
        [SerializeField, Min(0f)] private float softLandingSpeed = 5f;
        [Tooltip("Downward speed in metres per second at touch-down above which the hard landing clip is used.")]
        [SerializeField, Min(0f)] private float hardLandingSpeed = 9f;
        [Tooltip("Playback rate of the part of a jump or landing clip that follows the touch-down.")]
        [SerializeField, Range(.5f, 3f)] private float landingRate = 1.25f;

        [Tooltip("Peak arm sweep in degrees during a fast fall; a hand carrying an item preserves its grip.")]
        [SerializeField, Min(0f)] private float fastFallArmSweep = 36f;
        [Tooltip("Peak leg kick in degrees during a fast fall.")]
        [SerializeField, Min(0f)] private float fastFallLegKick = 34f;

        [Header("Ground contact")]
        [Tooltip("Layers that count as ground under the body.")]
        [SerializeField] private LayerMask groundMask = ~0;
        [Tooltip("Weight of the layer that holds a planted foot on its spot. 0 shows the plain clip pose.")]
        [SerializeField, Range(0f, 1f)] private float footPlantingWeight = 1f;

        [Header("Chest facing")]
        [Tooltip("Weight of the layer that keeps the chest toward the view while the hips are turned. 0 shows the plain clip pose.")]
        [SerializeField, Range(0f, 1f)] private float chestFacingWeight = 1f;
        [Tooltip("Largest twist in degrees between hips and chest that the layer may add.")]
        [SerializeField, Range(0f, 90f)] private float maximumSpineTwist = 60f;

        [Header("Character")]
        [Tooltip("Weight of the layer that gives the clips the Watcher's own carriage: lean, rounded back, bent arms. 0 shows the plain clip pose.")]
        [SerializeField, Range(0f, 1f)] private float characterWeight = 1f;
        [Tooltip("Rounding of the upper back in degrees. The head is turned back up by the same amount, so the view stays level.")]
        [SerializeField, Range(0f, 20f)] private float hunch = 8f;
        [Tooltip("Degrees the arms are held away from the ribs.")]
        [SerializeField, Range(0f, 15f)] private float armSpread = 4f;
        [Tooltip("Share of the profile's lean that is used while the body stands. Moving uses all of it.")]
        [SerializeField, Range(0f, 1f)] private float standingLean = .45f;

        [Header("Joint limits")]
        [Tooltip("Smallest angle in degrees between thigh and shin. A clip that folds the knee further is opened to this angle. 0 switches the limit off.")]
        [SerializeField, Range(0f, 90f)] private float minimumKneeAngle = 32f;

        private PlayerBodyMover mover;
        // Where the body's motion is read from: the mover for the local player. The body of another player in the
        // network is moved by the network and its mover is off; its motion comes from the source that measures it.
        private ILocomotionSource source, measured;
        private bool remote;
        private float nextSourceSearch;
        private bool JumpAsked => !remote && mover.JumpPending;
        // A remote body sends no keys: it moves when it moves.
        private bool MoveAsked => remote || mover.MoveInput.sqrMagnitude > 1e-4f;

        private bool FindSource()
        {
            if (mover.enabled) { source = mover; remote = false; return true; }
            if (measured == null && Time.unscaledTime >= nextSourceSearch)
            {
                nextSourceSearch = Time.unscaledTime + 1f;
                foreach (var candidate in GetComponents<ILocomotionSource>())
                    if (!ReferenceEquals(candidate, mover)) { measured = candidate; break; }
            }
            if (measured is Behaviour behaviour && behaviour != null && behaviour.enabled) { source = measured; remote = true; return true; }
            source = mover;
            remote = false;
            return false;
        }
        private WatcherUhpaLocomotion procedural;
        private ProceduralRig postureRig;
        private PlayerRagdoll ragdoll;
        private ItemHands hands;
        private Transform[] visibleKneeChain;
        private float fastFallWeight, fastFallPhase;
        private StealthTarget stealth;
        private WatcherLegLoss legLoss;
        private Animator clipAnimator;
        private Transform clipRoot;
        private Transform[] clipBones, bodyBones;
        private Vector3[] standingPositions;
        private Quaternion[] standingRotations;
        private bool standingPresentationReady;
        private int hipsIndex = -1;
        private int[] spineIndices;
        private Transform[] characterBones;
        private float characterPace;
        private float weight;
        private bool moving;
        private float cycleRate = 1f;
        private float blendReach = 1f;
        private float dipDepth, dipSeconds = 10f;
        // Seconds before the ground at which a fall at a run starts to blend into the run loop.
        private const float runReachSeconds = .16f;
        private readonly List<AnimatorClipInfo> clipInfo = new List<AnimatorClipInfo>(16);
        private readonly RaycastHit[] groundHits = new RaycastHit[8];
        private WatcherFootPlanting footPlanting;
        private Transform[] kneeChain;
        private CharacterController controller;
        private Vector3 clipRootRestPosition;
        private Quaternion clipRootRestRotation;
        private float groundOffset;
        private bool hasGroundOffset;
        private Vector3 lastPosition;
        private bool hasLastPosition;
        private const float TeleportDistance = 1.5f;

        // The action the clips show, and the clock of the one-shot clip that plays it.
        private Action action;
        private int stateHash;
        private WatcherMotionSet.ActionClip clip;
        private bool hasClip;
        private int timeHash;
        private float actionTime;       // 0..1 on the one-shot clip
        private float actionSeconds;    // seconds since the action began
        private float airSeconds;       // seconds without ground
        private float takeoffSpeed;     // upward speed at take-off, metres per second
        private float anticipationStart;
        // How far the clip skeleton is lowered because the clip rises on its own. During a cross-fade the value moves
        // from the old state's to the new state's together with the pose.
        private float lift, liftTarget, liftFrom, liftBlendSeconds, liftBlendElapsed;
        private float impactSpeed;
        private bool landed;
        // Turn in place: how far the feet are turned away from the view, in degrees, positive to the right.
        private float bodyYaw;
        private float lastRootYaw;
        private bool hasRootYaw;
        private float restSeconds;
        private float turnProgress;
        private float chestYaw;         // mean chest turn of the clips that play, smoothed

        /// <summary>Share of the clip pose on the visible skeleton this frame, 0 to 1.</summary>
        public float Weight => Smooth(weight) * masterWeight;
        public float FastFallPoseWeight => fastFallWeight;
        /// <summary>Playback rate of the movement loop that matches the feet to the ground speed.</summary>
        public float CurrentCycleRate => cycleRate;
        public bool Ready => clipAnimator != null;
        /// <summary>Why the clip animation is off, or null while it works or has not started yet.</summary>
        public string Problem { get; private set; }
        public WatcherMotionSet MotionSet => motionSet;
        public Animator ClipAnimator => clipAnimator;
        public bool HasStandingPresentation => standingPresentationReady;
        // Inventory receives pose data on its visual-only replica; the possessed rig is never rewritten.
        public bool CopyStandingPresentation(IReadOnlyDictionary<Transform, Transform> destinations)
        {
            if (!standingPresentationReady || bodyBones == null) return false;
            for (int i = 0; i < bodyBones.Length; i++)
                if (bodyBones[i] && destinations.TryGetValue(bodyBones[i], out var destination) && destination)
                    destination.SetLocalPositionAndRotation(standingPositions[i], standingRotations[i]);
            return true;
        }
        public float MasterWeight { get => masterWeight; set => masterWeight = Mathf.Clamp01(value); }
        public float FootPlantingWeight { get => footPlantingWeight; set => footPlantingWeight = Mathf.Clamp01(value); }
        public float ChestFacingWeight { get => chestFacingWeight; set => chestFacingWeight = Mathf.Clamp01(value); }
        public float CharacterWeight { get => characterWeight; set => characterWeight = Mathf.Clamp01(value); }
        public WatcherFootPlanting FootPlanting => footPlanting;
        public Action CurrentAction => action;
        /// <summary>Point (0..1) on the one-shot clip that plays now.</summary>
        public float CurrentActionTime => actionTime;
        /// <summary>Metres by which the clip skeleton is lowered because the clip rises on its own.</summary>
        public float CurrentLift => lift;
        /// <summary>Angle in degrees by which the feet are turned away from the view, positive to the right.</summary>
        public float BodyYaw => bodyYaw;
        /// <summary>Height of the ground under the body relative to the player's origin, in metres. The
        /// CharacterController rests a few centimetres above the floor; the clip pose is lowered by this much.</summary>
        public float GroundOffset => groundOffset;

        public void Configure(WatcherMotionSet set) => motionSet = set;

        /// <summary>
        /// THE ownership rule: the clips own the pose of a healthy, upright body, on the ground or in the air, unless
        /// an action without clips is under way or the body moves in a direction no clip covers.
        /// </summary>
        public static bool ClipsOwnPose(bool physicsPose, bool crawling, bool climbing, bool legMissing, bool poseFading,
            bool directionCovered, bool seated = false)
            => !seated && !physicsPose && !crawling && !climbing && !legMissing && !poseFading && directionCovered;

        /// <summary>
        /// Where a jump clip is during the flight. <paramref name="verticalSpeed"/> falls from the take-off speed to
        /// minus that speed over a jump that lands at the height it started from, so the share of the flight that is
        /// done is (take-off speed − speed) / (2 × take-off speed). The clip's own flight runs from its take-off point
        /// to its landing point.
        /// </summary>
        public static float FlightTime(float takeoff, float landing, float takeoffSpeed, float verticalSpeed)
        {
            if (takeoffSpeed < 1e-3f) return landing;
            float done = Mathf.Clamp01((takeoffSpeed - verticalSpeed) / (2f * takeoffSpeed));
            return Mathf.Lerp(takeoff, landing, done);
        }

        /// <summary>
        /// Seconds until a body that is <paramref name="height"/> metres above the ground and falls at
        /// <paramref name="downSpeed"/> metres per second reaches it.
        /// </summary>
        public static float TimeToGround(float height, float downSpeed, float gravity)
        {
            if (height <= 0f) return 0f;
            if (gravity < 1e-3f) return downSpeed > 1e-3f ? height / downSpeed : float.PositiveInfinity;
            return (-downSpeed + Mathf.Sqrt(downSpeed * downSpeed + 2f * gravity * height)) / gravity;
        }

        /// <summary>
        /// THE turn rule: a standing body steps round when the view has turned further from the feet than
        /// <paramref name="startAngle"/>, or when a smaller but noticeable angle has rested for a while.
        /// </summary>
        public static bool ShouldTurn(float bodyYaw, float restSeconds, float startAngle, float settleAngle, float settleSeconds)
        {
            float angle = Mathf.Abs(bodyYaw);
            return angle >= startAngle || (angle >= settleAngle && restSeconds >= settleSeconds);
        }

        private void Start()
        {
            mover = GetComponent<PlayerBodyMover>();
            source = mover;
            procedural = GetComponent<WatcherUhpaLocomotion>();
            postureRig = GetComponent<ProceduralRig>();
            ragdoll = GetComponent<PlayerRagdoll>();
            hands = GetComponent<ItemHands>();
            stealth = GetComponent<StealthTarget>();
            controller = GetComponent<CharacterController>();
            Problem = motionSet == null ? "no motion set is assigned"
                : motionSet.Controller == null ? "the motion set has no Animator Controller"
                : motionSet.Avatar == null ? "the motion set has no Avatar"
                : mover == null ? "the object has no PlayerBodyMover" : null;
            if (Problem != null) return;
            BuildClipSkeleton();
        }

        // A bones-only copy of the model, in the same place under the player, with its own Animator.
        private void BuildClipSkeleton()
        {
            standingPresentationReady = false;
            Animator model = null;
            foreach (var candidate in GetComponentsInChildren<Animator>())
                if (candidate.GetComponentInChildren<SkinnedMeshRenderer>() != null) { model = candidate; break; }
            if (model == null) { Problem = "no Animator with a skinned mesh under the player"; return; }
            var skeleton = new HashSet<Transform>();
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var bone in skin.bones)
                    for (var joint = bone; joint != null && joint != model.transform; joint = joint.parent)
                        skeleton.Add(joint);
            if (skeleton.Count == 0) { Problem = "the skinned mesh has no bones"; return; }

            var root = new GameObject("Watcher clip skeleton");
            clipRoot = root.transform;
            clipRoot.SetParent(model.transform.parent, false);
            clipRoot.SetLocalPositionAndRotation(model.transform.localPosition, model.transform.localRotation);
            clipRoot.localScale = model.transform.localScale;
            clipRootRestPosition = clipRoot.localPosition;
            clipRootRestRotation = clipRoot.localRotation;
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
                Problem = "the clip skeleton has no humanoid hips";
                return;
            }
            var spine = new List<int>();
            foreach (var bone in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
            {
                var joint = clipAnimator.GetBoneTransform(bone);
                int index = joint != null ? copies.IndexOf(joint) : -1;
                if (index >= 0) spine.Add(index);
            }
            spineIndices = spine.ToArray();
            // Bones of the character layer on the visible skeleton: three spine bones (the hips' spine bone fills in
            // for a missing chest), neck, head, then upper arm, forearm and hand of each side.
            Transform Visible(HumanBodyBones bone)
            {
                var joint = clipAnimator.GetBoneTransform(bone);
                int index = joint != null ? copies.IndexOf(joint) : -1;
                return index >= 0 ? originals[index] : null;
            }
            var spineBone = Visible(HumanBodyBones.Spine);
            var chest = Visible(HumanBodyBones.Chest) ?? spineBone;
            characterBones = new[]
            {
                spineBone, chest, Visible(HumanBodyBones.UpperChest) ?? chest, Visible(HumanBodyBones.Neck), Visible(HumanBodyBones.Head),
                Visible(HumanBodyBones.LeftUpperArm), Visible(HumanBodyBones.LeftLowerArm), Visible(HumanBodyBones.LeftHand),
                Visible(HumanBodyBones.RightUpperArm), Visible(HumanBodyBones.RightLowerArm), Visible(HumanBodyBones.RightHand)
            };
            footPlanting = root.AddComponent<WatcherFootPlanting>();
            footPlanting.Initialize(clipAnimator);
            footPlanting.GroundMask = groundMask;
            footPlanting.Body = transform;
            kneeChain = new[]
            {
                clipAnimator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), clipAnimator.GetBoneTransform(HumanBodyBones.LeftLowerLeg),
                clipAnimator.GetBoneTransform(HumanBodyBones.LeftFoot),
                clipAnimator.GetBoneTransform(HumanBodyBones.RightUpperLeg), clipAnimator.GetBoneTransform(HumanBodyBones.RightLowerLeg),
                clipAnimator.GetBoneTransform(HumanBodyBones.RightFoot)
            };
            visibleKneeChain = new Transform[kneeChain.Length];
            for (int i = 0; i < kneeChain.Length; i++)
            {
                int index = kneeChain[i] ? copies.IndexOf(kneeChain[i]) : -1;
                if (index >= 0) visibleKneeChain[i] = originals[index];
            }
            action = Action.Stand;
            stateHash = Idle;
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

        // The floor under the body. The CharacterController keeps a small gap above it, and a clip assumes the floor
        // is exactly at the root, so the clip skeleton is placed on the real floor. In the air the clip skeleton is
        // also lowered by the height the clip rises on its own, because the CharacterController already carries the body.
        private void PlaceClipSkeleton(float dt)
        {
            Vector3 origin = transform.position + Vector3.up * .6f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, 1.4f, groundMask, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                if (!WatcherFootPlanting.IsGround(groundHits[i].collider, transform)) continue;
                if (groundHits[i].point.y > best) best = groundHits[i].point.y;
            }
            bool grounded = source.IsGrounded;
            float target = float.IsNegativeInfinity(best) || !grounded
                ? -(controller != null ? controller.skinWidth : 0f)
                : Mathf.Clamp(best - transform.position.y, -.3f, .1f);
            groundOffset = hasGroundOffset ? Mathf.Lerp(groundOffset, target, 1f - Mathf.Exp(-dt / .05f)) : target;
            hasGroundOffset = true;
            liftBlendElapsed += dt;
            lift = Mathf.Lerp(liftFrom, liftTarget, liftBlendSeconds > 1e-4f ? Mathf.Clamp01(liftBlendElapsed / liftBlendSeconds) : 1f);
            dipSeconds += dt;
            clipRoot.localPosition = clipRootRestPosition + Vector3.up * (groundOffset - lift - LandingDipNow());
            clipRoot.localRotation = clipRootRestRotation * Quaternion.AngleAxis(bodyYaw, Vector3.up);
            bool onGround = action == Action.Stand || action == Action.Move || action == Action.Turn
                            || (action == Action.Land && grounded) || (action == Action.JumpStart && grounded);
            // On the ground the layer is on at once, or a landing clip would push the feet through the floor for the
            // length of a fade. Leaving the ground it fades over a tenth of a second.
            footPlanting.Weight = onGround ? footPlantingWeight : Mathf.MoveTowards(footPlanting.Weight, 0f, dt * 10f);
            footPlanting.BodyVelocity = source.WorldVelocity;
            footPlanting.PelvisMayDrop = onGround && action != Action.Land;
            footPlanting.Grounded = onGround && airSeconds < .08f;
            footPlanting.KeepPlanted = action == Action.JumpStart;
            footPlanting.GroundHeight = transform.position.y + groundOffset;
            if (footPlanting.Grounded && procedural)
                footPlanting.CarryBySupport(procedural.PendingSupportDelta);
        }

        // After the mover (order 0) has moved the body, before the Animator evaluates this frame.
        private void Update()
        {
            if (clipAnimator == null) return;
            FindSource();
            float dt = Time.deltaTime;
            // A teleport: the held feet belong to the old place.
            // A long frame at a sprint also covers a distance; that is travel, not a teleport.
            float reach = TeleportDistance + source.WorldVelocity.magnitude * dt * 2f;
            if (hasLastPosition && (transform.position - lastPosition).sqrMagnitude > reach * reach)
            {
                footPlanting.Release();
                fastFallWeight = fastFallPhase = 0f;
                hasGroundOffset = false;
                bodyYaw = 0f;
            }
            lastPosition = transform.position;
            hasLastPosition = true;

            float rootYaw = transform.eulerAngles.y;
            float yawStep = hasRootYaw ? Mathf.DeltaAngle(lastRootYaw, rootYaw) : 0f;
            // No player turns the view this far in one frame: the body was placed, not turned.
            // The limit is a rate, so a quick look round at a low frame rate is still a turn.
            if (Mathf.Abs(yawStep) > Mathf.Max(45f, 2400f * dt)) { yawStep = 0f; bodyYaw = 0f; }
            lastRootYaw = rootYaw;
            hasRootYaw = true;

            Vector3 local = transform.InverseTransformDirection(source.WorldVelocity);
            var planar = new Vector2(local.x, local.z);
            float speed = planar.magnitude;
            // The body counts as moving only while the player asks for movement. Once the keys are released the pose
            // starts to settle into the stand while the body still brakes, so both end together. Hysteresis keeps the
            // state from flickering around the speed threshold.
            // Once the keys are released the body still brakes for a moment. It stays in the movement blend, which
            // goes to the stand by the real speed, so the feet keep stepping until the body rests.
            moving = MoveAsked ? speed > (moving ? movingSpeed * .6f : movingSpeed) : moving && speed > movingSpeed * 2f;
            airSeconds = source.IsGrounded ? 0f : airSeconds + dt;
            actionSeconds += dt;

            Step(dt, speed, yawStep);
            PlaceClipSkeleton(dt);

            clipAnimator.SetFloat(VelocityX, planar.x * blendReach, velocityDamping, dt);
            clipAnimator.SetFloat(VelocityZ, planar.y * blendReach, velocityDamping, dt);
            cycleRate = Mathf.Lerp(cycleRate, MatchedCycleRate(speed, dt), 1f - Mathf.Exp(-dt / .08f));
            clipAnimator.SetFloat(CycleRate, cycleRate);
            if (hasClip && timeHash != 0) clipAnimator.SetFloat(timeHash, Mathf.Clamp01(actionTime));
            float facing = MeanChestYaw();
            chestYaw = Mathf.Lerp(chestYaw, facing, 1f - Mathf.Exp(-dt / .15f));
        }

        // Chooses the action from what the body does and advances the clock of a one-shot clip.
        private void Step(float dt, float speed, float yawStep)
        {
            bool grounded = source.IsGrounded;
            switch (action)
            {
                case Action.Stand:
                case Action.Move:
                case Action.Turn:
                    if (JumpAsked && BeginJump(speed)) break;
                    // A remote body sends no jump key. It is in a jump when it leaves the ground upward.
                    if (remote && !grounded && source.VerticalSpeed > 1.5f && BeginJump(speed))
                    {
                        action = Action.JumpFlight;
                        actionSeconds = 0f;
                        actionTime = clip.Takeoff;
                        takeoffSpeed = Mathf.Max(source.VerticalSpeed, 1f);
                        footPlanting.LetGo();
                        break;
                    }
                    if (airSeconds > fallDelay && BeginFall()) break;
                    if (moving)
                    {
                        if (action != Action.Move) Enter(Action.Move, Locomotion, startStopBlend);
                        // The feet catch up with the view within the first steps.
                        bodyYaw = Mathf.Lerp(bodyYaw, 0f, 1f - Mathf.Exp(-dt / .12f));
                        break;
                    }
                    if (action == Action.Move) Enter(Action.Stand, Idle, startStopBlend * 1.25f);
                    StepTurn(dt, yawStep);
                    break;

                case Action.JumpStart:
                    // The crouch before the take-off takes as long as the mover waits before it lifts the body.
                    float wait = Mathf.Max(mover.JumpTakeoffDelay, .02f);
                    actionTime = Mathf.Lerp(anticipationStart, clip.Takeoff, Mathf.Clamp01(actionSeconds / wait));
                    bodyYaw = Mathf.Lerp(bodyYaw, 0f, 1f - Mathf.Exp(-dt / .08f));
                    if (!JumpAsked)
                    {
                        if (!grounded || source.VerticalSpeed > .5f)
                        {
                            action = Action.JumpFlight;
                            actionSeconds = 0f;
                            takeoffSpeed = Mathf.Max(source.VerticalSpeed, 1f);
                            footPlanting.LetGo();
                        }
                        else if (actionSeconds > wait + .25f) Enter(Action.Stand, Idle, .2f);   // the jump was cancelled
                    }
                    break;

                case Action.JumpFlight:
                    actionTime = FlightTime(clip.Takeoff, clip.Landing, takeoffSpeed, source.VerticalSpeed);
                    liftTarget = clip.Lift != null ? clip.Lift.Evaluate(actionTime) : 0f;
                    impactSpeed = Mathf.Max(impactSpeed, -source.VerticalSpeed);
                    if (grounded && actionSeconds > .08f) { BeginLanding(true, 0f); break; }
                    // The body falls further than the jump clip covers: a drop behind the take-off point.
                    float expected = 2f * takeoffSpeed / Mathf.Max(mover.GravityMagnitude, .1f);
                    if (actionSeconds > expected + .2f) BeginFall();
                    break;

                case Action.Fall:
                    impactSpeed = Mathf.Max(impactSpeed, -source.VerticalSpeed);
                    if (JumpAsked && grounded && BeginJump(speed)) break;
                    if (grounded) { BeginLanding(false, 0f); break; }
                    // The legs reach for the ground before it arrives: the landing clip starts early enough for its
                    // feet to touch down when the body does.
                    float untilGround = SecondsToGround();
                    // A body that will keep running reaches for the ground with the legs of the run loop: the loop
                    // fades in over the last moment of the fall, so a foot is down when the body is.
                    if (RunsThroughLanding(ImpactSpeedAhead()) && motionSet.TryFindAction(LandRunningState, out var runAhead))
                    {
                        if (untilGround < runAhead.Landing * runAhead.Length) BeginLanding(false, untilGround);
                        break;
                    }
                    if (RunsThroughLanding(ImpactSpeedAhead()))
                    {
                        if (untilGround < runReachSeconds && stateHash != Locomotion)
                        {
                            stateHash = Locomotion;
                            liftFrom = lift;
                            liftTarget = 0f;
                            liftBlendSeconds = runReachSeconds;
                            liftBlendElapsed = 0f;
                            clipAnimator.CrossFadeInFixedTime(Locomotion, runReachSeconds, 0);
                        }
                        else if (stateHash == Locomotion && untilGround > runReachSeconds * 2.5f)
                        {
                            // The ground it reached for is gone (the body passed over a ledge): back to the fall.
                            stateHash = FallHash;
                            liftFrom = lift;
                            liftTarget = clip.Lift != null ? clip.Lift.Evaluate(.5f) : 0f;
                            liftBlendSeconds = .2f;
                            liftBlendElapsed = 0f;
                            clipAnimator.CrossFadeInFixedTime(FallHash, .2f, 0);
                        }
                        break;
                    }
                    if (motionSet.TryFindAction(LandState, out var ahead)
                        && untilGround < ahead.Landing * ahead.Length)
                        BeginLanding(false, untilGround);
                    break;

                case Action.Land:
                    if (!landed)
                    {
                        // The mover reports the ground one frame after the body has reached it; the time left to the
                        // ground tells it in the same frame. The time on the ground counts from the touch-down.
                        float left = grounded ? 0f : SecondsToGround();
                        if (grounded || left <= dt) { landed = true; actionSeconds = 0f; airSeconds = 0f; }
                        else
                        {
                            // Still in the air: the clip is held at the point that leaves exactly the remaining time.
                            impactSpeed = Mathf.Max(impactSpeed, -source.VerticalSpeed);
                            if (left > 1f) { BeginFall(); break; }
                            actionTime = Mathf.Max(actionTime, clip.Landing - left / Mathf.Max(clip.Length, .1f));
                            liftTarget = clip.Lift != null ? clip.Lift.Evaluate(actionTime) : 0f;
                            break;
                        }
                    }
                    // A landing into a run plays at the rate that matches its steps to the ground speed.
                    bool intoRunClip = clip.Speed > .1f;
                    float rate = intoRunClip ? Mathf.Clamp(speed / clip.Speed, .8f, 1.5f) : landingRate;
                    actionTime = Mathf.Max(actionTime, clip.Landing) + dt * rate / Mathf.Max(clip.Length, .1f);
                    liftTarget = clip.Lift != null ? clip.Lift.Evaluate(actionTime) : 0f;
                    if (JumpAsked && BeginJump(speed)) break;
                    if (!grounded && airSeconds > fallDelay && BeginFall()) break;
                    // A body that keeps running leaves the landing as soon as the impact is taken.
                    if (intoRunClip && moving)
                    {
                        // The clip takes the impact and runs on; the run loop takes over within its first steps.
                        if (actionSeconds > .32f || actionTime >= .9f) Enter(Action.Move, Locomotion, .22f);
                        break;
                    }
                    if (moving && actionSeconds > .12f) { Enter(Action.Move, Locomotion, .22f); break; }
                    // A light landing does not go through the whole deep crouch of the clip: the stand takes over
                    // early, and the sooner the lighter the impact was.
                    float hold = Mathf.Lerp(.1f, 1.5f, Mathf.InverseLerp(softLandingSpeed, hardLandingSpeed, impactSpeed));
                    if (!moving && actionSeconds > hold) { Enter(Action.Stand, Idle, .4f); break; }
                    if (actionTime >= .97f)
                    {
                        if (moving) Enter(Action.Move, Locomotion, .22f);
                        else Enter(Action.Stand, Idle, .25f);
                    }
                    break;
            }
        }

        // While the body stands, the feet stay where they are and the view turns over them. Past a limit the body
        // steps round with the turn clip. The clip steps in place; this code turns the clip skeleton by the share of
        // the turn the clip has done.
        private void StepTurn(float dt, float yawStep)
        {
            if (!motionSet.TryFindAction(TurnLeftState, out _)) { bodyYaw = 0f; return; }
            // The view turned by yawStep; the feet did not, so they are now further from the view.
            bodyYaw = Mathf.Clamp(Mathf.DeltaAngle(0f, bodyYaw - yawStep), -maximumTurnLag, maximumTurnLag);
            restSeconds = Mathf.Abs(yawStep) > 20f * dt ? 0f : restSeconds + dt;
            if (action == Action.Turn)
            {
                actionTime += dt * turnRate / Mathf.Max(clip.Length, .1f);
                float progress = clip.TurnProgress != null ? clip.TurnProgress.Evaluate(actionTime) : actionTime;
                // The remaining angle shrinks in step with the clip, also when the view keeps turning meanwhile.
                float left = 1f - turnProgress, now = 1f - progress;
                if (left > 1e-4f) bodyYaw *= Mathf.Clamp01(now / left);
                turnProgress = progress;
                if (progress >= .995f || actionTime >= 1f)
                {
                    bodyYaw = Mathf.Abs(bodyYaw) < 2f ? 0f : bodyYaw;
                    Enter(Action.Stand, Idle, .25f);
                    restSeconds = 0f;
                }
                return;
            }
            if (!ShouldTurn(bodyYaw, restSeconds, turnStartAngle, turnSettleAngle, turnSettleSeconds)) return;
            // Feet to the right of the view: the body must turn left to face it again.
            string slot = bodyYaw > 0f ? TurnLeftState : TurnRightState;
            if (!motionSet.TryFindAction(slot, out var turn)) return;
            Enter(Action.Turn, Animator.StringToHash(slot), .15f, turn);
            turnProgress = 0f;
        }

        private bool BeginJump(float speed)
        {
            string slot = speed > runningJumpSpeed ? JumpRunningState : JumpStandingState;
            if (!motionSet.TryFindAction(slot, out var jump)
                && !motionSet.TryFindAction(slot == JumpRunningState ? JumpStandingState : JumpRunningState, out jump)) return false;
            // Only the last part of the clip's crouch fits into the mover's short wait before the take-off.
            // A jump straight out of the landing of the same clip cannot cross-fade into itself: the clip would
            // jump back in time. The other jump clip takes it.
            if (Animator.StringToHash(jump.Slot) == stateHash
                && motionSet.TryFindAction(jump.Slot == JumpRunningState ? JumpStandingState : JumpRunningState, out var other)) jump = other;
            anticipationStart = Mathf.Max(0f, jump.Takeoff - .22f / Mathf.Max(jump.Length, .1f));
            Enter(Action.JumpStart, Animator.StringToHash(jump.Slot), .12f, jump);
            actionTime = anticipationStart;
            impactSpeed = 0f;
            return true;
        }

        private bool BeginFall()
        {
            if (!motionSet.TryFindAction(FallState, out var fall)) return false;
            // Stairs or a low step taken at a run: the body keeps running, the feet find the ground again.
            if (action == Action.Move && moving && ImpactSpeedAhead() < softLandingSpeed) return false;
            // A short drop has no time for the fall loop: the body goes straight into reaching for the ground.
            if (action != Action.Land && !RunsThroughLanding(ImpactSpeedAhead()) && motionSet.TryFindAction(LandState, out var land)
                && SecondsToGround() < land.Landing * land.Length + .12f)
            {
                BeginLanding(false, Mathf.Max(SecondsToGround(), .02f));
                return true;
            }
            Enter(Action.Fall, FallHash, .25f, fall);
            // The fall loop hangs in the air on its own; the feet are brought down to the body's real height.
            liftTarget = fall.Lift != null ? fall.Lift.Evaluate(.5f) : 0f;
            footPlanting.LetGo();
            return true;
        }

        // Seconds until the falling body reaches the ground under it; a large number when there is none in reach.
        private float SecondsToGround()
        {
            Vector3 origin = transform.position + Vector3.up * .2f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, 8f, groundMask, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (!WatcherFootPlanting.IsGround(groundHits[i].collider, transform)) continue;
                nearest = Mathf.Min(nearest, groundHits[i].distance - .2f);
            }
            if (float.IsPositiveInfinity(nearest)) return float.PositiveInfinity;
            return TimeToGround(nearest, -source.VerticalSpeed, mover.GravityMagnitude);
        }

        // Downward speed in metres per second the body will have when it reaches the ground under it.
        private float ImpactSpeedAhead()
        {
            float seconds = SecondsToGround();
            if (float.IsPositiveInfinity(seconds)) return float.PositiveInfinity;
            return -source.VerticalSpeed + mover.GravityMagnitude * seconds;
        }

        // True when the body will keep running through a landing at this downward speed.
        private bool RunsThroughLanding(float impact) => moving && impact < hardLandingSpeed;

        // Depth of the landing dip now, in metres: down within 0.09 s, back up within the next 0.3 s.
        private float LandingDipNow()
        {
            const float down = .09f, up = .3f;
            if (dipSeconds >= down + up || dipDepth <= 0f) return 0f;
            float t = dipSeconds < down ? dipSeconds / down : 1f - (dipSeconds - down) / up;
            return dipDepth * t * t * (3f - 2f * t);
        }

        // secondsAhead above zero starts the landing clip before the ground is reached.
        private void BeginLanding(bool fromJump, float secondsAhead)
        {
            // The jump clip carries its own landing. It continues from its touch-down point when the flight ended
            // near it; a flight that ended early or late (higher or lower ground) takes the landing clip instead.
            // A body that lands at a run and keeps running has no clip of its own for that. A landing clip stands in
            // place, and the feet would skate under a body that moves on. The run loop takes over at once and the body
            // dips for a moment instead.
            // The clip of a landing into a run takes it when there is one.
            if (RunsThroughLanding(Mathf.Max(impactSpeed, secondsAhead > 0f ? ImpactSpeedAhead() : 0f))
                && motionSet.TryFindAction(LandRunningState, out var intoRun))
            {
                Enter(Action.Land, Animator.StringToHash(intoRun.Slot), secondsAhead > 0f ? .16f : .1f, intoRun);
                landed = secondsAhead <= 0f;
                actionTime = Mathf.Max(0f, intoRun.Landing - Mathf.Max(secondsAhead, .02f) / Mathf.Max(intoRun.Length, .1f));
                liftTarget = intoRun.Lift != null ? intoRun.Lift.Evaluate(actionTime) : 0f;
                return;
            }
            if (secondsAhead <= 0f && RunsThroughLanding(impactSpeed))
            {
                Enter(Action.Move, Locomotion, .18f);
                dipDepth = landingDip * Mathf.Clamp01(impactSpeed / Mathf.Max(hardLandingSpeed, .1f));
                dipSeconds = 0f;
                return;
            }
            if (fromJump && hasClip && clip.Landing < .98f && clip.Landing - actionTime < .08f)
            {
                action = Action.Land;
                actionSeconds = 0f;
                actionTime = clip.Landing;
                liftTarget = 0f;
                landed = true;
                return;
            }
            string slot = impactSpeed > hardLandingSpeed ? LandHardState : LandState;
            if (!motionSet.TryFindAction(slot, out var land) && !motionSet.TryFindAction(LandState, out land))
            {
                Enter(moving ? Action.Move : Action.Stand, moving ? Locomotion : Idle, .2f);
                return;
            }
            Enter(Action.Land, Animator.StringToHash(land.Slot), secondsAhead > 0f ? .2f : .1f, land);
            landed = secondsAhead <= 0f;
            // The landing clip starts in the air; it is entered where its feet are as far from the ground as the body is.
            actionTime = Mathf.Max(0f, land.Landing - Mathf.Max(secondsAhead, .02f) / Mathf.Max(land.Length, .1f));
            liftTarget = land.Lift != null ? land.Lift.Evaluate(actionTime) : 0f;
        }

        private void Enter(Action next, int state, float blend, WatcherMotionSet.ActionClip? one = null)
        {
            action = next;
            actionSeconds = 0f;
            actionTime = 0f;
            hasClip = one.HasValue;
            if (one.HasValue)
            {
                clip = one.Value;
                timeHash = clip.Slot == FallState ? 0 : Animator.StringToHash(ActionTimePrefix + clip.Slot);
            }
            if (next == Action.Stand || next == Action.Move || next == Action.Turn) liftTarget = 0f;
            if (state == stateHash && next != Action.Turn) return;
            stateHash = state;
            liftFrom = lift;
            liftBlendSeconds = blend;
            liftBlendElapsed = 0f;
            clipAnimator.CrossFadeInFixedTime(state, blend, 0);
        }

        // Rate that makes the blended loop cover the real ground speed. One blended loop lasts the weighted mean of
        // the clip lengths and covers the weighted mean of the clip strides.
        //
        // A blend of two clips that move at right angles (a diagonal) covers less ground than either clip, so it would
        // need a hurried playback rate. Instead the blend point reaches further out, toward faster clips, until the
        // blend covers the real speed at a calm rate. blendReach is that factor; it is 1 in the recorded directions.
        private float MatchedCycleRate(float speed, float dt)
        {
            if (speed < movingSpeed * .6f || !MovementClips())
            {
                blendReach = Mathf.MoveTowards(blendReach, 1f, dt * 2f);
                return 1f;
            }
            Vector2 stride = Vector2.zero;
            float duration = 0f;
            for (int i = 0; i < clipInfo.Count; i++)
            {
                // The stand in the blend covers no ground and lasts as long as one slow step.
                if (clipInfo[i].clip == motionSet.Idle) { duration += motionSet.StandLength * clipInfo[i].weight; continue; }
                if (!motionSet.TryFind(clipInfo[i].clip, out var found)) continue;
                stride += found.Velocity * (found.Length * clipInfo[i].weight);
                duration += found.Length * clipInfo[i].weight;
            }
            if (duration < 1e-4f) return 1f;
            float natural = stride.magnitude / duration;
            if (natural < 1e-3f) return 1f;
            float wanted = speed / natural;
            // The blend point follows the body speed with a short delay. While it still catches up, as in a start
            // from rest, the rate is high for that reason alone, and reaching further out would overshoot.
            var point = new Vector2(clipAnimator.GetFloat(VelocityX), clipAnimator.GetFloat(VelocityZ));
            bool settled = Mathf.Abs(point.magnitude - speed * blendReach) < .15f * Mathf.Max(speed, 1f);
            if (settled) blendReach = Mathf.Clamp(blendReach + (wanted - calmCycleRate) * dt * 3f, 1f, maximumBlendReach);
            return Mathf.Clamp(wanted, cycleRateRange.x, cycleRateRange.y);
        }

        // Fills clipInfo with the clips of the movement loop, also while the Animator is still blending into it.
        private bool MovementClips()
        {
            clipInfo.Clear();
            if (clipAnimator.IsInTransition(0) && clipAnimator.GetNextAnimatorStateInfo(0).shortNameHash == Locomotion)
            {
                clipAnimator.GetNextAnimatorClipInfo(0, clipInfo);
                return clipInfo.Count > 0;
            }
            if (clipAnimator.GetCurrentAnimatorStateInfo(0).shortNameHash != Locomotion) return false;
            clipAnimator.GetCurrentAnimatorClipInfo(0, clipInfo);
            return clipInfo.Count > 0;
        }

        // Mean chest turn of the movement clips that play now, in degrees. Other actions face straight ahead.
        private float MeanChestYaw()
        {
            if (action != Action.Move || !MovementClips()) return 0f;
            float sum = 0f, total = 0f;
            for (int i = 0; i < clipInfo.Count; i++)
            {
                if (!motionSet.TryFind(clipInfo[i].clip, out var found)) continue;
                sum += found.ChestYaw * clipInfo[i].weight;
                total += clipInfo[i].weight;
            }
            return total > 1e-4f ? sum / total : 0f;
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
            if (w <= 0f) { fastFallWeight = fastFallPhase = 0f; return; }
            if (minimumKneeAngle > 0f)
            {
                LimitKnee(kneeChain[0], kneeChain[1], kneeChain[2], minimumKneeAngle);
                LimitKnee(kneeChain[3], kneeChain[4], kneeChain[5], minimumKneeAngle);
            }
            var hips = bodyBones[hipsIndex];
            var clipHips = clipBones[hipsIndex];
            if (w >= 1f)
            {
                for (int i = 0; i < bodyBones.Length; i++) bodyBones[i].localRotation = clipBones[i].localRotation;
                // The clip skeleton stands on the real floor and is turned with the feet; the visible model is not,
                // so the hips take their place and turn from the clip skeleton in world space.
                hips.SetPositionAndRotation(clipHips.position, clipHips.rotation);
            }
            else
            {
                Vector3 hipsPosition = hips.position;
                Quaternion hipsRotation = hips.rotation;
                for (int i = 0; i < bodyBones.Length; i++)
                    bodyBones[i].localRotation = Quaternion.Slerp(bodyBones[i].localRotation, clipBones[i].localRotation, w);
                // A visible pose far from the body (the first frames after a spawn or a teleport) is not blended from.
                if ((hipsPosition - clipHips.position).sqrMagnitude > 2.25f) hipsPosition = clipHips.position;
                hips.SetPositionAndRotation(Vector3.Lerp(hipsPosition, clipHips.position, w),
                    Quaternion.Slerp(hipsRotation, clipHips.rotation, w));
            }
            FaceChest(w);
            ApplyCharacter(w, dt);
            ApplyFastFall(w, dt, owns);
            if (action == Action.Stand && !moving && source.IsGrounded && w >= .999f && actionSeconds >= .25f)
            {
                if (standingPositions == null || standingPositions.Length != bodyBones.Length)
                {
                    standingPositions = new Vector3[bodyBones.Length];
                    standingRotations = new Quaternion[bodyBones.Length];
                }
                for (int i = 0; i < bodyBones.Length; i++)
                {
                    standingPositions[i] = bodyBones[i].localPosition;
                    standingRotations[i] = bodyBones[i].localRotation;
                }
                standingPresentationReady = true;
            }
        }

        /// <summary>Elbow bend in degrees that the library clips already have in a relaxed stand.</summary>
        public const float ClipElbowBend = 25f;

        // The character layer. Library clips are recorded on an average upright body; this turns the finished pose
        // into the Watcher's carriage. The values of lean, elbow bend, shoulder tilt and asymmetry come from the
        // Watcher's saved character profile (WatcherGait.asset), the same one the gait scene edits. Only the spine,
        // the neck, the head and the arms turn, each by a few degrees; the pelvis and the legs are not touched, so
        // the feet stay where the clips and the foot planting put them.
        private void ApplyCharacter(float poseWeight, float dt)
        {
            float k = characterWeight * poseWeight;
            if (k <= 0f || characterBones == null) return;
            var style = procedural != null && procedural.StyleProfile != null ? procedural.StyleProfile.Style : WatcherGaitStyle.Default;
            Vector3 right = transform.right, forward = transform.forward;
            Vector3 local = transform.InverseTransformDirection(source.WorldVelocity);
            float pace = Mathf.Clamp01(new Vector2(local.x, local.z).magnitude / 4f);
            characterPace = Mathf.Lerp(characterPace, action == Action.Stand || action == Action.Turn ? 0f : pace, 1f - Mathf.Exp(-dt / .25f));
            float lean = style.lean * Mathf.Lerp(standingLean, 1f, characterPace) * k;
            float curl = hunch * k;
            // Spine: the lean is shared by the three spine bones; the upper back also rounds.
            Turn(characterBones[0], right, lean / 3f);
            Turn(characterBones[1], right, lean / 3f);
            Turn(characterBones[2], right, lean / 3f + curl);
            Turn(characterBones[2], forward, style.shoulderTilt * k);
            // Neck and head come back up, so the eyes stay level.
            Turn(characterBones[3], right, -(lean + curl) * .45f);
            Turn(characterBones[4], right, -(lean + curl) * .55f);
            // Arms: a little away from the ribs, and bent as the profile says. One side bends more than the other.
            float bend = Mathf.Max(0f, style.elbow - ClipElbowBend) * k;
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? -1f : 1f;
                Transform upper = characterBones[5 + side * 3], lower = characterBones[6 + side * 3], hand = characterBones[7 + side * 3];
                if (upper == null || lower == null || hand == null) continue;
                Turn(upper, forward, sign * armSpread * k);
                Vector3 axis = Vector3.Cross(lower.position - upper.position, hand.position - lower.position);
                // A straight arm has no bending plane of its own; it bends forward.
                if (axis.sqrMagnitude < 1e-6f) axis = Vector3.Cross(lower.position - upper.position, forward);
                if (axis.sqrMagnitude < 1e-8f) continue;
                Turn(lower, axis.normalized, bend * (1f + sign * style.asymmetry * 2f));
            }
        }

        private void ApplyFastFall(float poseWeight, float dt, bool owns)
        {
            if (!owns || source.IsGrounded || ragdoll == null || ragdoll.Dead || ragdoll.Rising)
            {
                fastFallWeight = fastFallPhase = 0f;
                return;
            }

            // Let go before contact so the existing landing pose can reach the floor.
            float target = action == Action.Fall || action == Action.JumpFlight
                ? ragdoll.EvaluateFallFeedback(source.VerticalSpeed) : 0f;
            fastFallWeight = Mathf.MoveTowards(fastFallWeight, target, dt / .10f);
            if (fastFallWeight <= 0f) { fastFallPhase = 0f; return; }

            fastFallPhase = Mathf.Repeat(fastFallPhase + dt * Mathf.Lerp(1.5f, 2.45f, fastFallWeight), 1f);
            float k = fastFallWeight * poseWeight;
            Vector3 right = transform.right, forward = transform.forward;
            var held = hands ? hands.Held : null;
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? -1f : 1f;
                float armPhase = (fastFallPhase + side * .41f) * 2f * Mathf.PI;
                bool occupied = held && (held.HandCount > 1 || hands.UsesLeftHand == (side == 0));
                if (!occupied)
                {
                    Turn(characterBones[5 + side * 3], forward, sign * fastFallArmSweep * (.25f + Mathf.Cos(armPhase)) * k);
                    Turn(characterBones[5 + side * 3], right, .75f * fastFallArmSweep * Mathf.Sin(armPhase) * k);
                    BendFallJoint(characterBones, 5 + side * 3, right, fastFallArmSweep * (.26f + .22f * Mathf.Sin(armPhase + 1f)) * k);
                }

                float legPhase = (fastFallPhase + .18f + side * .53f) * 2f * Mathf.PI;
                int leg = side * 3;
                Turn(visibleKneeChain[leg], right, fastFallLegKick * Mathf.Sin(legPhase) * k);
                Turn(visibleKneeChain[leg], forward, sign * fastFallLegKick * (.25f + .55f * Mathf.Cos(legPhase)) * k);
                BendFallJoint(visibleKneeChain, leg, right, fastFallLegKick * (.39f + .30f * Mathf.Cos(legPhase)) * k);
            }
        }

        private static void BendFallJoint(Transform[] chain, int start, Vector3 fallback, float degrees)
        {
            var upper = chain[start];
            var joint = chain[start + 1];
            var tip = chain[start + 2];
            if (!upper || !joint || !tip) return;
            var bend = Vector3.Cross(joint.position - upper.position, tip.position - joint.position);
            Turn(joint, bend.sqrMagnitude > 1e-6f ? bend.normalized : fallback, degrees);
        }

        private static void Turn(Transform bone, Vector3 axis, float degrees)
        {
            if (bone == null || Mathf.Abs(degrees) < 1e-3f) return;
            bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }

        // Chest facing. The hips may be turned away from the view: by a sideways run clip, or because the feet wait
        // for a turn in place. The spine takes that turn back, in equal shares per spine bone, so the chest, the arms
        // and what they carry stay toward the view. The natural counter-swing of the shoulders in a step stays,
        // because only the mean turn of the clip is removed.
        private void FaceChest(float poseWeight)
        {
            if (chestFacingWeight <= 0f || spineIndices == null || spineIndices.Length == 0) return;
            float twist = Mathf.Clamp(-(bodyYaw + chestYaw), -maximumSpineTwist, maximumSpineTwist) * chestFacingWeight * poseWeight;
            if (Mathf.Abs(twist) < .05f) return;
            Quaternion share = Quaternion.AngleAxis(twist / spineIndices.Length, transform.up);
            for (int i = 0; i < spineIndices.Length; i++)
            {
                var bone = bodyBones[spineIndices[i]];
                bone.rotation = share * bone.rotation;
            }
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
            if (!FindSource() || (!remote && mover.ExternalMotion)) return false;
            if (legLoss == null) legLoss = GetComponent<WatcherLegLoss>();
            bool physicsPose = ragdoll != null && (ragdoll.Dead || ragdoll.KnockedDown || ragdoll.Rising);
            bool seated = postureRig != null && postureRig.SeatedHipHeight.HasValue;
            bool crawling = (source is DarkFantasy.Net.RemoteLocomotionSource measured && measured.Posture != DarkFantasy.Stealth.LowPosture.Standing)
                            || (stealth != null && (stealth.SneakRequested || stealth.CrawlIntent))
                            || (procedural != null && (procedural.CrawlWeight > 0f || procedural.CrouchWeight > 0f));
            // The ledge climb and the vault have no clips yet; the jump has.
            var stage = procedural != null && procedural.Traversal != null ? procedural.Traversal.Current : WatcherTraversal.Stage.None;
            bool climbing = stage == WatcherTraversal.Stage.MantleClimb || stage == WatcherTraversal.Stage.VaultRun
                            || (procedural != null && procedural.RemoteMantling);
            bool fading = procedural != null && procedural.PoseFading;
            Vector3 local = transform.InverseTransformDirection(source.WorldVelocity);
            var planar = new Vector2(local.x, local.z);
            // Standing is covered by the Watcher's idle clip; moving, by a clip for that direction or by the blend of
            // the two clips on either side of it, such as a diagonal. In the air every direction is covered.
            bool covered = action != Action.Move
                ? motionSet.Idle != null
                : motionSet.AngleToNearestClip(planar) <= coveredAngle || motionSet.Brackets(planar);
            return ClipsOwnPose(physicsPose, crawling, climbing, legLoss != null && legLoss.AnyMissing, fading, covered, seated);
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private void OnDestroy()
        {
            if (clipRoot != null) Destroy(clipRoot.gameObject);
        }
    }
}
