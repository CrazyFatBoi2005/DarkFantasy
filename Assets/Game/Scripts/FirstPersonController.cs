using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy
{
    /// <summary>
    /// First-person controller with coyote time, jump buffering and variable jump height.
    /// Sprint is a grounded decision: the horizontal speed cap is latched when the feet leave
    /// the floor, so holding shift mid-air cannot add momentum you did not jump with.
    /// Reads devices directly instead of an .inputactions asset — one less file to keep in sync.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Move")]
        [SerializeField] private float walkSpeed = 2.8f;
        [SerializeField] private float sprintSpeed = 5f;
        [SerializeField] private float groundAcceleration = 22f;
        [SerializeField] private float groundDeceleration = 18f;
        [SerializeField] private float airAcceleration = 8f;

        [Header("Jump")]
        [SerializeField] private float jumpHeight = 1.1f;
        [SerializeField] private float gravity = -14f;
        [SerializeField] private float fallGravityMultiplier = 1.35f;
        [SerializeField] private float terminalVelocity = -24f;
        [SerializeField] private float coyoteTime = 0.12f;
        [SerializeField] private float jumpBufferTime = 0.12f;

        [Header("Look")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private float lookSensitivity = 0.08f;
        [SerializeField] private float pitchLimit = 85f;
        [Tooltip("Time to reach the mouse speed. Higher means a softer start of the turn.")]
        [SerializeField] private float lookResponseTime = 0.018f;
        [Tooltip("Time the camera keeps gliding after the mouse stops.")]
        [SerializeField] private float lookGlideTime = 0.05f;
        [Tooltip("How long the camera takes to catch up after the capsule snaps up a step.")]
        [SerializeField] private float stepSmoothTime = 0.09f;
        [Tooltip("Vertical jump in one frame that counts as a step rather than a slope.")]
        [SerializeField] private float stepSmoothThreshold = 0.05f;

        [Header("Debug")]
        [SerializeField] private bool showDebugOverlay = true;

        private CharacterController controller;
        private Vector2 lookVelocity;
        private Vector2 lookAcceleration;
        private float pitch;
        private float verticalVelocity;
        private Vector3 horizontalVelocity;
        private float coyoteTimer;
        private float jumpBufferTimer;
        private float airSpeedCap;
        private bool isGrounded;
        private float cameraStepOffset;
        private float cameraBaseHeight;
        private Vector3 takeoffPosition;
        private float takeoffHeight;
        private float apexHeight;
        private float airTimer;
        private float lastAirTime;
        private float lastApexHeight;
        private float lastAirDistance;
        private float lastLandingSpeed;

        public bool IsGrounded => isGrounded;
        public float HorizontalSpeed => horizontalVelocity.magnitude;

        /// <summary>
        /// Speed the controller steers toward. On the ground shift picks walk or sprint; in the
        /// air the latched cap wins, so a sprint jump keeps its momentum and a walk jump cannot
        /// gain any. Pure function so the rule is testable without an input device.
        /// </summary>
        public static float ResolveTargetSpeed(
            bool grounded, bool sprinting, float walkSpeed, float sprintSpeed, float airSpeedCap)
        {
            if (grounded)
            {
                return sprinting ? sprintSpeed : walkSpeed;
            }

            return airSpeedCap;
        }

        /// <summary>Cap latched while grounded: never below walk speed, never above what is carried.</summary>
        public static float ResolveAirSpeedCap(float walkSpeed, float currentSpeed)
        {
            return Mathf.Max(walkSpeed, currentSpeed);
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (cameraPivot == null && Camera.main != null)
            {
                cameraPivot = Camera.main.transform;
            }

            airSpeedCap = walkSpeed;
            if (cameraPivot != null)
            {
                cameraBaseHeight = cameraPivot.localPosition.y;
            }
        }

        private void OnEnable()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            bool inputBlocked = DarkFantasy.UI.GameplayInputGate.Blocks(this);
            if (!inputBlocked && !DarkFantasy.UI.WindowRouter.BackConsumedThisFrame && keyboard.escapeKey.wasPressedThisFrame
                && !DarkFantasy.Map.PlayerMapView.ConsumesEscape(this))
            {
                Cursor.lockState = Cursor.lockState == CursorLockMode.Locked
                    ? CursorLockMode.None
                    : CursorLockMode.Locked;
                Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
            }

            if (keyboard.f3Key.wasPressedThisFrame)
            {
                showDebugOverlay = !showDebugOverlay;
            }

            if (!inputBlocked) Look(Mouse.current);
            else lookVelocity = lookAcceleration = Vector2.zero;
            Move(keyboard);
        }

        private DarkFantasy.Items.ItemHands placementHands;
        public void SetEventFocusLook(Quaternion worldView)
        {
            transform.rotation = Quaternion.Euler(0f, worldView.eulerAngles.y, 0f);
            pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, worldView.eulerAngles.x), -pitchLimit, pitchLimit);
            lookVelocity = lookAcceleration = Vector2.zero;
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void Look(Mouse mouse)
        {
            if (placementHands == null) placementHands = GetComponent<DarkFantasy.Items.ItemHands>();
            if (placementHands != null && placementHands.IsRotatingHeavyPlacement)
            {
                lookVelocity = Vector2.zero; lookAcceleration = Vector2.zero;
                return;
            }
            if (cameraPivot == null)
            {
                return;
            }

            float deltaTime = Mathf.Max(Time.deltaTime, 1e-4f);
            bool accepting = mouse != null && Cursor.lockState == CursorLockMode.Locked;

            // Raw mouse delta is per-frame degrees; as a velocity it can be eased, which is what
            // gives the turn a soft start and a short glide once the hand stops.
            Vector2 targetVelocity = accepting
                ? (mouse.delta.ReadValue() * lookSensitivity) / deltaTime
                : Vector2.zero;

            float smoothing = targetVelocity.sqrMagnitude > lookVelocity.sqrMagnitude
                ? lookResponseTime
                : lookGlideTime;
            lookVelocity = Vector2.SmoothDamp(
                lookVelocity, targetVelocity, ref lookAcceleration, Mathf.Max(smoothing, 1e-4f), Mathf.Infinity, deltaTime);

            if (lookVelocity.sqrMagnitude < 0.25f)
            {
                lookVelocity = Vector2.zero;
                lookAcceleration = Vector2.zero;
                return;
            }

            Vector2 step = lookVelocity * deltaTime;
            transform.Rotate(Vector3.up, step.x, Space.Self);

            float previousPitch = pitch;
            pitch = Mathf.Clamp(pitch - step.y, -pitchLimit, pitchLimit);
            if (!Mathf.Approximately(pitch, previousPitch - step.y))
            {
                // Hit the pitch limit: kill the vertical glide so it does not press into the clamp.
                lookVelocity.y = 0f;
                lookAcceleration.y = 0f;
            }

            cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void Move(Keyboard keyboard)
        {
            float deltaTime = Time.deltaTime;
            isGrounded = controller.isGrounded;

            bool inputBlocked = DarkFantasy.UI.GameplayInputGate.Blocks(this);
            Vector2 input = inputBlocked ? Vector2.zero : new Vector2(
                (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));
            input = DarkFantasy.UI.GameplayInputGate.Blocks(this) ? Vector2.zero : Vector2.ClampMagnitude(input, 1f);
            Vector3 wishDirection = (transform.right * input.x) + (transform.forward * input.y);

            UpdateTimers(keyboard, deltaTime);
            if (inputBlocked) jumpBufferTimer = 0f;

            // Sprint is decided on the ground only. Leaving the floor latches the cap at the
            // speed actually carried into the jump, so shift in mid-air changes nothing.
            float targetSpeed = ResolveTargetSpeed(
                isGrounded, !inputBlocked && keyboard.leftShiftKey.isPressed, walkSpeed, sprintSpeed, airSpeedCap);
            if (isGrounded)
            {
                airSpeedCap = ResolveAirSpeedCap(walkSpeed, horizontalVelocity.magnitude);
            }

            bool hasInput = input.sqrMagnitude > 0.001f;
            if (isGrounded || hasInput)
            {
                Vector3 targetVelocity = wishDirection * targetSpeed;
                float acceleration = isGrounded
                    ? (hasInput ? groundAcceleration : groundDeceleration)
                    : airAcceleration;

                horizontalVelocity = Vector3.MoveTowards(
                    horizontalVelocity, targetVelocity, acceleration * deltaTime);
            }

            // Air control steers the momentum but never inflates it, and there is no air drag:
            // letting go of the keys mid-jump keeps the arc you launched with.
            if (!isGrounded && horizontalVelocity.magnitude > airSpeedCap)
            {
                horizontalVelocity = horizontalVelocity.normalized * airSpeedCap;
            }

            bool wasGrounded = isGrounded;
            ApplyVertical(deltaTime);

            Vector3 motion = horizontalVelocity;
            motion.y = verticalVelocity;
            float heightBeforeMove = transform.position.y;
            controller.Move(motion * deltaTime);
            SmoothStepUp(transform.position.y - heightBeforeMove, deltaTime);

            // Second half of the gravity step. Splitting it around the move keeps the arc
            // frame-rate independent; a single full step makes the apex drift with fps.
            if (!isGrounded)
            {
                verticalVelocity += gravity * CurrentGravityScale() * deltaTime * 0.5f;
                verticalVelocity = Mathf.Max(verticalVelocity, terminalVelocity);
            }

            TrackJumpTelemetry(wasGrounded, deltaTime);
        }

        /// <summary>
        /// CharacterController resolves a step by teleporting the capsule up within one frame,
        /// which the eyes read as a jolt. The body keeps the snap; the camera is offset down by
        /// the same amount and eases back, so the climb reads as a smooth rise.
        /// </summary>
        private void SmoothStepUp(float verticalDelta, float deltaTime)
        {
            if (cameraPivot == null)
            {
                return;
            }

            bool steppedUp = controller.isGrounded
                && verticalVelocity <= 0f
                && verticalDelta > stepSmoothThreshold;
            if (steppedUp)
            {
                cameraStepOffset = Mathf.Min(
                    cameraStepOffset + verticalDelta, controller.stepOffset + 0.1f);
            }

            if (cameraStepOffset > 0f)
            {
                // Exponential decay keeps the catch-up frame-rate independent.
                cameraStepOffset *= Mathf.Exp(-deltaTime / Mathf.Max(stepSmoothTime, 1e-3f));
                if (cameraStepOffset < 0.001f)
                {
                    cameraStepOffset = 0f;
                }
            }

            Vector3 pivotPosition = cameraPivot.localPosition;
            pivotPosition.y = cameraBaseHeight - cameraStepOffset;
            cameraPivot.localPosition = pivotPosition;
        }

        private float CurrentGravityScale()
        {
            return verticalVelocity < 0f ? fallGravityMultiplier : 1f;
        }

        private void TrackJumpTelemetry(bool wasGrounded, float deltaTime)
        {
            bool grounded = controller.isGrounded;

            if (!wasGrounded && grounded)
            {
                lastAirTime = airTimer;
                lastApexHeight = apexHeight - takeoffHeight;
                lastAirDistance = Vector3.Distance(
                    new Vector3(takeoffPosition.x, 0f, takeoffPosition.z),
                    new Vector3(transform.position.x, 0f, transform.position.z));
                lastLandingSpeed = horizontalVelocity.magnitude;
                airTimer = 0f;
                return;
            }

            if (grounded)
            {
                takeoffPosition = transform.position;
                takeoffHeight = transform.position.y;
                apexHeight = transform.position.y;
                airTimer = 0f;
                return;
            }

            airTimer += deltaTime;
            apexHeight = Mathf.Max(apexHeight, transform.position.y);
        }

        private void UpdateTimers(Keyboard keyboard, float deltaTime)
        {
            coyoteTimer = isGrounded ? coyoteTime : coyoteTimer - deltaTime;

            if (DarkFantasy.UI.GameplayInputGate.Blocks(this)) { jumpBufferTimer = 0f; return; }
            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                jumpBufferTimer = jumpBufferTime;
            }
            else
            {
                jumpBufferTimer -= deltaTime;
            }
        }

        private void ApplyVertical(float deltaTime)
        {
            if (isGrounded && verticalVelocity <= 0f)
            {
                // Small downward bias keeps isGrounded stable on slopes and step edges.
                verticalVelocity = -2f;
            }

            if (jumpBufferTimer > 0f && coyoteTimer > 0f)
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
                isGrounded = false;
                airSpeedCap = Mathf.Max(walkSpeed, horizontalVelocity.magnitude);
            }
            else
            {
                // Jump height is fixed: the arc is committed at take-off and holding or
                // releasing the key mid-flight changes nothing. Falling stays faster than
                // rising so the apex does not feel floaty. Only half the gravity step happens
                // here — the other half runs after the move.
                verticalVelocity = Mathf.Max(
                    verticalVelocity + (gravity * CurrentGravityScale() * deltaTime * 0.5f),
                    terminalVelocity);
            }
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            // Without this the stored velocity keeps its full magnitude while the capsule is
            // pressed into a wall, and the moment the wall clears it is released at once —
            // reading as a sudden burst of speed. Projecting onto the surface keeps only the
            // component that actually moves the player, so sliding along a wall still works.
            if (Mathf.Abs(hit.normal.y) < 0.5f)
            {
                horizontalVelocity = Vector3.ProjectOnPlane(horizontalVelocity, hit.normal);
                return;
            }

            // Same idea vertically: stop climbing when the head hits something.
            if (hit.normal.y < -0.5f && verticalVelocity > 0f)
            {
                verticalVelocity = 0f;
            }
        }

        private void OnGUI()
        {
            if (!showDebugOverlay)
            {
                return;
            }

            const float width = 300f;
            const float height = 178f;
            GUI.Box(new Rect(10f, 10f, width, height), "Movement (F3 to hide)");
            GUI.Label(new Rect(20f, 32f, width, 20f),
                $"speed {horizontalVelocity.magnitude:F2} m/s   cap {airSpeedCap:F2}");
            GUI.Label(new Rect(20f, 50f, width, 20f),
                $"vertical {verticalVelocity:F2} m/s");
            GUI.Label(new Rect(20f, 68f, width, 20f),
                $"grounded {isGrounded}   coyote {Mathf.Max(0f, coyoteTimer):F2}");
            GUI.Label(new Rect(20f, 86f, width, 20f),
                $"jump buffer {Mathf.Max(0f, jumpBufferTimer):F2}");
            GUI.Label(new Rect(20f, 108f, width, 20f), "last jump:");
            GUI.Label(new Rect(20f, 126f, width, 20f),
                $"  apex {lastApexHeight:F2} m   air {lastAirTime:F2} s");
            GUI.Label(new Rect(20f, 144f, width, 20f),
                $"  distance {lastAirDistance:F2} m   landing {lastLandingSpeed:F2} m/s");
            GUI.Label(new Rect(20f, 162f, width, 20f),
                $"  fps {1f / Mathf.Max(Time.deltaTime, 1e-4f):F0}");
        }
    }
}
