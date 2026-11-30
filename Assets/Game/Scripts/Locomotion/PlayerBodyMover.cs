using Bindings = DarkFantasy.UI.ControlBindings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// The real player inside the player body: mouse look, WASD with strafing, and every speed
    /// sized off the rig — the thing <see cref="DebugMover"/>'s own doc promised would replace it.
    ///
    /// It is deliberately NOT <see cref="FirstPersonController"/> with a model bolted on. That
    /// controller's speeds are a human's (2.8 m/s walk on 0.9 m legs); this body's legs are
    /// 0.5191 m and its only speed lever is cadence — walk is stride times strides-per-second,
    /// exactly as on the bench, so the numbers tuned there stay true here. See DebugMover's
    /// class doc for why a borrowed human constant on this rig is never harmless.
    ///
    /// Look splits the classic way: yaw turns the BODY (the rig reads Facing from the
    /// transform, so the feet, the torso lag and the toe steering all follow the mouse), pitch
    /// goes to the camera alone via <see cref="LookPitch"/> — the character does not fold at the
    /// waist because the player looked down. <see cref="PlayerHeadCamera"/> consumes it.
    ///
    /// The autopilot block mirrors DebugMover's, because the bench's rule holds here too:
    /// locomotion is verified by driving it and reading the skeleton back, not by eye.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "DarkFantasy.Locomotion", sourceAssembly: "Assembly-CSharp", sourceClassName: "PlayerBodyMover")]
    public class PlayerBodyMover : MonoBehaviour, ILocomotionSource
    {
        [Header("Rig source")]
        [Tooltip("Same model the ProceduralRig drives. Used to size every speed off the rig.")]
        [SerializeField] private Animator rigAnimator;
        private DarkFantasy.Stealth.StealthTarget stealthTarget;
        [SerializeField] private SkinnedMeshRenderer rigSkin;

        [Header("Gait — strides per second, never m/s")]
        [SerializeField] private float strideFactor = 0.7f;
        [SerializeField] private float walkStridesPerSecond = 2.6f;
        [SerializeField, Range(.5f, 1f), Tooltip("Pace applied to ordinary walking and movement derived from it, such as crouching.")]
        private float walkPaceMultiplier = .9f;
        [SerializeField] private float sprintStridesPerSecond = 4.5f;

        [Tooltip("Speed multiplier while travelling against the facing. The planner's backward profile plants short; full speed against short plants is the torso sailing off its own feet.")]
        [Range(0.3f, 1f)]
        [SerializeField] private float backwardSpeedFactor = 0.7f;

        [Tooltip("Speed multiplier while strafing. Sideways steps have no fore-aft plant lead at all, so they are the shortest gait this body owns.")]
        [Range(0.3f, 1f)]
        [SerializeField] private float strafeSpeedFactor = 0.8f;
        [Tooltip("Reach for the wanted speed, in stride-lengths per second squared. 6 was the first guess and read as an ice rink — 1.3 s to reach a sprint; 18 hits it in under half a second while the gait still visibly winds up.")]
        [SerializeField] private float accelerationFactor = 18f;

        [Tooltip("Braking, in stride-lengths per second squared, used the moment there is NO input. Higher than the acceleration on purpose: the same playtest that called 6/6 an ice rink wanted the stop harder than the launch.")]
        [SerializeField] private float decelerationFactor = 22f;

        [Tooltip("Steering used when the input points AGAINST the current velocity — the strafe flip. The plain acceleration took 0.45-0.7 s to kill and rebuild the sideways speed, which still read as drift; the playtest's budget for the whole flip is 0.3 s, and at sprint-strafe speeds that costs this much.")]
        [SerializeField] private float reversalFactor = 45f;

        [Header("Jump — factors of the rig, like the bench")]
        [SerializeField] private float jumpHeightFactor = 0.6f;
        [SerializeField] private float gravity = -14f;
        [Tooltip("Reference speed for the fall pose and ground contact. Free fall can exceed it.")]
        [SerializeField] private float terminalVelocityFactor = -13f;
        [Range(0f, 1f)]
        [SerializeField] private float groundStickFactor = 0.05f;

        [Header("Steps and ground contact")]
        [Tooltip("Maximum automatic step height in measured leg lengths. Taller ledges still require a jump.")]
        [SerializeField, Range(0f, 1f)] private float stepHeightFactor = .75f;
        [Tooltip("Small downward support gaps that keep contact across stairs and seams; never used while jumping upward.")]
        [SerializeField, Min(0f)] private float groundSnapDistance = .08f;

        [Header("Look")]
        [SerializeField] private float lookSensitivity = 0.08f;
        [SerializeField] private float pitchLimit = 75f;

        [Tooltip("Degrees the HEAD may lead the body. Inside it the mouse turns only the gaze — the body stands; past it the body is dragged along, staying at this limit. The character looks first, then turns the body.")]
        [SerializeField] private float headYawLimit = 55f;
        [Tooltip("Maximum left/right gaze relative to the bench while seated.")]
        [SerializeField, Range(0f, 90f)] private float seatedYawLimit = 55f;

        [Tooltip("Degrees per second the body turns to catch the gaze — always while moving (you walk where you look, body trailing), only past Head Yaw Limit while standing.")]
        [SerializeField] private float bodyCatchUpSpeed = 320f;
        [Tooltip("Time to reach the mouse speed. Higher is a softer start of the turn.")]
        [SerializeField] private float lookResponseTime = 0.018f;
        [Tooltip("Time the look keeps gliding after the mouse stops.")]
        [SerializeField] private float lookGlideTime = 0.05f;

        [Header("Feel")]
        [Range(0f, 1f)]
        [SerializeField] private float wrongness;

        [Header("Debug")]
        [SerializeField] private bool showDebugOverlay = true;

        public bool DebugOverlayVisible => showDebugOverlay;
        public void HideDebugOverlay() => showDebugOverlay = false;

        private CharacterController controller;
        private Vector3 boundaryPushDirection;
        private ProceduralRig postureRig;

        // Serialized so a mid-play domain reload — routine in this project, see ProceduralRig —
        // does not silently swap the measured rig for the 0.36 fallback stride.
        [SerializeField, HideInInspector] private RigMetrics metrics;
        private Vector3 horizontal;
        private float vertical;
        private Vector3 previousVelocity;
        private Vector3 smoothedAcceleration;
        private float previousYaw;
        private float yawRate;
        private bool wasGrounded = true;
        private float landingImpact;
        private Vector2 lookVelocity;
        private Vector2 lookAcceleration;
        private float pitch;
        private float lookYaw;

        private Vector3 achievedHorizontal;
        private bool stableGrounded;
        /// <summary>Upper bound on the sneak/crawl speed in m/s from an animation runtime that sets how fast its
        /// limbs can carry the body (UHPA CrawlSpeedCap). Infinity (the default) leaves the speed alone.</summary>
        public float ExternalSpeedCap { get; set; } = float.PositiveInfinity;

        // ---- Context action (Space): the animation bridge decides between mantle, vault and jump. ----
        /// <summary>While true Space no longer jumps by itself: each press is counted in <see cref="JumpPressCount"/> and
        /// whoever routes it (WatcherUhpaLocomotion) calls <see cref="TriggerJump"/> when it wants the jump.</summary>
        public bool JumpRouted { get; set; }
        /// <summary>Presses of the jump key that reached the mover (not while crawling, not while locked).</summary>
        public int JumpPressCount { get; private set; }
        /// <summary>Seconds between the jump request and the take-off while the animation crouches (UHPA JumpTakeoffSeconds).</summary>
        public float JumpTakeoffDelay { get; set; }
        /// <summary>True from <see cref="TriggerJump"/> until the body has left the ground (or the jump was dropped).</summary>
        public bool JumpPending => jumpDelayLeft >= 0f;
        public float GravityMagnitude => -gravity;
        private float jumpDelayLeft = -1f;
        private bool externalMotion;
        /// <summary>The traversal bridge moves the body itself (mantle, vault, approach to a ledge): the mover keeps
        /// reading the look but integrates no motion and does not touch the controller.</summary>
        public bool ExternalMotion
        {
            get => externalMotion;
            set { if (externalMotion && !value) resetRecoverySensors = true; externalMotion = value; }
        }
        /// <summary>Starts the jump: the body leaves the ground after <see cref="JumpTakeoffDelay"/> if it is still grounded.</summary>
        public void TriggerJump() => jumpDelayLeft = Mathf.Max(0f, JumpTakeoffDelay);
        public void CancelJump() => jumpDelayLeft = -1f;
        /// <summary>Hands the body back to the mover after an external move, carrying the given horizontal velocity.</summary>
        public void ResumeFrom(Vector3 horizontalVelocity)
        {
            horizontal = achievedHorizontal = Vector3.ProjectOnPlane(horizontalVelocity, Vector3.up);
            vertical = TerminalSpeed * Mathf.Clamp01(groundStickFactor);
            smoothedAcceleration = Vector3.zero;
            previousVelocity = achievedHorizontal + Vector3.up * vertical;
            previousYaw = transform.eulerAngles.y;
            yawRate = 0f;
            stableGrounded = true;
            wasGrounded = true;
            resetRecoverySensors = true;
            jumpDelayLeft = -1f;
        }
        /// <summary>Feet-first descent: the body faces uphill while the player still moves where they look (the move
        /// input is read in the gaze frame) and the body does not chase the gaze.</summary>
        public bool FeetFirst { get; set; }
        /// <summary>Turns the body about its vertical axis while the gaze stays where it was in the world.</summary>
        public void TurnBody(float degrees)
        {
            transform.Rotate(0f, degrees, 0f);
            lookYaw = Mathf.DeltaAngle(0f, lookYaw - degrees);
        }
        /// <summary>The move input of this frame in the body frame (x strafe, y forward), length 0 to 1. Zero while
        /// the player gives no move input, also while the body still coasts to a stop.</summary>
        public Vector2 MoveInput { get; private set; }
        public Vector3 WorldVelocity => achievedHorizontal + Vector3.up * vertical;
        public Vector3 Acceleration => smoothedAcceleration;
        public float VerticalSpeed => vertical;
        public bool IsGrounded => controller != null && (stableGrounded || controller.isGrounded);
        public Vector3 GroundNormal => Vector3.up;

        public Vector3 GroundPoint => controller != null
            ? CapsuleGround.Point(
                transform.position, controller.center,
                controller.height, controller.radius, controller.skinWidth)
            : transform.position;
        public float LandingImpact => landingImpact;
        public Vector3 Facing => transform.forward;
        public float YawRate => yawRate;
        public float Wrongness => wrongness;

        /// <summary>Camera pitch in degrees, positive looking down. The body never pitches —
        /// this is the camera's alone, published rather than written to a pivot so the camera
        /// stays the only thing that decides what to do with it.</summary>
        public float LookPitch => pitch;

        /// <summary>Degrees the gaze currently leads the body about the vertical, signed. The
        /// camera adds it to the body yaw; <c>HeadYawLook</c> turns the visible head by it, so
        /// other players see where this character is looking before the body commits.</summary>
        public float LookYaw => lookYaw;

        public bool RecoveryLookActive { get; private set; }
        public Quaternion RecoveryViewRotation => Quaternion.Euler(pitch, transform.eulerAngles.y + lookYaw, 0f);

        public void BeginRecoveryLook(Quaternion worldView)
        {
            Camera view = GetComponentInChildren<Camera>();
            var net = GetComponent<DarkFantasy.Net.NetPlayer>();
            if (Autopilot || view == null || !view.isActiveAndEnabled
                || (net != null && net.IsSpawned && !net.IsOwner)) return;
            lookYaw = Mathf.DeltaAngle(transform.eulerAngles.y, worldView.eulerAngles.y);
            pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, worldView.eulerAngles.x), -pitchLimit, pitchLimit);
            lookVelocity = lookAcceleration = Vector2.zero;
            RecoveryLookActive = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        /// <summary>After a ragdoll hand-over the camera hangs wherever the skull settled (often facing the ceiling or far to
        /// one side). The gaze is limited to the head's lead of the body, so the body is not hauled round to it while the
        /// crawl supports stay planted, and to a pitch that still reads as a view of the room; the eye camera's hand-over
        /// blend eases onto it.</summary>
        public void ConfineGazeAfterHandOver()
        {
            lookYaw = Mathf.Clamp(lookYaw, -headYawLimit, headYawLimit);
            pitch = Mathf.Clamp(pitch, -HandOverPitchUp, HandOverPitchDown);
        }
        private const float HandOverPitchUp = 30f, HandOverPitchDown = 60f;

        public void TickRecoveryLook(float deltaTime = -1f)
        {
            float dt = deltaTime >= 0f ? deltaTime : Time.deltaTime;
            if (!RecoveryLookActive || dt <= 0f || DarkFantasy.UI.GameplayInputGate.Blocks(this)) return;
            var net = GetComponent<DarkFantasy.Net.NetPlayer>();
            if (net != null && net.IsSpawned && !net.IsOwner) { EndRecoveryLook(); return; }
            if (!DarkFantasy.UI.GameplayInputGate.Blocks(this) && !DarkFantasy.UI.WindowRouter.BackConsumedThisFrame
                && Keyboard.current != null && Keyboard.current[Bindings.Back].wasPressedThisFrame)
            {
                Cursor.lockState = Cursor.lockState == CursorLockMode.Locked
                    ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
            }
            if (!DarkFantasy.UI.GameplayInputGate.Blocks(this)) Look(Mouse.current, Mathf.Min(dt, 1f / 30f));
        }

        public void ApplyRecoveryLookDelta(Vector2 mouseDelta, float deltaTime)
        {
            if (RecoveryLookActive && deltaTime > 0f && !DarkFantasy.UI.GameplayInputGate.Blocks(this))
                IntegrateLook(mouseDelta, Mathf.Min(deltaTime, 1f / 30f));
        }

        public void EndRecoveryLook()
        {
            RecoveryLookActive = false;
            lookVelocity = lookAcceleration = Vector2.zero;
        }


        /// <summary>
        /// Scripted input, replacing the devices while set — the bench's self-verification
        /// contract, kept on the player so the possessed body can still be driven and measured
        /// without a human at the keys. Move is body-local (x strafe, y forward); jump is
        /// consumed on read like a key press.
        /// </summary>
        public bool Autopilot { get; set; }
        public Vector2 AutoMove { get; set; }
        public float AutoTurn { get; set; }
        public bool AutoSprint { get; set; }
        public bool AutoJump { get; set; }

        /// <summary>The measured rig, for consumers that must size themselves off the body —
        /// PlayerHeadCamera derives the eye line from it rather than typing a height in.</summary>
        public RigMetrics Metrics => metrics;

        /// <summary>The ledge height the body steps onto without a jump while walking: the same rule the move uses every frame.</summary>
        public float RuntimeStepHeight
        {
            get
            {
                var body = controller != null ? controller : GetComponent<CharacterController>();
                float legLength = metrics.IsValid ? metrics.LegLength : .5f;
                return PlayerControllerMotion.StepHeight(legLength, stepHeightFactor, body != null ? body.height : 1.8f) * Mathf.Abs(transform.lossyScale.y);
            }
        }

        /// <summary>
        /// Measures the rig the way Awake does, for editor tools that read speeds off a prefab that never ran (its stored metrics may be
        /// empty, and then every speed falls back to a small default stride). Returns whether the measurement is valid.
        /// </summary>
        public bool MeasureForTools()
        {
            if (rigAnimator == null) rigAnimator = GetComponentInChildren<Animator>();
            if (rigSkin == null) rigSkin = GetComponentInChildren<SkinnedMeshRenderer>();
            metrics = RigMetrics.Measure(rigAnimator, rigSkin);
            return metrics.IsValid;
        }

        public float StrideLength => metrics.IsValid ? metrics.Scaled(strideFactor) : 0.36f;
        private Vector2 scenePace = Vector2.one;
        public float WalkSpeed => StrideLength * walkStridesPerSecond * scenePace.x * walkPaceMultiplier;
        public float SprintSpeed => StrideLength * sprintStridesPerSecond * scenePace.y;

        public void SetScenePace(Vector2 walkAndSprint) => scenePace = walkAndSprint;

        public float TakeoffSpeed =>
            Mathf.Sqrt((metrics.IsValid ? metrics.Height * jumpHeightFactor : 1.1f) * -2f * gravity);

        public float TerminalSpeed => StrideLength * terminalVelocityFactor;

        /// <summary>
        /// One number for "which way is this input, relative to the face": 1 with the facing,
        /// <paramref name="backwardFactor"/> against it, <paramref name="strafeFactor"/> square
        /// across, blended by direction in between. Pure so the rule is testable without a
        /// device; the blend is on the SPEED CAP, not the direction — input direction is the
        /// player's, untouched.
        /// </summary>
        public static float DirectionalSpeedFactor(
            Vector2 input, float backwardFactor, float strafeFactor)
        {
            if (input.sqrMagnitude < 1e-6f)
            {
                return 1f;
            }

            Vector2 direction = input.normalized;
            float forwardness = direction.y;
            float sideways = Mathf.Abs(direction.x);

            float foreAft = forwardness >= 0f
                ? 1f
                : Mathf.Clamp(backwardFactor, 0.3f, 1f);
            return Mathf.Lerp(foreAft, Mathf.Clamp(strafeFactor, 0.3f, 1f), sideways);
        }

        public void ConsumeLandingImpact()
        {
            landingImpact = 0f;
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            postureRig = GetComponent<ProceduralRig>();
            if (rigAnimator == null) rigAnimator = GetComponentInChildren<Animator>();
            if (rigSkin == null) rigSkin = GetComponentInChildren<SkinnedMeshRenderer>();
            metrics = RigMetrics.Measure(rigAnimator, rigSkin);
            previousYaw = transform.eulerAngles.y;
            controller.minMoveDistance = 0f;
        }

        private bool resetRecoverySensors;
        public void ResetMotionAfterRecovery()
        {
            horizontal = achievedHorizontal = Vector3.zero;
            stableGrounded = controller != null && controller.isGrounded;
            vertical = controller != null && controller.isGrounded
                ? TerminalSpeed * Mathf.Clamp01(groundStickFactor) : 0f;
            smoothedAcceleration = Vector3.zero;
            yawRate = 0f;
            previousYaw = transform.eulerAngles.y;
            previousVelocity = WorldVelocity;
            wasGrounded = controller != null && controller.isGrounded;
            landingImpact = 0f;
            resetRecoverySensors = true;
        }

        private bool ownsCursor;

        private void OnEnable()
        {
            Camera view = GetComponentInChildren<Camera>();
            var net = GetComponent<DarkFantasy.Net.NetPlayer>();
            ownsCursor = view != null && view.isActiveAndEnabled
                && (net == null || !net.IsSpawned || net.IsOwner);
            if (!ownsCursor) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void OnDisable()
        {
            var net = GetComponent<DarkFantasy.Net.NetPlayer>();
            if (ownsCursor && (net == null || !net.IsSpawned || net.IsOwner))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            ownsCursor = false;
        }

        private void Update()
        {
            // Same hitch floor as the bench: gravity integrates over dt, and one stalled frame
            // otherwise eats half a take-off. See DebugMover.Update.
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            if (dt <= 0f)
            {
                return;
            }

            var skeleton = GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            if (skeleton != null && !skeleton.HasHead)
            {
                ResetMotionAfterRecovery();
                return;
            }
            var crossControl = skeleton ? skeleton.Controls : null;
            Keyboard keyboard = Keyboard.current;
            Vector2 move = Vector2.zero;
            bool sprinting = false;
            bool jumpPressed = false;

            bool inputBlocked = DarkFantasy.UI.GameplayInputGate.Blocks(this);
            if (!inputBlocked && !DarkFantasy.UI.WindowRouter.BackConsumedThisFrame && !Autopilot && keyboard != null && keyboard[Bindings.Back].wasPressedThisFrame
                && DarkFantasy.Net.NetPlayer.Local == null && !DarkFantasy.Map.PlayerMapView.ConsumesEscape(this))
            {
                Cursor.lockState = Cursor.lockState == CursorLockMode.Locked
                    ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
            }

            if (postureRig?.SeatedHipHeight != null)
            {
                if (!inputBlocked) Look(Mouse.current,dt);
                else lookVelocity = lookAcceleration = Vector2.zero;
                float limited = Mathf.Clamp(lookYaw, -seatedYawLimit, seatedYawLimit);
                if (lookYaw != limited) lookVelocity.x = lookAcceleration.x = 0f;
                lookYaw = limited;
                return;
            }

            // Suppress intent only: braking, gravity and collisions continue below.
            if (inputBlocked)
            {
                AutoJump = false;
                lookVelocity = lookAcceleration = Vector2.zero;
            }
            else if (skeleton && skeleton.IsReviving)
            {
                // Keep the ritual anchored on the floor. Gaze is independent from body yaw.
                SetEventFocusLook(crossControl ? crossControl.ReferenceRotation(skeleton) : skeleton.SkullLook);
                AutoJump = false;
            }
            else if (crossControl)
            {
                if (crossControl.InputEnabled(skeleton) && keyboard != null)
                {
                    move = Vector2.ClampMagnitude(new Vector2((keyboard[Bindings.KeyFor(Bindings.Action.Right, Key.D)].isPressed ? 1f : 0f) - (keyboard[Bindings.KeyFor(Bindings.Action.Left, Key.A)].isPressed ? 1f : 0f),
                        (keyboard[Bindings.KeyFor(Bindings.Action.Forward, Key.W)].isPressed ? 1f : 0f) - (keyboard[Bindings.KeyFor(Bindings.Action.Backward, Key.S)].isPressed ? 1f : 0f)), 1f);
                    sprinting = keyboard[Bindings.KeyFor(Bindings.Action.Sprint, Key.LeftShift)].isPressed;
                    jumpPressed = keyboard[Bindings.KeyFor(Bindings.Action.Jump, Key.Space)].wasPressedThisFrame;
                }
                SetEventFocusLook(crossControl.ReferenceRotation(skeleton));
                if (crossControl.CanAct(skeleton)) CatchUpBody(move, dt);
                AutoJump = false;
            }
            else if (Autopilot)
            {
                move = Vector2.ClampMagnitude(AutoMove, 1f);
                transform.Rotate(0f, Mathf.Clamp(AutoTurn, -1f, 1f) * 220f * dt, 0f);
                sprinting = AutoSprint;
                jumpPressed = AutoJump;
                AutoJump = false;

                // The mouse ease is parked, not frozen: left holding its last manual velocity
                // it would replay a stale flick the frame the autopilot lets go, contaminating
                // the first post-autopilot probe samples with input given long ago.
                lookVelocity = Vector2.zero;
                lookAcceleration = Vector2.zero;
            }
            else if (!inputBlocked && keyboard != null)
            {
                if (keyboard.f3Key.wasPressedThisFrame)
                {
                    showDebugOverlay = !showDebugOverlay;
                }

                move = Vector2.ClampMagnitude(
                    new Vector2(
                        (keyboard[Bindings.KeyFor(Bindings.Action.Right, Key.D)].isPressed ? 1f : 0f) - (keyboard[Bindings.KeyFor(Bindings.Action.Left, Key.A)].isPressed ? 1f : 0f),
                        (keyboard[Bindings.KeyFor(Bindings.Action.Forward, Key.W)].isPressed ? 1f : 0f) - (keyboard[Bindings.KeyFor(Bindings.Action.Backward, Key.S)].isPressed ? 1f : 0f)),
                    1f);
                sprinting = keyboard[Bindings.KeyFor(Bindings.Action.Sprint, Key.LeftShift)].isPressed;
                jumpPressed = keyboard[Bindings.KeyFor(Bindings.Action.Jump, Key.Space)].wasPressedThisFrame;

                Look(Mouse.current, dt);
                CatchUpBody(move, dt);
            }

            MoveInput = move;
            if (inputBlocked)
            {
                lookVelocity = lookAcceleration = Vector2.zero;
                AutoJump = false;
            }
            if (stealthTarget == null) stealthTarget = GetComponent<DarkFantasy.Stealth.StealthTarget>();
            bool sneaking = stealthTarget != null && stealthTarget.SneakRequested;
            if (sneaking) { sprinting = false; jumpPressed = false; }
            if (jumpPressed) JumpPressCount++;
            if (JumpRouted) jumpPressed = false;
            if (externalMotion)
            {
                // The body belongs to the bridge: the gaze stays free within the head's lead, nothing else moves it.
                lookYaw = Mathf.Clamp(lookYaw, -headYawLimit, headYawLimit);
                previousYaw = transform.eulerAngles.y;
                yawRate = 0f;
                jumpDelayLeft = -1f;
                return;
            }
            float speedScale = DirectionalSpeedFactor(move, backwardSpeedFactor, strafeSpeedFactor)
                * (sneaking ? stealthTarget.MovementMultiplier : 1f);
            Vector3 wishDirection = crossControl
                ? Quaternion.Euler(0f, crossControl.ReferenceRotation(skeleton).eulerAngles.y, 0f) * new Vector3(move.x, 0f, move.y)
                : FeetFirst ? Quaternion.Euler(0f, transform.eulerAngles.y + lookYaw, 0f) * new Vector3(move.x, 0f, move.y)
                : transform.right * move.x + transform.forward * move.y;
            Vector3 wanted = wishDirection * (speedScale * (sprinting ? SprintSpeed : WalkSpeed));
            if (stealthTarget != null && stealthTarget.Posture == DarkFantasy.Stealth.LowPosture.Crawl
                && ExternalSpeedCap < wanted.magnitude)
                wanted = wanted.normalized * WatcherUhpaLocomotion.ClampSpeed(wanted.magnitude, ExternalSpeedCap);
            // Three regimes, not two: no input brakes, input along the motion accelerates, and
            // input AWAY from the motion — the strafe flip — gets its own, much harder steering.
            // With only the plain acceleration the flip spent 0.45-0.7 s sliding the old way
            // while the gait already stepped the new way, which is the "дрифт" of the
            // seventeenth play test. By DIRECTION, not by raw dot: a W+A to W+D flip keeps the
            // shared forward component, its plain dot stays positive, and the eighteenth play
            // test found exactly that diagonal still drifting. 0.7 is cos 45 — anything past a
            // 45-degree turn of intent counts as a reversal.
            float steering;
            if (move.sqrMagnitude <= 1e-4f)
            {
                steering = decelerationFactor;
            }
            else if (horizontal.sqrMagnitude > 0.25f
                     && Vector3.Dot(horizontal.normalized, wanted.normalized) < 0.7f)
            {
                steering = reversalFactor;
            }
            else
            {
                steering = accelerationFactor;
            }

            horizontal = Vector3.MoveTowards(horizontal, wanted, StrideLength * steering * dt);

            bool groundedBefore = IsGrounded;
            if (groundedBefore && vertical < 0f)
            {
                // Seating bias, rig-sized — see DebugMover.groundStickFactor for what a human
                // constant here does to LandingImpact on a 0.52 m leg.
                vertical = TerminalSpeed * Mathf.Clamp01(groundStickFactor);
            }

            if (jumpDelayLeft >= 0f)
            {
                // A routed jump crouches first; the body leaves the ground when the delay is over. If the body runs off an edge during
                // that crouch it takes off at once: the press came while the feet were on the ground, so a jump "from the very edge" at a
                // run is not lost to the animation's wind-up (found by an automated playthrough of the castle jump lesson, 16 Nov 2026).
                jumpDelayLeft -= dt;
                bool ranOffTheEdge = !groundedBefore && vertical <= 0f;
                if (ranOffTheEdge || jumpDelayLeft < 1e-5f)
                {
                    jumpDelayLeft = -1f;
                    if (groundedBefore || ranOffTheEdge)
                    {
                        float apex = metrics.IsValid ? metrics.Height * jumpHeightFactor : 1.1f;
                        vertical = Mathf.Sqrt(apex * -2f * gravity);
                    }
                }
            }
            else if (jumpPressed && groundedBefore)
            {
                float apex = metrics.IsValid ? metrics.Height * jumpHeightFactor : 1.1f;
                vertical = Mathf.Sqrt(apex * -2f * gravity);
            }

            vertical += gravity * dt;

            Vector3 velocity = horizontal + Vector3.up * vertical;
            float verticalBeforeMove = vertical;
            float legLength = metrics.IsValid ? metrics.LegLength : .5f;
            boundaryPushDirection = wishDirection;
            var motion = PlayerControllerMotion.Move(controller, velocity, dt,
                PlayerControllerMotion.StepHeight(legLength, stepHeightFactor, controller.height),
                groundSnapDistance, groundedBefore);
            boundaryPushDirection = Vector3.zero;
            stableGrounded = motion.Grounded;
            achievedHorizontal = Vector3.ProjectOnPlane(motion.Velocity, Vector3.up);
            if ((motion.Collisions & CollisionFlags.Above) != 0 && vertical > 0f) vertical = 0f;
            // A blocked player must not keep feeding a running gait to planted feet/camera.
            velocity = achievedHorizontal + Vector3.up * vertical;

            // Smoothed for the same reason as the bench: raw per-frame differences of a
            // CharacterController velocity spike on every step edge and slam the springs.
            Vector3 raw = resetRecoverySensors ? Vector3.zero : (velocity - previousVelocity) / dt;
            smoothedAcceleration = Vector3.Lerp(smoothedAcceleration, raw, 1f - Mathf.Exp(-dt / 0.05f));
            previousVelocity = velocity;

            float yaw = transform.eulerAngles.y;
            yawRate = resetRecoverySensors ? 0f : Mathf.DeltaAngle(previousYaw, yaw) * Mathf.Deg2Rad / dt;
            previousYaw = yaw;
            resetRecoverySensors = false;

            bool groundedNow = IsGrounded;
            if (groundedNow && !wasGrounded)
            {
                landingImpact = Mathf.Abs(verticalBeforeMove);
            }

            wasGrounded = groundedNow;
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            // Controller.Move also reports ground snap and residual motion after input is released.
            if (Vector3.Dot(boundaryPushDirection, hit.normal) >= -.08f) return;
            if (hit.collider.TryGetComponent<DarkFantasy.Rendering.MagicalBoundaryContact>(out var boundary)
                && boundary.isActiveAndEnabled)
                boundary.ShowContact(hit);
        }

        /// <summary>
        /// The body chasing the gaze. Moving, it always turns toward where the player looks —
        /// you walk where you face, with the carcass trailing the eyes by a beat. Standing, the
        /// head alone scans up to <see cref="headYawLimit"/>; only past it is the body dragged
        /// along, and it stops the moment the gaze is back on the limit — the classic
        /// look-then-turn, at the character turn speed.
        /// </summary>
        private void CatchUpBody(Vector2 move, float dt)
        {
            if (FeetFirst) return;
            bool moving = move.sqrMagnitude > 1e-4f;
            float target = moving ? 0f : Mathf.Sign(lookYaw) * Mathf.Max(headYawLimit, 0f);
            if (!moving && Mathf.Abs(lookYaw) <= headYawLimit)
            {
                return;
            }

            float chased = Mathf.MoveTowards(lookYaw, target, Mathf.Max(bodyCatchUpSpeed, 0f) * dt);
            transform.Rotate(0f, lookYaw - chased, 0f);
            lookYaw = chased;
        }

        private DarkFantasy.Items.ItemHands placementHands;
        private void Look(Mouse mouse, float dt)
        {
            if (placementHands == null) placementHands = GetComponent<DarkFantasy.Items.ItemHands>();
            if (placementHands != null && placementHands.IsRotatingHeavyPlacement)
            {
                lookVelocity = Vector2.zero; lookAcceleration = Vector2.zero;
                return;
            }
            bool accepting = mouse != null && Cursor.lockState == CursorLockMode.Locked;
            IntegrateLook(accepting ? mouse.delta.ReadValue() : Vector2.zero, dt);
        }

        public void SetEventFocusLook(Quaternion worldView)
        {
            lookYaw = Mathf.DeltaAngle(transform.eulerAngles.y, worldView.eulerAngles.y);
            pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, worldView.eulerAngles.x), -pitchLimit, pitchLimit);
            lookVelocity = lookAcceleration = Vector2.zero;
        }

        private void IntegrateLook(Vector2 mouseDelta, float dt)
        {
            // Shared by normal and recovery input, including the same sensitivity and easing.
            Vector2 targetVelocity = (mouseDelta * lookSensitivity) / dt;

            float smoothing = targetVelocity.sqrMagnitude > lookVelocity.sqrMagnitude
                ? lookResponseTime
                : lookGlideTime;
            lookVelocity = Vector2.SmoothDamp(
                lookVelocity, targetVelocity, ref lookAcceleration,
                Mathf.Max(smoothing, 1e-4f), Mathf.Infinity, dt);

            if (lookVelocity.sqrMagnitude < 0.25f)
            {
                lookVelocity = Vector2.zero;
                lookAcceleration = Vector2.zero;
                return;
            }

            Vector2 step = lookVelocity * dt;
            // The mouse turns the GAZE, never the body directly. The body is dragged along by
            // CatchUpBody — the character looks first and hauls the carcass after.
            lookYaw += step.x;

            float previousPitch = pitch;
            pitch = Mathf.Clamp(pitch - step.y, -pitchLimit, pitchLimit);
            if (!Mathf.Approximately(pitch, previousPitch - step.y))
            {
                lookVelocity.y = 0f;
                lookAcceleration.y = 0f;
            }
        }

        private void OnGUI()
        {
            if (!showDebugOverlay)
            {
                return;
            }

            GUI.Box(new Rect(10f, 10f, 280f, 88f), "Player body (F3 to hide)");
            GUI.Label(new Rect(20f, 32f, 280f, 20f),
                $"speed {new Vector3(horizontal.x, 0f, horizontal.z).magnitude:F2} m/s  walk {WalkSpeed:F2}  sprint {SprintSpeed:F2}");
            GUI.Label(new Rect(20f, 50f, 280f, 20f),
                $"vertical {vertical:F2}  grounded {IsGrounded}");
            GUI.Label(new Rect(20f, 68f, 280f, 20f),
                $"pitch {pitch:F0}  fps {1f / Mathf.Max(Time.deltaTime, 1e-4f):F0}");
        }
    }
}
