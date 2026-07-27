using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// The one place bones are written. Order is fixed here rather than spread across several
    /// components' Update methods: a drifting write order produces every-other-frame jitter that
    /// reads as a physics bug and takes hours to find.
    ///
    /// Runs in LateUpdate so the Animator has already laid down whatever action clip is playing,
    /// and this writes over a finished pose.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class ProceduralRig : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private Animator animator;
        [SerializeField] private SkinnedMeshRenderer skin;
        [SerializeField] private MonoBehaviour sourceBehaviour;   // must implement ILocomotionSource
        [SerializeField] private LayerMask groundMask = ~0;

        [Header("Factors, never lengths")]
        [SerializeField] private float strideFactor = 0.7f;
        [SerializeField] private float arcFactor = 0.12f;
        [SerializeField] private float bobFactor = 0.1f;
        [SerializeField] private float swingDuty = 0.7f;
        [SerializeField] private float swingCeiling = 0.6f;
        [SerializeField] private float maxSlopeDegrees = 55f;

        /// <summary>Spec 12's <c>probeHeight = 0.5 x LegLength</c>.</summary>
        [Header("Ground probe")]
        [SerializeField] private float probeHeightFactor = 0.5f;

        /// <summary>Spec 12's <c>maxDrop = maxDropFactor x LegLength</c>, start 1.0. This is the
        /// appetite only: <c>FootPlanner.StepDownBudget</c> clamps it to what the chain plus the
        /// pelvis can actually follow the foot into, about <c>Scaled(0.47)</c> on this rig.</summary>
        [SerializeField] private float maxDropFactor = 1f;

        [Header("Hips")]
        [SerializeField] private float leanPerAcceleration = 1.2f;
        [SerializeField] private float maxLeanDegrees = 14f;
        [SerializeField] private float yawLagTime = 0.12f;
        [SerializeField] private float maxYawLagDegrees = 25f;
        [SerializeField] private float squatFactorPerImpact = 0.02f;
        [SerializeField] private float squatRecoveryTime = 0.25f;

        /// <summary>
        /// How far the pelvis may follow the lower foot down, as a factor of a rig length. One
        /// field feeding both solvers on purpose: <c>FootPlanner.StepDownBudget</c> sizes the holes
        /// it commits to out of this same number, and its own doc says what two different values
        /// cost — "pass the two different numbers and the planner commits to holes the hips refuse
        /// to descend into".
        /// </summary>
        [SerializeField] private float hipsDescentFactor = 0.4f;

        [Header("Springs")]
        [SerializeField] private SpringChain.BoneSpring[] springs;

        [Header("Zone weights")]
        [Range(0f, 1f)][SerializeField] private float legWeight = 1f;
        [Range(0f, 1f)][SerializeField] private float bodyWeight = 1f;

        [Header("Pose frequency")]
        [Tooltip("0 runs the pose live. See design/12 for what steps and what does not.")]
        [SerializeField] private int poseFps = 12;

        [Header("Debug")]
        [SerializeField] private bool drawGizmos = true;

        private ILocomotionSource source;
        private RigMetrics metrics;
        private readonly FootPlanner planner = new FootPlanner();
        private readonly HipsSolver hips = new HipsSolver();
        private readonly SpringChain chain = new SpringChain();
        private PoseClock clock;
        private FootTarget.GroundProbe probe;

        private Transform hipsBone;
        private Transform leftUpperLeg, leftLowerLeg, leftFoot;
        private Transform rightUpperLeg, rightLowerLeg, rightFoot;

        private Vector3 previousGround;
        private float stepPhase;
        private bool wasSuppressed;

        /// <summary>
        /// Wall time banked since the last <see cref="HipsSolver.Solve"/>, because that is what its
        /// <c>secondsSinceLastSolve</c> means and it is not <c>Time.deltaTime</c>: the solver is
        /// only invoked on <see cref="PoseClock"/> ticks, so handing it one render frame would run
        /// <c>yawLagTime</c> and <c>squatRecoveryTime</c> slow by the framerate ratio and the gait
        /// would feel different on a 144 Hz monitor. <see cref="SpringChain.Tick"/> is the opposite
        /// case — it banks time itself and must be given the raw frame delta every frame.
        /// </summary>
        private float sinceHipsSolve;

        private HipsSolver.Result heldHips;
        private float heldSway;
        private Vector3 heldLeftFoot, heldLeftNormal, heldRightFoot, heldRightNormal;

        public RigMetrics Metrics => metrics;

        private void Awake()
        {
            source = sourceBehaviour as ILocomotionSource;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (skin == null) skin = GetComponentInChildren<SkinnedMeshRenderer>();

            metrics = RigMetrics.Measure(animator, skin);
            clock = new PoseClock(poseFps);

            hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
            leftUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            leftLowerLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            rightLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);

            probe = ProbeGround;
            chain.Bind(springs);

            previousGround = GroundPlane();
            planner.Reset(previousGround, transform.forward, Vector3.up, metrics);
            heldLeftFoot = planner.Left.Position;
            heldRightFoot = planner.Right.Position;
            heldLeftNormal = Vector3.up;
            heldRightNormal = Vector3.up;
        }

        /// <summary>
        /// The ground plane under the character, in the same frame RigMetrics measured RootToSole:
        /// from <c>animator.transform</c>, not from this component's transform. The rig sits on a
        /// child of the mover, and this model's pivot is at the waist — 0.9264 m above the sole —
        /// so mixing the two frames buries the character by nearly a metre.
        /// </summary>
        private Vector3 GroundPlane()
        {
            Transform root = animator != null ? animator.transform : transform;
            return root.position - Vector3.up * metrics.RootToSole;
        }

        private bool ProbeGround(Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal)
        {
            RaycastHit hit;
            if (Physics.Raycast(from, Vector3.down, out hit, maxDistance, groundMask, QueryTriggerInteraction.Ignore))
            {
                point = hit.point;
                normal = hit.normal;
                return true;
            }

            point = Vector3.zero;
            normal = Vector3.up;
            return false;
        }

        private void LateUpdate()
        {
            if (source == null || !metrics.IsValid || hipsBone == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            sinceHipsSolve += dt;

            Vector3 ground = GroundPlane();
            Vector3 facing = source.Facing.sqrMagnitude > 1e-6f ? source.Facing.normalized : transform.forward;

            // Any world foot target that moves off the pose grid has to force a sample rather than
            // wait for the next 12 fps boundary — see FootPlanner.Stepped, which is already
            // outside RigMetrics.ReachLimit at walking pace by the time the boundary arrives, and
            // TwoBoneIk answers that by silently straightening the leg.
            bool offGrid = false;

            bool suppressed = legWeight <= 0.001f;
            if (wasSuppressed && !suppressed)
            {
                // Coming back from a full-body clip. The planted positions and the spring
                // velocities describe a pose that no longer exists; resuming from them makes the
                // first step after standing up kick backwards.
                planner.Reset(ground, facing, Vector3.up, metrics);
                hips.Reset();
                chain.ResetMotion();
                heldLeftFoot = planner.Left.Position;
                heldRightFoot = planner.Right.Position;
                offGrid = true;
            }

            wasSuppressed = suppressed;

            float horizontalDisplacement = Vector3.ProjectOnPlane(ground - previousGround, Vector3.up).magnitude;
            previousGround = ground;

            WrongnessProfile wrongness = Wrongness.Evaluate(source.Wrongness);
            float strideLength = metrics.Scaled(strideFactor);
            float stepInterval = StridePhase.StepInterval(strideLength);

            if (stepInterval > 0f)
            {
                stepPhase = Mathf.Repeat(stepPhase + horizontalDisplacement / stepInterval, 1f);
            }

            if (source.IsGrounded && !suppressed)
            {
                planner.Tick(
                    dt, ground, facing, Vector3.up,
                    horizontalDisplacement, source.YawRate,
                    strideLength, metrics.Scaled(arcFactor),
                    swingDuty, swingCeiling, maxSlopeDegrees,
                    probeHeightFactor, maxDropFactor, hipsDescentFactor,
                    metrics, wrongness, probe);

                // Read only on the frames the planner actually ran. Tick clears the flag on entry,
                // so nothing clears it while the character is airborne — left latched it would
                // force every frame of a jump off the grid and quietly turn the pose clock off.
                offGrid |= planner.Stepped;
            }

            // World foot targets and the hips' local offsets step on the pose grid; the IK solve and
            // the hips' tracking of the capsule do not. See design/12.
            bool tick = clock.Tick(Time.time, offGrid);
            if (tick)
            {
                heldLeftFoot = planner.Left.Position;
                heldLeftNormal = planner.Left.Normal;
                heldRightFoot = planner.Right.Position;
                heldRightNormal = planner.Right.Normal;

                heldHips = hips.Solve(
                    sinceHipsSolve,
                    heldLeftFoot.y - ground.y,
                    heldRightFoot.y - ground.y,
                    source.Acceleration, facing, source.LandingImpact,
                    stepPhase, strideLength, metrics, wrongness,
                    bobFactor, hipsDescentFactor,
                    leanPerAcceleration, maxLeanDegrees, yawLagTime, maxYawLagDegrees,
                    squatFactorPerImpact, squatRecoveryTime);

                // Acknowledged in the same branch that read it, which is half of the latch protocol
                // on ILocomotionSource.LandingImpact: consume outside this branch and every landing
                // that misses a tick is destroyed silently — four in five at 60 fps against a 12 fps
                // grid — and it reads afterwards as a squat that needs tuning.
                source.ConsumeLandingImpact();

                heldSway = HipsSolver.LateralSway(stepPhase, metrics, wrongness);
                sinceHipsSolve = 0f;
            }

            ApplyHips(ground, facing);
            ApplyLeg(leftUpperLeg, leftLowerLeg, leftFoot, heldLeftFoot, heldLeftNormal, facing);
            ApplyLeg(rightUpperLeg, rightLowerLeg, rightFoot, heldRightFoot, heldRightNormal, facing);

            chain.Tick(dt, springs, source.Acceleration, bodyWeight, tick);
        }

        private void ApplyHips(Vector3 ground, Vector3 facing)
        {
            Vector3 right = Vector3.Cross(Vector3.up, facing).normalized;

            Vector3 target = hipsBone.position;
            target.y = Mathf.Lerp(hipsBone.position.y, ground.y + heldHips.Height, legWeight);
            target += right * (heldSway * legWeight);
            hipsBone.position = target;

            // About the character's own right and forward, not world X and Z. Applied about world
            // axes the lean is only correct when the character faces +Z: at 90 degrees of yaw a
            // forward acceleration leans it sideways, and at 180 it leans backwards.
            Quaternion lean = Quaternion.AngleAxis(heldHips.Pitch * legWeight, right)
                              * Quaternion.AngleAxis(heldHips.Roll * legWeight, facing)
                              * Quaternion.AngleAxis(heldHips.YawLag * legWeight, Vector3.up);
            hipsBone.rotation = lean * hipsBone.rotation;
        }

        private void ApplyLeg(
            Transform upper, Transform lower, Transform foot,
            Vector3 footTarget, Vector3 footNormal, Vector3 facing)
        {
            if (upper == null || lower == null || foot == null || legWeight <= 0.001f)
            {
                return;
            }

            Vector3 mid, end;
            TwoBoneIk.Solve(upper.position, metrics.Thigh, metrics.Shin, footTarget, facing, out mid, out end);

            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, mid - upper.position) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(foot.position - lower.position, end - mid) * lower.rotation;
            foot.rotation = Quaternion.FromToRotation(foot.up, footNormal) * foot.rotation;
        }

        private void OnDrawGizmos()
        {
            if (!drawGizmos || !Application.isPlaying || !metrics.IsValid)
            {
                return;
            }

            Gizmos.color = planner.Left.Swinging ? Color.yellow : Color.green;
            Gizmos.DrawWireSphere(planner.Left.Position, metrics.Scaled(0.08f));
            Gizmos.color = planner.Right.Swinging ? Color.yellow : Color.green;
            Gizmos.DrawWireSphere(planner.Right.Position, metrics.Scaled(0.08f));

            Vector3 ground = GroundPlane();
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(ground, ground + Vector3.up * heldHips.Height);
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(ground, metrics.Scaled(0.04f));
        }
    }
}
