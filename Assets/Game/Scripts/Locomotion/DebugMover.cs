using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Test-bench driver, so the rig can be tuned without touching FirstPersonController or the
    /// camera. Delete once the rig moves to the real player.
    ///
    /// Speeds are strides per second times the rig's own stride length, not absolute m/s: this
    /// character's legs are 0.5191 m long and its usable fore-aft reach is about 0.18 m per half
    /// stride, so a human's 2.8 m/s would need roughly fifteen footfalls a second.
    ///
    /// That applies to <em>every</em> speed here, the grounded seating bias included. It is the
    /// one that looks harmless enough to type in and is not: it is reported verbatim through
    /// <see cref="VerticalSpeed"/> and <see cref="WorldVelocity"/> while the character stands
    /// still, so on this rig a human's -2 m/s reads as five times walk speed and 42% of terminal
    /// on a character that has not moved. See <see cref="groundStickFactor"/>.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class DebugMover : MonoBehaviour, ILocomotionSource
    {
        [Header("Test controls")]
        [Tooltip("Opt in only for the dedicated keyboard test bench. NPCs must not read player input.")]
        [SerializeField] private bool acceptKeyboardInput;

        [Header("Rig source")]
        [Tooltip("Same model the ProceduralRig drives. Used to size speed off the rig.")]
        [SerializeField] private Animator rigAnimator;
        [SerializeField] private SkinnedMeshRenderer rigSkin;

        [Header("Gait")]
        [SerializeField] private float strideFactor = 0.7f;

        /// <summary>
        /// Cadence, and it is the ONLY speed lever this rig has.
        ///
        /// Speed is stride times cadence. The stride is not free: at strideFactor 0.7 it is 0.363 m,
        /// and it cannot grow much because the half-stride is the horizontal leg of the reach
        /// triangle — push it out and the pelvis has to crouch to keep the foot inside ReachLimit.
        /// So a short-legged creature moves faster by stepping more often, not by reaching further.
        /// That is also what short-legged animals actually do.
        ///
        /// The first edition used 1.1 and 1.9, which are HUMAN cadences. On a human's 1.4 m stride
        /// 1.1 strides/s gives 1.5 m/s; on this rig's 0.363 m it gives 0.40 m/s, and the character
        /// took 4.5 seconds to cover its own height. The stride was correctly derived from the rig
        /// and the cadence was then borrowed from a species with legs twice as long.
        /// </summary>
        [SerializeField] private float walkStridesPerSecond = 2.6f;
        [SerializeField] private float sprintStridesPerSecond = 4.5f;

        [Tooltip("Speed multiplier while walking backwards. Nobody reverses at forward pace, and the planner's backward profile plants short — full speed against short plants is the torso sailing off its own feet.")]
        [Range(0.3f, 1f)]
        [SerializeField] private float backwardSpeedFactor = 0.7f;
        [SerializeField] private float accelerationFactor = 6f;
        [SerializeField] private float turnSpeed = 220f;

        // The jump numbers below are design/12's (jumpHeight 1.1, gravity -14) re-expressed as
        // factors of this rig, and they are deliberately not clamped against the leg's reach.
        // On this rig they give an apex of 0.6 * 1.8115 = 1.0869 m, a take-off of 5.517 m/s and
        // 0.788 s of hang time — 0.315 m of travel at walk, 0.544 m at sprint.
        //
        // None of that fits the legs, and it does not have to: ProceduralRig cannot tick the foot
        // planner up there — nothing to plant on — so it hangs the feet from the body instead
        // (FootPlanner.Hang, RestStance), and the rig rides the capsule through the whole 1.087 m
        // in its ordinary standing pose. Leaving the world targets on the take-off floor was the
        // alternative, and it is worse than out-of-range legs: the ground terms cancel exactly and
        // the entire mesh stays behind on that floor while the capsule flies.
        //
        // What is still missing is the shaping, not the attachment — design/12's airborne tuck and
        // reach, listed under the plan's "Known gap". Until those land the bench jump reads as the
        // character floating up and down in a standing pose, which is wrong-looking but bounded,
        // on-collider and inside the chain.
        [Header("Jump")]
        [Tooltip("Jump apex as a multiple of the character's own height.")]
        [SerializeField] private float jumpHeightFactor = 0.6f;
        [SerializeField] private float gravity = -14f;
        [SerializeField] private float terminalVelocityFactor = -13f;

        [Tooltip("Downward bias that keeps the controller seated on the ground, as a fraction of " +
                 "this rig's own terminal velocity — never a literal m/s. It leaves through the " +
                 "interface unchanged, and the spec's fall curve is reach = clamp01(verticalSpeed " +
                 "/ terminalVelocity), so this factor IS the leg extension the pose reads while " +
                 "the character stands motionless. 0.05 is one 60 Hz frame of gravity on this rig " +
                 "(0.236 m/s); gravity below adds a second frame on top of it, which is what " +
                 "actually presses the capsule down.")]
        [Range(0f, 1f)]
        [SerializeField] private float groundStickFactor = 0.05f;

        [Header("Feel")]
        [Range(0f, 1f)]
        [SerializeField] private float wrongness;

        private CharacterController controller;
        private RigMetrics metrics;
        private Vector3 horizontal;
        private float vertical;
        private Vector3 previousVelocity;
        private Vector3 smoothedAcceleration;
        private float previousYaw;
        private float yawRate;
        private bool wasGrounded = true;
        private float landingImpact;

        public Vector3 WorldVelocity => horizontal + Vector3.up * vertical;
        public Vector3 Acceleration => smoothedAcceleration;
        public float VerticalSpeed => vertical;
        public bool IsGrounded => controller != null && controller.isGrounded;
        public Vector3 GroundNormal => Vector3.up;

        /// <summary>
        /// Straight off the capsule, never off the model. See
        /// <see cref="ILocomotionSource.GroundPoint"/> and <see cref="CapsuleGround"/>: this is the
        /// thing that actually decides where the character stands, and the rig has no way to derive
        /// it from a mesh whose pivot sits at the waist.
        /// </summary>
        public Vector3 GroundPoint => controller != null
            ? CapsuleGround.Point(
                transform.position, controller.center,
                controller.height, controller.radius, controller.skinWidth)
            : transform.position;
        public float LandingImpact => landingImpact;
        public Vector3 Facing => transform.forward;
        public float YawRate => yawRate;
        public float Wrongness => wrongness;

        public void ConsumeLandingImpact()
        {
            landingImpact = 0f;
        }

        /// <summary>
        /// Scripted input, replacing the keyboard while set. Exists so the editor can drive the
        /// bench for self-verification — walk, reverse, turn, jump — and read the skeleton back,
        /// without a human at the keys. Cleared like the keyboard is: jump is consumed on read.
        /// </summary>
        public bool Autopilot { get; set; }
        public float AutoForward { get; set; }
        public float AutoTurn { get; set; }
        public bool AutoSprint { get; set; }
        public bool AutoJump { get; set; }

        public float StrideLength => metrics.IsValid ? metrics.Scaled(strideFactor) : 0.36f;
        public float WalkSpeed => StrideLength * walkStridesPerSecond;
        public float SprintSpeed => StrideLength * sprintStridesPerSecond;

        public float TakeoffSpeed =>
            Mathf.Sqrt((metrics.IsValid ? metrics.Height * jumpHeightFactor : 1.1f) * -2f * gravity);

        public float TerminalSpeed => StrideLength * terminalVelocityFactor;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (rigAnimator == null) rigAnimator = GetComponentInChildren<Animator>();
            if (rigSkin == null) rigSkin = GetComponentInChildren<SkinnedMeshRenderer>();
            metrics = RigMetrics.Measure(rigAnimator, rigSkin);
            previousYaw = transform.eulerAngles.y;
        }

        private void Update()
        {
            // Clamped, because gravity integrates over it. A single hitch frame — an asset load,
            // a GC spike, the editor stalling on a tool call — otherwise lands entirely on
            // whatever happens that frame: measured on the bench, a jump triggered on a 0.19 s
            // frame launched at 2.9 m/s instead of 5.5, because one bite of gravity ate half the
            // take-off before the first Move. A 30 Hz floor keeps a hitch to a visible slow-down
            // instead of a physics change.
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            if (dt <= 0f)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            float forward = 0f;
            float turn = 0f;
            bool sprinting = false;
            bool jumpPressed = false;

            if (Autopilot)
            {
                forward = Mathf.Clamp(AutoForward, -1f, 1f);
                turn = Mathf.Clamp(AutoTurn, -1f, 1f);
                sprinting = AutoSprint;
                jumpPressed = AutoJump;
                AutoJump = false;
            }
            else if (acceptKeyboardInput && keyboard != null)
            {
                if (keyboard.wKey.isPressed) forward += 1f;
                if (keyboard.sKey.isPressed) forward -= 1f;
                if (keyboard.dKey.isPressed) turn += 1f;
                if (keyboard.aKey.isPressed) turn -= 1f;
                sprinting = keyboard.leftShiftKey.isPressed;
                jumpPressed = keyboard.spaceKey.wasPressedThisFrame;
            }

            transform.Rotate(0f, turn * turnSpeed * dt, 0f);

            float speedScale = forward < 0f ? Mathf.Clamp(backwardSpeedFactor, 0.3f, 1f) : 1f;
            Vector3 wanted = transform.forward * (forward * speedScale * (sprinting ? SprintSpeed : WalkSpeed));
            horizontal = Vector3.MoveTowards(horizontal, wanted, StrideLength * accelerationFactor * dt);

            // Negative, and rig-sized: -4.724 m/s here against a human controller's -24.
            float terminal = StrideLength * terminalVelocityFactor;

            bool groundedBefore = controller.isGrounded;
            if (groundedBefore && vertical < 0f)
            {
                // Seating bias, not a fall. Sized off the rig for the reason in the class doc:
                // a stock -2 is 5.00x this character's walk speed and 42% of its terminal, and
                // every one-frame isGrounded flicker — a step edge, a slope crest — then latches
                // LandingImpact at 2.23 instead of 0.47, which HipsSolver turns into 2.3 cm of
                // pelvis drop on a 0.52 m leg from walking over a bump.
                vertical = terminal * Mathf.Clamp01(groundStickFactor);
            }

            if (jumpPressed && groundedBefore)
            {
                float apex = metrics.IsValid ? metrics.Height * jumpHeightFactor : 1.1f;
                vertical = Mathf.Sqrt(apex * -2f * gravity);
            }

            vertical = Mathf.Max(vertical + gravity * dt, terminal);

            Vector3 velocity = horizontal + Vector3.up * vertical;
            float verticalBeforeMove = vertical;
            controller.Move(velocity * dt);

            // Smoothed, because a raw per-frame difference of a CharacterController velocity spikes
            // hard on every step and ledge and would slam the springs.
            Vector3 raw = (velocity - previousVelocity) / dt;
            smoothedAcceleration = Vector3.Lerp(smoothedAcceleration, raw, 1f - Mathf.Exp(-dt / 0.05f));
            previousVelocity = velocity;

            float yaw = transform.eulerAngles.y;
            yawRate = Mathf.DeltaAngle(previousYaw, yaw) * Mathf.Deg2Rad / dt;
            previousYaw = yaw;

            bool groundedNow = controller.isGrounded;
            if (groundedNow && !wasGrounded)
            {
                landingImpact = Mathf.Abs(verticalBeforeMove);
            }

            wasGrounded = groundedNow;
        }
    }
}
