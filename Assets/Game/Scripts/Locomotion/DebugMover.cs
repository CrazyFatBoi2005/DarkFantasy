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
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class DebugMover : MonoBehaviour, ILocomotionSource
    {
        [Header("Rig source")]
        [Tooltip("Same model the ProceduralRig drives. Used to size speed off the rig.")]
        [SerializeField] private Animator rigAnimator;
        [SerializeField] private SkinnedMeshRenderer rigSkin;

        [Header("Gait")]
        [SerializeField] private float strideFactor = 0.7f;
        [SerializeField] private float walkStridesPerSecond = 1.1f;
        [SerializeField] private float sprintStridesPerSecond = 1.9f;
        [SerializeField] private float accelerationFactor = 6f;
        [SerializeField] private float turnSpeed = 220f;

        [Header("Jump")]
        [Tooltip("Jump apex as a multiple of the character's own height.")]
        [SerializeField] private float jumpHeightFactor = 0.6f;
        [SerializeField] private float gravity = -14f;
        [SerializeField] private float terminalVelocityFactor = -13f;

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
        public float LandingImpact => landingImpact;
        public Vector3 Facing => transform.forward;
        public float YawRate => yawRate;
        public float Wrongness => wrongness;

        public void ConsumeLandingImpact()
        {
            landingImpact = 0f;
        }

        public float StrideLength => metrics.IsValid ? metrics.Scaled(strideFactor) : 0.36f;
        public float WalkSpeed => StrideLength * walkStridesPerSecond;
        public float SprintSpeed => StrideLength * sprintStridesPerSecond;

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
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            float forward = 0f;
            float turn = 0f;
            bool sprinting = false;
            bool jumpPressed = false;

            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) forward += 1f;
                if (keyboard.sKey.isPressed) forward -= 1f;
                if (keyboard.dKey.isPressed) turn += 1f;
                if (keyboard.aKey.isPressed) turn -= 1f;
                sprinting = keyboard.leftShiftKey.isPressed;
                jumpPressed = keyboard.spaceKey.wasPressedThisFrame;
            }

            transform.Rotate(0f, turn * turnSpeed * dt, 0f);

            Vector3 wanted = transform.forward * (forward * (sprinting ? SprintSpeed : WalkSpeed));
            horizontal = Vector3.MoveTowards(horizontal, wanted, StrideLength * accelerationFactor * dt);

            bool groundedBefore = controller.isGrounded;
            if (groundedBefore && vertical < 0f)
            {
                vertical = -2f;
            }

            if (jumpPressed && groundedBefore)
            {
                float apex = metrics.IsValid ? metrics.Height * jumpHeightFactor : 1.1f;
                vertical = Mathf.Sqrt(apex * -2f * gravity);
            }

            float terminal = StrideLength * terminalVelocityFactor;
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
