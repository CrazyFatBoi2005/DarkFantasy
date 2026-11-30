using DarkFantasy.Locomotion;
using UHPA.Gait;
using UnityEngine;

namespace DarkFantasy.Net
{
    /// <summary>
    /// Feeds <see cref="ProceduralRig"/> on a body this machine does NOT own. The owner's
    /// <see cref="PlayerBodyMover"/> is disabled on remote copies — it reads the local keyboard,
    /// so leaving it on would have every client walking every other client's zombie — which leaves
    /// the rig with a dead source and the character glides frozen in its last pose.
    ///
    /// Continuous movement comes from the replicated transform; crawl and mantle come from the owner.
    ///
    /// Samples after NGO interpolates remote transforms and before the character builds its pose.
    /// </summary>
    [DefaultExecutionOrder(-50)] // before ProceduralRig (100): fresh numbers, same frame
    public sealed class RemoteLocomotionSource : MonoBehaviour, ILocomotionSource
    {
        [SerializeField] private CharacterController controller;

        /// <summary>Matches PlayerBodyMover's own smoothing so a remote body reads like a local one.</summary>
        [SerializeField] private float accelerationSmoothing = 0.08f;

        /// <summary>Below this the body is treated as standing still; kills interpolation jitter.</summary>
        [SerializeField] private float speedDeadZone = 0.05f;

        [SerializeField] private float groundProbe = 0.35f;
        [SerializeField] private LayerMask groundMask = ~0;

        /// <summary>Copied from the owner's mover so the rig's wrongness profile matches. See design/12.</summary>
        [SerializeField, Range(0f, 1f)] private float wrongness = 1f;

        [SerializeField] private float takeoffSpeed = 3f;
        [SerializeField] private float terminalSpeed = -13f;

        private NetPlayer player;
        private WatcherUhpaLocomotion poseRig;
        private Transform cabin, previousCabin;
        private LiftRiderPose rider;
        private Vector3 supportDelta;
        private Vector3 previousCabinPosition;
        internal DarkFantasy.Stealth.LowPosture Posture => player != null ? player.Posture : DarkFantasy.Stealth.LowPosture.Standing;
        internal UHPAMantleCommand Mantle => player != null && player.IsSpawned ? player.RemoteMantle : default;

        private Vector3 previousPosition;
        private Vector3 velocity;
        private Vector3 previousVelocity;
        private Vector3 smoothedAcceleration;
        private float previousYaw;
        private float yawRate;
        private bool grounded = true;
        private Vector3 groundNormal = Vector3.up;

        public Vector3 WorldVelocity => velocity;
        public Vector3 Acceleration => smoothedAcceleration;
        public float VerticalSpeed => velocity.y;
        public bool IsGrounded => grounded;
        public Vector3 GroundNormal => groundNormal;

        public Vector3 GroundPoint => controller != null
            ? CapsuleGround.Point(
                transform.position, controller.center,
                controller.height, controller.radius, controller.skinWidth)
            : transform.position;

        // A remote body's landings are not events we can see without sending them, and a fake one
        // fired off a velocity sign flip squats on every interpolation hiccup. Report none.
        // ponytail: no landing squat on remote bodies. Send a one-shot RPC if it ever reads wrong.
        public float LandingImpact => 0f;
        public void ConsumeLandingImpact() { }

        public Vector3 Facing => transform.forward;
        public float YawRate => yawRate;
        public float Wrongness => wrongness;
        public float TakeoffSpeed => takeoffSpeed;
        public float TerminalSpeed => terminalSpeed;

        /// <summary>Called by <see cref="NetPlayer"/> so the remote gait matches the owner's tuning.</summary>
        public void Configure(float wrongnessValue, float takeoff, float terminal)
        {
            wrongness = wrongnessValue;
            takeoffSpeed = takeoff;
            terminalSpeed = terminal;
        }

        private void Awake()
        {
            player = GetComponent<NetPlayer>();
            poseRig = GetComponent<WatcherUhpaLocomotion>();
            if (controller == null) controller = GetComponent<CharacterController>();
        }

        private void OnEnable()
        {
            // Re-arming matters: this component is switched on the frame the object spawns, and a
            // stale previousPosition from the prefab origin reads as a 20 m/s teleport.
            previousPosition = transform.position;
            cabin = previousCabin = null;
            supportDelta = Vector3.zero;
            previousYaw = transform.eulerAngles.y;
            velocity = Vector3.zero;
            previousVelocity = Vector3.zero;
            smoothedAcceleration = Vector3.zero;
            yawRate = 0f;
        }

        // The clip Animator evaluates its foot IK before NGO's PreLateUpdate. Move its
        // reference frame as soon as the lift has moved, just like an owning passenger.
        private void Update()
        {
            cabin = null;
            supportDelta = Vector3.zero;
            if (!player || !player.IsSpawned || !player.TryGetLiftRider(out cabin, out rider)) return;
            AlignToLift();
            grounded = rider.Footing == LiftFooting.Standing;
            groundNormal = cabin.up;
            if (previousCabin == cabin)
            {
                supportDelta = cabin.position - previousCabinPosition;
                if (grounded && poseRig) poseRig.CarryBySupport(cabin, supportDelta);
            }
        }

        private void AlignToLift()
        {
            Vector3 position = transform.position;
            position.y = cabin.position.y + rider.HeightMillimetres * .001f;
            transform.position = position;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (cabin)
            {
                // NGO has just interpolated the world transform. Keep its horizontal
                // movement and facing, and present the rider on the current cabin floor.
                AlignToLift();
                previousCabinPosition = cabin.position;
            }
            Vector3 position = transform.position;
            Vector3 raw = (position - previousPosition - supportDelta) / dt;
            if (previousCabin != cabin) raw.y = 0f;
            previousCabin = cabin;
            previousPosition = position;
            if (raw.sqrMagnitude < speedDeadZone * speedDeadZone) raw = Vector3.zero;
            velocity = raw;

            Vector3 acceleration = (velocity - previousVelocity) / dt;
            previousVelocity = velocity;
            smoothedAcceleration = Vector3.Lerp(
                smoothedAcceleration, acceleration,
                accelerationSmoothing <= 0f ? 1f : Mathf.Clamp01(dt / accelerationSmoothing));

            float yaw = transform.eulerAngles.y;
            yawRate = Mathf.DeltaAngle(previousYaw, yaw) * Mathf.Deg2Rad / dt;
            previousYaw = yaw;

            if (!cabin) Probe();
        }

        private void Probe()
        {
            Vector3 from = GroundPoint + Vector3.up * groundProbe;
            if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, groundProbe * 2f,
                    groundMask, QueryTriggerInteraction.Ignore))
            {
                grounded = true;
                groundNormal = hit.normal;
                return;
            }

            grounded = false;
            groundNormal = Vector3.up;
        }
    }
}
