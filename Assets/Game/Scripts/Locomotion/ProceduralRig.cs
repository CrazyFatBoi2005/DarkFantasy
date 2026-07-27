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

        /// <summary>How close two rotations must be before one is taken to be the other — the same
        /// quarter-degree threshold <see cref="SpringChain"/> uses to recognise its own output.
        /// </summary>
        private const float SameRotationDot = 0.99999f;

        /// <summary>Squared distance under which two positions are taken to be the same. A
        /// hundredth of a millimetre: the only value this comparison ever has to recognise is one
        /// this component wrote itself, which comes back bit-exact.</summary>
        private const float SamePositionSqr = 1e-10f;

        /// <summary>
        /// The Hips bone's rest transform, captured before anything has posed the rig. Every write
        /// in <see cref="ApplyHips"/> is built from this and never from the bone's own previous
        /// output — <see cref="SpringChain"/> keeps its captured base rotation for exactly this
        /// reason, and the pelvis needs it more, because unlike the springs it has no MaxDegrees to
        /// stop it. design/12 has the Animator playing nothing during locomotion and the Task 15
        /// bench has no AnimatorController at all, so nothing resets this bone between frames: read
        /// it back and premultiply, and the bounded 25 degree yaw lag is applied on top of the
        /// already-lagged pose every LateUpdate — about 1500 deg/s of pelvis spin at 60 fps, inside
        /// one frame of holding a turn key — while the lateral sway, recomputed only on pose ticks
        /// but added every frame, walks the pelvis sideways with no bound at all.
        /// </summary>
        private Vector3 hipsRestLocalPosition;
        private Quaternion hipsRestLocalRotation;

        /// <summary>Last local transform <see cref="ApplyHips"/> wrote, so a partial
        /// <see cref="legWeight"/> can tell an incoming animated pose apart from this component's
        /// own previous output. Compared in local space because the bone's world transform
        /// legitimately moves with the mover every frame even when nothing has posed it.</summary>
        private Vector3 hipsLastLocalPosition;
        private Quaternion hipsLastLocalRotation;
        private bool hipsWritten;

        /// <summary>The sole normal of each Foot bone in that bone's own local frame, measured off
        /// the rig in <see cref="MeasureSoleAxis"/> rather than assumed to be local +Y.</summary>
        private Vector3 leftSoleAxis = Vector3.up;
        private Vector3 rightSoleAxis = Vector3.up;

        /// <summary>
        /// The rate the live <see cref="clock"/> was built at, so an inspector edit to
        /// <see cref="poseFps"/> takes effect without leaving play mode. <see cref="PoseClock"/>
        /// keeps its rate in a readonly field, so a new one is the only way to change it — and it
        /// has to be changeable while running: design/12 rests part of the case for the whole
        /// procedural approach on it ("квантизация — последний шаг пайплайна, один тумблер",
        /// "Спор «12 против 15» решается ползунком"), and Task 15's bench checklist ends with that
        /// exact comparison. With fast play mode on, a dead field does not even read as one — the
        /// tester would conclude 12 and 15 look identical.
        /// </summary>
        private int clockFps;

        private Vector3 previousGround;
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
            clockFps = poseFps;

            hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
            leftUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            leftLowerLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            rightLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);

            probe = ProbeGround;
            chain.Bind(springs);

            // Captured in the same breath as RigMetrics.Measure and for the same reason: this is
            // the bind pose, and it is the only frame in which either can be read.
            hipsRestLocalPosition = hipsBone != null ? hipsBone.localPosition : Vector3.zero;
            hipsRestLocalRotation = hipsBone != null ? hipsBone.localRotation : Quaternion.identity;
            hipsLastLocalPosition = hipsRestLocalPosition;
            hipsLastLocalRotation = hipsRestLocalRotation;
            hipsWritten = false;

            leftSoleAxis = MeasureSoleAxis(leftFoot);
            rightSoleAxis = MeasureSoleAxis(rightFoot);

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

        /// <summary>
        /// Which way is "up out of the sole" in a Foot bone's own local frame, measured off the rig
        /// in the bind pose instead of assumed.
        ///
        /// <c>foot.up</c> — the bone's local +Y — is a claim about what the exporter wrote, and
        /// nothing on this project records it: <see cref="RigMetrics"/> measures no foot axis,
        /// design/12 records none, and the rig has no toe bone to point one ("Носка нет" — the foot
        /// is a rigid plate placed by a single bone along the normal). A Blender bone points along
        /// +Y toward its child, so with no child the Foot bone as easily points forward or down the
        /// leg. Align the wrong axis with the ground normal and the foot is turned about 90 degrees
        /// — toe to the sky, or the sole through the floor — permanently, on flat ground, with
        /// nothing logged and no test able to see it, which wastes the whole ankle-height and
        /// normal-offset chain in <see cref="FootTarget.Resolve"/> that placed the plate.
        /// <see cref="SpringChain.BoneSpring.SwingLever"/> refuses the identical assumption.
        ///
        /// The rest pose stands the character with its soles flat, so in that pose the sole normal
        /// is the rig root's own up. Read from <c>animator.transform</c> rather than world up, the
        /// same frame <see cref="GroundPlane"/> and <see cref="RigMetrics.Measure"/> use, so a
        /// character placed tilted still measures its own soles rather than the world's.
        /// </summary>
        private Vector3 MeasureSoleAxis(Transform foot)
        {
            if (foot == null)
            {
                return Vector3.up;
            }

            Transform root = animator != null ? animator.transform : transform;
            Vector3 local = foot.InverseTransformDirection(root.up);
            return local.sqrMagnitude > 1e-8f ? local.normalized : Vector3.up;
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

            // poseFps is a live control, not a constructor argument — see clockFps. Rebuilding
            // rather than mutating also drops the spent-cell marker, which is in units of the old
            // rate: kept, it could read as "already sampled" against the new grid and swallow one
            // frame's sample.
            if (clockFps != poseFps)
            {
                clock = new PoseClock(poseFps);
                clockFps = poseFps;
            }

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

                // The planner's own accumulator, not a second one kept here. It is the only phase
                // the footfalls are actually on: it carries StridePhase.StepDistance's yaw term, so
                // turning on the spot moves it, and it is measured against the per-side scaled
                // interval the trigger uses rather than the unscaled stride. See
                // FootPlanner.GaitPhase for what the copy that used to live here got wrong.
                float stepPhase = planner.GaitPhase;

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
            ApplyLeg(leftUpperLeg, leftLowerLeg, leftFoot, leftSoleAxis, heldLeftFoot, heldLeftNormal, facing);
            ApplyLeg(rightUpperLeg, rightLowerLeg, rightFoot, rightSoleAxis, heldRightFoot, heldRightNormal, facing);

            chain.Tick(dt, springs, source.Acceleration, bodyWeight, tick);
        }

        private void ApplyHips(Vector3 ground, Vector3 facing)
        {
            if (legWeight <= 0.001f)
            {
                // Write nothing at all, rather than something that looks like nothing. This runs in
                // LateUpdate, after the Animator has laid down the clip pose, so at zero weight —
                // design/12's full-body clip taking the rig back — any write is that pose being
                // destroyed. Same rule as SpringChain.Tick's weight note.
                return;
            }

            // Rebase before writing. Both writes below are relative — the height blends against the
            // bone's current y and the lean premultiplies its current rotation — so with nothing
            // resetting the bone between frames they compound their own output: see
            // hipsRestLocalPosition. Restoring the rest pose first makes this frame's offsets
            // offsets from the rest pose, which is what they are meant to be, and it is the same
            // thing SpringChain does by building from baseRotation.
            //
            // Only when the bone still carries what was written last time, though. Under a partial
            // mask the incoming pose is the Animator's and is the legitimate other end of the
            // blend; overwriting it with the bind pose would be the clip being destroyed by the
            // back door.
            if (hipsWritten
                && (hipsBone.localPosition - hipsLastLocalPosition).sqrMagnitude < SamePositionSqr
                && Mathf.Abs(Quaternion.Dot(hipsBone.localRotation, hipsLastLocalRotation)) > SameRotationDot)
            {
                hipsBone.localPosition = hipsRestLocalPosition;
                hipsBone.localRotation = hipsRestLocalRotation;
            }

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

            hipsLastLocalPosition = hipsBone.localPosition;
            hipsLastLocalRotation = hipsBone.localRotation;
            hipsWritten = true;
        }

        private void ApplyLeg(
            Transform upper, Transform lower, Transform foot, Vector3 soleAxis,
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
            // The sole axis was measured off this rig's bind pose, never taken to be the bone's
            // local +Y — see MeasureSoleAxis. Corrective rather than additive, like the two lines
            // above it: once the sole lies on the normal, FromToRotation is the identity.
            foot.rotation = Quaternion.FromToRotation(foot.TransformDirection(soleAxis), footNormal) * foot.rotation;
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
