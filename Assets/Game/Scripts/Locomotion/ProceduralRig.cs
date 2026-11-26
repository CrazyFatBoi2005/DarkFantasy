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

        [Header("Authored locomotion base")]
        [SerializeField] private AnimationClip walkingClip;
        [SerializeField] private AnimationClip runningClip;
        private HybridLocomotionPose locomotionPose;
        [Header("Sneaking — layered before foot IK")]
        [SerializeField, Range(0f, .4f)] private float sneakLowering = .38f;
        [SerializeField, Range(0f, 25f)] private float sneakTorsoLean = 24f;
        [SerializeField, Range(.1f, .8f)] private float sneakBlendSeconds = .4f;
        [SerializeField, Range(.5f, 1f)] private float sneakStrideScale = .72f;
        [SerializeField, Range(.2f, 1f)] private float sneakFootLiftScale = .45f;
        [SerializeField, Range(.3f, .65f)] private float crawlLowering = .5f;
        [SerializeField, Range(45f, 85f)] private float crawlPelvisPitch = 72f;
        [SerializeField, Range(0f, 35f)] private float crawlChestPitch = 18f;
        [SerializeField, Min(.01f)] private float crawlPalmLift = .035f;
        [SerializeField, Min(.1f)] private float crawlHandStepSeconds = .35f;
        private float sneakWeight, crawlWeight, crouchWeight;
        public float CrouchWeight => crouchWeight;
        private CrawlHands crawlHands;
        [SerializeField, HideInInspector] private Quaternion crawlHeadRest = Quaternion.identity;
        [SerializeField, Range(.02f,.3f)] private float crawlHeadResponse = .12f;
        private Quaternion crawlHeadShown;
        private bool crawlHeadSeeded;
        private DarkFantasy.Items.ItemHands crawlItems;
        public float CrawlWeight => crawlWeight;
        private DarkFantasy.Stealth.StealthTarget stealthTarget;
        public float SneakWeight => sneakWeight;
        private Vector3 momentumAcceleration;
        private float runningLean, turningLag, armMomentum, shoulderSwing, lateralGaitWeight, lateralLean;

        private PlayerBodyMover authoredMover;
        [SerializeField, Range(0f, .2f)] private float authoredBodySmoothTime = .09f;
        [SerializeField, Range(0f, 40f)] private float armSpreadDegrees = 18f;
        [Tooltip("Torso skin envelope beyond the shoulder joints, used to keep a carried item out of the body.")]
        [SerializeField, Range(1f, 2f)] private float carriedTorsoMargin = 1.5f;
        [Tooltip("Preferred soft elbow bend for the relaxed standing arm pose, selected from native Walking.")]
        [SerializeField, Range(0f, 60f)] private float idleElbowDegrees = 18f;
        private ArmPoseClearance leftArmClearance, rightArmClearance;
        private Transform leftUpperArm, rightUpperArm;
        public float AuthoredLocomotionWeight => locomotionPose != null ? locomotionPose.Weight : 0f;

        [Header("Factors, never lengths")]
        [SerializeField] private float strideFactor = 0.7f;
        [SerializeField] private float arcFactor = 0.12f;
        [SerializeField] private float swingDuty = 0.7f;
        [SerializeField] private float swingCeiling = 0.6f;

        [Tooltip("Fraction of the stride the foot lands AHEAD of the body; the rest trails. 0.5 is symmetric — and put the leading leg nearly horizontal on this rig.")]
        [Range(0.1f, 0.9f)]
        [SerializeField] private float plantBias = 0.4f;

        [Tooltip("Fraction of the stride the support must be BEHIND the torso before the trailing foot lifts. 0 lifts at the crossing; higher drags the trailing foot longer. Travel-relative, so walking backwards obeys the same rule.")]
        [Range(0f, 0.5f)]
        [SerializeField] private float crossMarginFactor = 0.15f;

        [Header("Reversing")]
        [Tooltip("Plant bias while travelling AGAINST the facing. A backwards walk keeps the feet near-under the body and releases the front foot early — mirror the forward profile and the torso sails off while the feet linger out front.")]
        [Range(0.1f, 0.9f)]
        [SerializeField] private float backwardPlantBias = 0.45f;

        [Tooltip("Cross margin while reversing. Small on purpose: dragging the support long reads right walking forward and wrong walking backwards.")]
        [Range(0f, 0.5f)]
        [SerializeField] private float backwardCrossMarginFactor = 0.05f;

        [Tooltip("Stride multiplier while reversing. The stride is a DISTANCE, so how far a foot lingers in front of the face while backing up is fixed geometry — speed only changes how fast the picture plays, never the picture. Shorter backward steps are the one thing that shrinks it, and they are what a body actually does when it backs up. Measured on the bench: 1.0 leaves the foot 0.24 m out front, 0.6 brings it to ~0.13; below ~0.5 the steps outrun the 12 fps pose clock and mince.")]
        [Range(0.4f, 1f)]
        [SerializeField] private float backwardStrideFactor = 0.6f;

        [Header("Airborne — sculpt the flight pose by eye, live in play mode")]
        [Tooltip("How far the feet tuck UP toward the pelvis at full rising speed, factor of LegLength.")]
        [SerializeField] private float airTuckFactor = 0.45f;
        [Tooltip("How far the tucked feet shift BEHIND the body, factor of LegLength. Zero folds the knees straight up under the pelvis — the crumpled look; behind, the knees point forward like a real jump.")]
        [SerializeField] private float airTuckBackFactor = 0.15f;
        [Tooltip("Fore-aft stagger between the two feet while tucked, factor of LegLength. Zero is a perfectly symmetric fold, which reads as crumpled; a little split reads as a body.")]
        [SerializeField] private float airSplitFactor = 0.1f;
        [Tooltip("Vertical speed, m/s, at which the airborne arm pose (press rising, reach falling — the springs' AirbornePress/RaiseDegrees) hits its full angle. Deliberately about TWICE this rig's take-off speed: at 4.5 an ordinary hop swept the arms through their whole range and read as flailing — the nineteenth play test's 'слишком сильно болтается'. At 9 a jump uses about half the range and the full reach is saved for a real fall.")]
        [SerializeField] private float airPoseSpeedReference = 9f;

        private bool wasGroundedForAirPose = true;
        private float lastAirborneVerticalSpeed;

        [Header("Plant points — metres ahead of the body, sculpt by eye")]
        [Tooltip("Where the foot LANDS walking forward, metres ahead of the body along the travel. Overrides Plant Bias when above zero; at or below zero the bias slider rules.")]
        [SerializeField] private float forwardPlantAheadMetres = 0.12f;
        [Tooltip("Where the foot lands walking BACKWARDS, metres along the travel (i.e. behind the face). Overrides Backward Plant Bias when above zero. Sized together with Backward Stride Factor: the foot's linger out front is the shortened stride minus this.")]
        [SerializeField] private float backwardPlantAheadMetres = 0.12f;

        [Header("Gait pump — the upper body moving WITH the walk")]
        [Tooltip("Scales every spring's GaitSwingDegrees at once. Zero is the old dead-upper-body look. Kept LOW for the ragdoll direction: the arms should read as meat swung by the world — acceleration, turns, falls — not as a metronome wired to the feet.")]
        [Range(0f, 2f)]
        [SerializeField] private float gaitPumpScale = 0.35f;

        [Tooltip("Degrees-per-(rad/s * m/s) of centrifugal fling: turning at speed slings the sprung bones outward, like mass on a pivoting body. This is what makes the upper body read as RAGDOLL rather than choreography — the world moves it, not the step counter.")]
        [SerializeField] private float yawFlingFactor = 1.2f;

        [Tooltip("Speed, m/s, at which the gait pump reaches full amplitude. It KEEPS GROWING past it (up to 1.6x), so a sprint swings the arms harder than a walk — the old clamp saturated at a crawl and every speed above it moved the upper body identically.")]
        [SerializeField] private float pumpSpeedReference = 2.2f;

        [Tooltip("How smoothly the TORSO rides between 12 fps pose solves. 0 steps with the feet — the old look, and the head visibly kicks on every solve; 1 eases the pelvis height, lean and sway across the cell while the feet stay stepped. The feet never smooth: this is the torso's dial only.")]
        [Range(0f, 1f)]
        [SerializeField] private float torsoSmoothing = 1f;

        /// <summary>
        /// How much of the pelvis bob the gait derives for itself to actually use, 0..1 — a
        /// dimensionless dial and no longer a length.
        ///
        /// It replaces a <c>bobFactor 0.1</c> that meant <c>0.1 x LegLength = 0.0519</c> m, which
        /// was 37% more vertical travel than the reach envelope has between a foot gathered under
        /// its hip and the same foot at the end of its stroke. The amplitude is now that difference
        /// — see <c>HipsSolver.BobAmplitude</c> — so this is the one knob left and it cannot be
        /// turned into over-reach. Renamed rather than reinterpreted, so a scene carrying the old
        /// 0.1 comes back as full bob instead of silently as 10% of it.
        /// </summary>
        [Range(0f, 1f)][SerializeField] private float bobScale = 1f;

        /// <summary>
        /// Steepest ground a foot may be planted on. An appetite: <see cref="SlopeBudget.MaxDegrees"/>
        /// lowers it to what the leg can actually be stood on, 48 degrees on this rig against the 55
        /// that used to be typed here — past which the low foot's reach ceiling has crossed below
        /// the high foot's fold floor and no pelvis height serves both.
        /// </summary>
        [SerializeField] private float maxSlopeDegrees = 55f;

        /// <summary>
        /// Spec 12's <c>probeHeight = 0.5 x LegLength</c>. Like <see cref="maxDropFactor"/> below,
        /// this is the appetite only: <c>FootPlanner.ProbeHeight</c> floors it at the top of the
        /// leg's reach envelope, 0.9382 m on this rig against the 0.2596 m this factor asks for.
        ///
        /// It has to be floored rather than merely defaulted higher, because too low a probe does
        /// not fail loudly. The ray starts on the plane the body stands on, and
        /// <c>Physics.Raycast</c> ignores a collider it starts inside — so at the foot of any of
        /// C_Steps' three risers the probe passes through the step and reports the floor underneath
        /// it as ground. See <c>FootPlanner.ProbeHeight</c> for the whole derivation.
        /// </summary>
        [Header("Ground probe")]
        [SerializeField] private float probeHeightFactor = 0.5f;

        /// <summary>Spec 12's <c>maxDrop = maxDropFactor x LegLength</c>, start 1.0. This is the
        /// appetite only: <c>FootPlanner.StepDownBudget</c> clamps it to what the chain plus the
        /// pelvis can actually follow the foot into, about <c>Scaled(0.47)</c> on this rig.</summary>
        [SerializeField] private float maxDropFactor = 1f;

        /// <summary>
        /// How far the body's ground plane may drift from the plane the feet are planted on, while
        /// <see cref="ILocomotionSource.IsGrounded"/> is false, before the planter gives the plant
        /// up and hangs the feet from the body. A factor of a rig length like everything else here:
        /// 0.12 is <c>Scaled(0.12) = 0.0623</c> m on this rig.
        ///
        /// It exists because <c>CharacterController.isGrounded</c> is not a reliable per-frame
        /// answer — <see cref="DebugMover"/>'s own <c>groundStickFactor</c> comment names the two
        /// cases, "a step edge, a slope crest" — and a single dropped frame taken at face value
        /// snaps both feet to the stance directly under the pelvis, which on stairs is a per-edge
        /// skate of up to <c>StridePhase.StepInterval</c>, 0.1817 m.
        ///
        /// Sized so the two cases separate rather than trading one artefact for the other: a
        /// flicker moves the body by millimetres (0.0019 m in the first frame of a fall from rest
        /// at <c>DebugMover</c>'s gravity), while one 60 fps frame of its 5.517 m/s take-off already
        /// moves it 0.092 m. Anything much larger starts swallowing the beginning of a real jump;
        /// anything much smaller stops absorbing the flicker at high framerates.
        /// </summary>
        [SerializeField] private float contactGraceFactor = 0.12f;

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
        ///
        /// An appetite, like <see cref="maxSlopeDegrees"/> and for the same reason: the two were
        /// set here with nothing relating them and they contradicted each other.
        /// <see cref="SlopeBudget.DescentFactor"/> raises it to whatever the accepted slope's own
        /// ceiling spread needs, and no further than the fold end allows — 0.4324 on this rig
        /// against the 0.4 typed here, which started binding at 46 degrees and held the pelvis above
        /// the trailing foot's own envelope.
        /// </summary>
        [SerializeField] private float hipsDescentFactor = 0.4f;

        [Header("Springs")]
        [SerializeField] private SpringChain.BoneSpring[] springs;

        [Header("Zone weights")]
        [Range(0f, 1f)][SerializeField] private float legWeight = 1f;
        [Range(0f, 1f)][SerializeField] private float bodyWeight = 1f;

        [Header("Pose frequency")]
        [Tooltip("0 runs the pose live. See design/12 for what steps and what does not.")]
        [SerializeField] private int poseFps = 0;
        public int PoseFps => poseFps;

        [Header("Debug")]
        [SerializeField] private bool drawGizmos = true;

        private ILocomotionSource source;
        [SerializeField, HideInInspector] private bool hasStandingPlants;
        private bool samplingRecoveryIdle;
        private float stationarySeconds;
        [SerializeField, HideInInspector] private Vector3 standingLeftOffset, standingRightOffset, standingPlaneOffset;
        [SerializeField, HideInInspector] private Vector3 standingLeftNormal, standingRightNormal;
        [SerializeField, HideInInspector] private float standingPlantBias;
        [SerializeField, HideInInspector] private Transform[] recoveryRestBones;
        [SerializeField, HideInInspector] private Vector3[] recoveryRestPositions;
        [SerializeField, HideInInspector] private Quaternion[] recoveryRestRotations;

        private sealed class StandingSource : ILocomotionSource
        {
            public ILocomotionSource Original;
            public Vector3 Ground;
            public Vector3 Forward;
            public Vector3 WorldVelocity => Vector3.zero;
            public Vector3 Acceleration => Vector3.zero;
            public float VerticalSpeed => 0f;
            public bool IsGrounded => true;
            public Vector3 GroundNormal => Vector3.up;
            public Vector3 GroundPoint => Ground;
            public float LandingImpact => 0f;
            public void ConsumeLandingImpact() { }
            public Vector3 Facing => Forward;
            public float YawRate => 0f;
            public float Wrongness => Original.Wrongness;
            public float TakeoffSpeed => Original.TakeoffSpeed;
            public float TerminalSpeed => Original.TerminalSpeed;
        }

        /// <summary>Use this rig's current idle solver, never a clip's obsolete idle or a walking snapshot.</summary>
        public bool SampleRecoveryIdle(Transform[] bones, Vector3[] positions, Quaternion[] rotations, Vector3? standingGround = null)
        {
            // The rig can be disabled during a script reload. Rebuild its interface/probe
            // here as well as LateUpdate; otherwise recovery silently keeps the old snapshot.
            if (source == null) source = sourceBehaviour as ILocomotionSource;
            if (probe == null) probe = ProbeGround;
            if (source == null || recoveryRestBones == null || !metrics.IsValid) return false;
            for (int i = 0; i < recoveryRestBones.Length; i++)
            {
                recoveryRestBones[i].localPosition = recoveryRestPositions[i];
                recoveryRestBones[i].localRotation = recoveryRestRotations[i];
            }
            ILocomotionSource live = source;
            Vector3 ground = standingGround ?? live.GroundPoint;
            source = new StandingSource { Original = live, Ground = ground, Forward = transform.forward };
            // Fresh idle uses the authored standing stance, not the last walking plant bias.
            planner.PlantBias = hasStandingPlants ? standingPlantBias : plantBias;
            float interval = StridePhase.StepInterval(metrics.Scaled(strideFactor));
            if (hasStandingPlants)
                planner.RestoreStandingPlants(ground, transform.forward, interval, metrics,
                    ground + transform.rotation * standingLeftOffset,
                    ground + transform.rotation * standingRightOffset,
                    transform.rotation * standingLeftNormal, transform.rotation * standingRightNormal,
                    transform.rotation * standingPlaneOffset);
            else planner.Reset(ground, transform.forward, Vector3.up, interval, metrics);
            hips.Reset();
            chain.ResetMotion();
            clock = new PoseClock(poseFps);
            hipsWritten = false;
            leftLeg.Written = rightLeg.Written = false;
            torsoTweenSeeded = false;
            previousGround = heldGround = ground;
            heldLeftFoot = planner.Left.Position;
            heldRightFoot = planner.Right.Position;
            heldLeftNormal = heldRightNormal = Vector3.up;
            sinceHipsSolve = 0f;
            wasGroundedForAirPose = true;
            lastAirborneVerticalSpeed = 0f;
            momentumAcceleration = Vector3.zero;
            runningLean = turningLag = armMomentum = shoulderSwing = lateralGaitWeight = lateralLean = 0f;
            samplingRecoveryIdle = true;
            try
            {
                LateUpdate();
                for (int i = 0; i < bones.Length; i++)
                {
                    positions[i] = bones[i].localPosition;
                    rotations[i] = bones[i].localRotation;
                }
            }
            finally { source = live; samplingRecoveryIdle = false; }
            return true;
        }

        private readonly FootPlanner planner = new FootPlanner();
        private readonly HipsSolver hips = new HipsSolver();
        private readonly SpringChain chain = new SpringChain();
        private PoseClock clock;
        private FootTarget.GroundProbe probe;

        // Serialized — with HideInInspector, not for the inspector — because domain reloads
        // happen MID-PLAY in this project: another agent's asset import, a bridge reconnect,
        // anything that compiles while the editor plays. Fast play mode survives the reload, but
        // a plain C# field does not: it comes back at its default, and this component then
        // early-returns forever on `source == null` — the character glides frozen in its last
        // pose, which has been play-tested three times now. The bind-pose captures below are
        // facts about the model measured in the one frame they can be (Awake, authored pose), so
        // they must ride through the reload; the rest of the runtime state is rebuilt by the
        // lazy block at the top of LateUpdate.
        [SerializeField, HideInInspector] private RigMetrics metrics;
        [SerializeField, HideInInspector] private Transform hipsBone;
        [SerializeField, HideInInspector] private LegBones leftLeg;
        [SerializeField, HideInInspector] private LegBones rightLeg;

        /// <summary>
        /// One leg's three bones, plus everything a partial <see cref="legWeight"/> needs to blend
        /// rather than overwrite: the rest pose to blend against and the last pose this component
        /// wrote, so an incoming clip pose can be told apart from its own previous output.
        ///
        /// The same protocol as <see cref="ApplyHips"/> and <see cref="SpringChain"/>, and needed
        /// for the same reason. Nothing resets these bones between frames — design/12 has the
        /// Animator playing nothing during locomotion and the Task 15 bench has no
        /// AnimatorController at all — so a blend against "whatever is on the bone" is a blend
        /// against ourselves, which is an exponential: any weight above zero converges on full
        /// strength within a few frames, and <see cref="legWeight"/> then quietly behaves as 1
        /// exactly on the bench where the numbers get tuned.
        /// </summary>
        [System.Serializable]
        private struct LegBones
        {
            public Transform Upper;
            public Transform Lower;
            public Transform Foot;

            /// <summary>The sole normal in the Foot bone's own local frame, measured off the rig in
            /// <see cref="MeasureSoleAxis"/> rather than assumed to be local +Y.</summary>
            public Vector3 SoleAxis;

            /// <summary>The toe direction in the Foot bone's own local frame, measured off the
            /// bind pose. The sole alignment alone is a MINIMAL rotation — it says nothing about
            /// yaw, so the toe direction drifted with whatever twist the chain above carried and
            /// the feet visibly turned and dug into the ground. This axis is what the yaw
            /// correction steers back to the plant facing.</summary>
            public Vector3 ToeAxis;

            public Quaternion UpperRest, LowerRest, FootRest;
            public Quaternion UpperLast, LowerLast, FootLast;
            public bool Written;

            public bool IsBound => Upper != null && Lower != null && Foot != null;
        }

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
        [SerializeField, HideInInspector] private Vector3 hipsRestLocalPosition;
        [SerializeField, HideInInspector] private Quaternion hipsRestLocalRotation = Quaternion.identity;

        /// <summary>Last local transform <see cref="ApplyHips"/> wrote, so a partial
        /// <see cref="legWeight"/> can tell an incoming animated pose apart from this component's
        /// own previous output. Compared in local space because the bone's world transform
        /// legitimately moves with the mover every frame even when nothing has posed it.</summary>
        private Vector3 hipsLastLocalPosition;
        private Quaternion hipsLastLocalRotation;
        private bool hipsWritten;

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

        /// <summary>
        /// Where the torso's tween STARTED this pose cell: the pose that was actually being shown
        /// at the instant the current <see cref="heldHips"/> was solved. Captured as the tweened
        /// value, not the previous solve, so a tick that arrives early — every step forces one off
        /// the grid via <c>offGrid</c> — starts its ease from wherever the torso visibly is
        /// rather than snapping back to a pose it had already left.
        /// </summary>
        private HipsSolver.Result tweenFromHips;
        private float tweenFromSway;

        /// <summary>False until the first real solve has landed. The very first tween must start
        /// AT that solve, not at the zeroed default — easing up from Height 0 is the pelvis
        /// rising out of the floor for one cell on spawn.</summary>
        private bool torsoTweenSeeded;

        /// <summary>
        /// The ground plane <see cref="heldHips"/> was solved against, held with it.
        ///
        /// <see cref="HipsSolver.Solve"/> is handed foot offsets measured from a ground point and
        /// returns a height above that same point, so the two only mean anything together. The
        /// ground term actually cancels out of <see cref="HipsHeight.Solve"/> exactly — it is
        /// <c>min/max</c> of <c>(footWorldY - groundY) + rest</c>, and the caller adds groundY back
        /// — so adding a <em>different</em> plane back on does not shift the answer, it
        /// double-counts however far the body has climbed since.
        ///
        /// That is not nothing on a ramp. design/12 puts the pelvis height on the 12 fps grid, so
        /// the solve is one cell old while the ground keeps climbing under it: 0.0279 m per cell at
        /// walk speed on a 40 degree slope, all of it added straight onto a pelvis whose envelope
        /// was solved with zero margin, which takes the trailing foot from exactly ReachLimit to
        /// 8.7% past it. <c>ReachEnvelope.Clamp</c> then absorbs the difference by pulling that
        /// foot off its world plant — the stance foot skating, arriving by the back door.
        ///
        /// Held, the pelvis stands at the height its own held feet were solved for and the error is
        /// zero by construction. It does not freeze the pelvis on the capsule: this is the same
        /// grid the world foot targets are already on and it is refreshed on the same tick, plus
        /// every off-grid event (<c>FootPlanner.Stepped</c>, a landing, a reset) — and while the
        /// planner is <see cref="FootPlanner.Hanging"/> the feet ride the body, so the plane is
        /// re-read live along with them and the pelvis tracks the jump frame for frame.
        /// </summary>
        private Vector3 heldGround;

        private float heldSway;
        private Vector3 heldLeftFoot, heldLeftNormal, heldRightFoot, heldRightNormal;

        public RigMetrics Metrics => metrics;
        [Header("Seated pose")]
        [SerializeField, Range(1f, 3f)] private float seatedStanceScale = 2.65f;
        [SerializeField, Range(0f, 30f)] private float seatedToeOut = 27f;
        internal float? SeatedSurfaceHeight { get; set; }
        public float? SeatedHipHeight => SeatedSurfaceHeight + .10f;
        private Transform carriedObject;
        private Vector3 carriedCentre;
        private float carriedRadius;
        public void SetCarriedObject(Transform item, Vector3 localCentre, float radius)
        {
            carriedObject = item;
            carriedCentre = localCentre;
            carriedRadius = Mathf.Max(0f, radius);
        }

        /// <summary>
        /// Move one bone's standing pose offset at runtime and hand back what was there, so the
        /// caller can put it back. The held-item hook of
        /// <see cref="SpringChain.BoneSpring.RestOffsetDegrees"/> from the outside: picking a
        /// torch up raises the arm, dropping it lowers the arm to whatever the scene was tuned to.
        ///
        /// Returns the PREVIOUS value rather than taking a "restore" flag because the tuned number
        /// belongs to the scene, not to this code. <c>PlayerBodySetup</c> guards these entries
        /// against being reset by a model rebuild for exactly that reason — a carry offset a
        /// tester nudged by eye is data, and code that assumes it knows the resting value would
        /// quietly overwrite it the first time an item was dropped.
        /// </summary>
        /// <returns>False if the bone has no spring entry, in which case nothing was written.</returns>
        public bool TrySetSpringRestOffset(Transform bone, float degrees, out float previousDegrees)
        {
            previousDegrees = 0f;
            int index = IndexOfSpring(bone);
            if (index < 0)
            {
                return false;
            }

            previousDegrees = springs[index].RestOffsetDegrees;
            springs[index].RestOffsetDegrees = degrees;
            return true;
        }

        /// <summary>
        /// The hand-stance channel: steer one bone's pose SHIFT, in degrees about its swing
        /// axis, on top of the scene-tuned <c>RestOffsetDegrees</c> — and the spring carries the
        /// arm there, full-damped, so a grip change reads as the zombie settling into the new
        /// carry rather than teleporting. This is the adaptive idle the held-item system asks
        /// for: empty hand 0, a one-hander declares its shift, a two-hander its own; whoever
        /// manages the hand calls this on every grip change with whatever the current item says.
        ///
        /// Prefer this over <see cref="TrySetSpringRestOffset"/> for items: that one MUTATES the
        /// tuned rest number instantly (a snap, and the caller owes the scene the old value
        /// back); this one never touches it — dropping everything is simply shift 0, and the
        /// tuned stance is still exactly what the tester left in the scene. Unknown bones are
        /// ignored; the shift survives full-body clips (the hand did not drop its item because
        /// an animation played).
        /// </summary>
        public void SetPoseShift(Transform bone, float degrees)
        {
            if (bone == null)
            {
                return;
            }

            for (int i = 0; i < poseShifts.Count; i++)
            {
                if (poseShifts[i].bone == bone)
                {
                    poseShifts[i] = (bone, degrees);
                    return;
                }
            }

            poseShifts.Add((bone, degrees));
        }

        /// <summary>Requested stance shifts, re-asserted into the chain every Tick — a list
        /// rather than a direct call so a shift set before the chain's first Bind (item granted
        /// in Awake, chain binds in LateUpdate) is not lost.</summary>
        private readonly System.Collections.Generic.List<(Transform bone, float degrees)> poseShifts = new();

        /// <summary>Current standing pose offset of a bone's spring, for callers that need to add
        /// to it rather than replace it.</summary>
        /// <returns>False if the bone has no spring entry.</returns>
        public bool TryGetSpringRestOffset(Transform bone, out float degrees)
        {
            degrees = 0f;
            int index = IndexOfSpring(bone);
            if (index < 0)
            {
                return false;
            }

            degrees = springs[index].RestOffsetDegrees;
            return true;
        }

        private int IndexOfSpring(Transform bone)
        {
            if (bone == null || springs == null)
            {
                return -1;
            }

            for (int i = 0; i < springs.Length; i++)
            {
                if (springs[i].Bone == bone)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Frame stamps for the editor-side glide black box. CallbackFrame is written
        /// the moment LateUpdate is entered — proof Unity still calls this component at all.
        /// ActiveFrame is written after the guards — proof the rig actually ran its pipeline.
        /// The gap between the two names the failure class in one glance: callbacks dead
        /// (reload class), guard early-return (source/metrics/bones), or genuinely running
        /// while the feet still do not move (planner-state class). Static and shared across
        /// rigs on purpose: the box only asks "did ANY rig run this frame" per instance via
        /// the instance properties below.</summary>
        public int LastCallbackFrame { get; private set; } = -1;
        public int LastActiveFrame { get; private set; } = -1;

        /// <summary>
        /// Swaps what drives the rig at runtime. Exists for the netcode: a body this machine does
        /// not own has its <see cref="PlayerBodyMover"/> switched off and a
        /// <c>RemoteLocomotionSource</c> put in its place — see <c>NetPlayer</c>. Writing the
        /// serialized field alone would not take, because the interface reference is resolved once
        /// in Awake and every frame afterwards reads the cache.
        /// </summary>
        public void SetSource(MonoBehaviour behaviour)
        {
            sourceBehaviour = behaviour;
            source = behaviour as ILocomotionSource;
        }

        private void Awake()
        {
            source = sourceBehaviour as ILocomotionSource;
            authoredMover = GetComponent<PlayerBodyMover>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (skin == null) skin = GetComponentInChildren<SkinnedMeshRenderer>();

            recoveryRestBones = animator.GetComponentsInChildren<Transform>(true);
            recoveryRestPositions = new Vector3[recoveryRestBones.Length];
            recoveryRestRotations = new Quaternion[recoveryRestBones.Length];
            for (int i = 0; i < recoveryRestBones.Length; i++)
            {
                recoveryRestPositions[i] = recoveryRestBones[i].localPosition;
                recoveryRestRotations[i] = recoveryRestBones[i].localRotation;
            }
            metrics = RigMetrics.Measure(animator, skin);
            clock = new PoseClock(poseFps);
            clockFps = poseFps;

            var crawlHead = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Head);
            if (crawlHead != null) crawlHeadRest = Quaternion.Inverse(transform.rotation) * crawlHead.rotation;
            hipsBone = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Hips);
            leftLeg = BindLeg(
                DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftUpperLeg),
                DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftLowerLeg),
                DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftFoot));
            rightLeg = BindLeg(
                DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightUpperLeg),
                DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightLowerLeg),
                DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightFoot));

            probe = ProbeGround;
            chain.Bind(springs);

            // Captured in the same breath as RigMetrics.Measure and for the same reason: this is
            // the bind pose, and it is the only frame in which either can be read.
            hipsRestLocalPosition = hipsBone != null ? hipsBone.localPosition : Vector3.zero;
            hipsRestLocalRotation = hipsBone != null ? hipsBone.localRotation : Quaternion.identity;
            hipsLastLocalPosition = hipsRestLocalPosition;
            hipsLastLocalRotation = hipsRestLocalRotation;
            hipsWritten = false;

            previousGround = GroundPoint();
            planner.PlantBias = plantBias;
            planner.Reset(
                previousGround, transform.forward, Vector3.up,
                StridePhase.StepInterval(metrics.Scaled(strideFactor)), metrics);
            heldGround = previousGround;
            heldLeftFoot = planner.Left.Position;
            heldRightFoot = planner.Right.Position;
            heldLeftNormal = Vector3.up;
            heldRightNormal = Vector3.up;
        }

        /// <summary>Captures one leg's rest pose alongside <see cref="RigMetrics.Measure"/>, in the
        /// only frame the bind pose can be read.</summary>
        private LegBones BindLeg(Transform upper, Transform lower, Transform foot)
        {
            var leg = new LegBones
            {
                Upper = upper,
                Lower = lower,
                Foot = foot,
                SoleAxis = MeasureSoleAxis(foot),
                ToeAxis = MeasureToeAxis(foot),
                UpperRest = upper != null ? upper.localRotation : Quaternion.identity,
                LowerRest = lower != null ? lower.localRotation : Quaternion.identity,
                FootRest = foot != null ? foot.localRotation : Quaternion.identity,
                Written = false,
            };

            leg.UpperLast = leg.UpperRest;
            leg.LowerLast = leg.LowerRest;
            leg.FootLast = leg.FootRest;
            return leg;
        }

        /// <summary>
        /// The point the character is standing on, taken from the mover rather than worked out from
        /// the model — see <see cref="ILocomotionSource.GroundPoint"/> and <see cref="CapsuleGround"/>.
        ///
        /// This used to be <c>animator.transform.position - up * metrics.RootToSole</c>, i.e. the
        /// model's own sole plane as parked, which is the right answer only if somebody placed the
        /// model child at exactly the right local height. Nothing checked it, no test could see it,
        /// and the plan's own bench recipe had the child at local zero on a model whose pivot is at
        /// the waist — the two frames a full 0.9264 m apart, which is every foot target, every
        /// ground probe and the pelvis height all buried by that much.
        /// </summary>
        private Vector3 GroundPoint()
        {
            return source != null ? source.GroundPoint : transform.position;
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
        /// is the rig root's own up. Read from <c>animator.transform</c> rather than world up, so a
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

        /// <summary>
        /// Where the toe points in the Foot bone's own frame, measured off the bind pose exactly
        /// like <see cref="MeasureSoleAxis"/>: the rig root's forward, flattened against the rig
        /// root's up so pitch does not leak into it, taken into foot-local space. Measured, never
        /// assumed — nothing on this rig has ever recorded which local axis runs down the foot.
        /// </summary>
        private Vector3 MeasureToeAxis(Transform foot)
        {
            if (foot == null)
            {
                return Vector3.forward;
            }

            Transform root = animator != null ? animator.transform : transform;
            Vector3 flatForward = Vector3.ProjectOnPlane(root.forward, root.up);
            if (flatForward.sqrMagnitude < 1e-8f)
            {
                return Vector3.forward;
            }

            Vector3 local = foot.InverseTransformDirection(flatForward.normalized);
            return local.sqrMagnitude > 1e-8f ? local.normalized : Vector3.forward;
        }

        private readonly RaycastHit[] groundProbeHits = new RaycastHit[64];

        private bool ProbeGround(Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal)
        {
            // A shortened crawl capsule can sit below the probe origin. Never plant feet
            // on our own body, head hitbox or held-item colliders.
            int count = Physics.RaycastNonAlloc(from, Vector3.down, groundProbeHits,
                maxDistance, groundMask, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            point = Vector3.zero;
            normal = Vector3.up;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = groundProbeHits[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform)
                    || hit.distance >= nearest) continue;
                nearest = hit.distance;
                point = hit.point;
                normal = hit.normal;
            }
            return nearest < float.PositiveInfinity;
        }

        private void LateUpdate()
        {
            LastCallbackFrame = Time.frameCount;

            if (source == null && sourceBehaviour != null && metrics.IsValid && hipsBone != null)
            {
                // Coming back from a mid-play domain reload. The serialized half — metrics, the
                // bones, the bind-pose captures — rode through it; this block rebuilds the plain
                // C# half. Without it the guard below returns forever and the character glides
                // frozen in its last pose, which is exactly how three play tests ended.
                //
                // The planner restarts from a Reset — its accumulated stride, plants and swing
                // state died with the domain, and a Reset plus one replant hitch is the honest
                // recovery. The springs re-Bind lazily inside SpringChain.Tick; their captured
                // base is then the current pose rather than the bind pose, which for bounded
                // springs is an error of a few degrees that the next landing shakes out.
                source = sourceBehaviour as ILocomotionSource;
                if (source != null)
                {
                    if (clock == null)
                    {
                        clock = new PoseClock(poseFps);
                        clockFps = poseFps;
                    }

                    if (probe == null)
                    {
                        probe = ProbeGround;
                    }

                    previousGround = GroundPoint();
                    planner.PlantBias = plantBias;
                    planner.Reset(
                        previousGround, transform.forward, Vector3.up,
                        StridePhase.StepInterval(metrics.Scaled(strideFactor)), metrics);
                    hips.Reset();
                    heldGround = previousGround;
                    heldLeftFoot = planner.Left.Position;
                    heldRightFoot = planner.Right.Position;
                    heldLeftNormal = Vector3.up;
                    heldRightNormal = Vector3.up;
                    torsoTweenSeeded = false;
                }
            }

            if (source == null || !metrics.IsValid || hipsBone == null)
            {
                return;
            }

            LastActiveFrame = Time.frameCount;

            float dt = Time.deltaTime;
            planner.ContinuousSwing = poseFps <= 0;
            sinceHipsSolve += dt;

            // poseFps is a live control, not a constructor argument — see clockFps. Rebuilding
            // rather than mutating also drops the spent-cell marker, which is in units of the old
            // rate: kept, it could read as "already sampled" against the new grid and swallow one
            // frame's sample.
            if (clockFps != poseFps)
            {
                clock = new PoseClock(poseFps);
                clockFps = poseFps;

                // The torso ease is parked at the held solve for one frame. The rebuilt clock
                // forces a tick below, and that tick's capture would otherwise read the tween
                // position with the NEW rate against time accumulated under the OLD one — the
                // shown pose it captures was never displayed, and the torso steps through the
                // cell sideways for a frame. A deterministic snap on a hand edit of a tuning
                // slider is the cheaper honesty.
                tweenFromHips = heldHips;
                tweenFromSway = heldSway;
            }

            if (leftArmClearance == null && animator.isHuman)
            {
                leftUpperArm = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftUpperArm);
                rightUpperArm = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightUpperArm);
                var leftHand = CharacterBones.Resolve(animator, HumanBodyBones.LeftHand);
                var rightHand = CharacterBones.Resolve(animator, HumanBodyBones.RightHand);
                leftArmClearance = new ArmPoseClearance(leftUpperArm,
                    CharacterBones.Resolve(animator, HumanBodyBones.LeftLowerArm), leftHand,
                    CrawlHands.PalmBasis(animator, leftHand, true));
                rightArmClearance = new ArmPoseClearance(rightUpperArm,
                    CharacterBones.Resolve(animator, HumanBodyBones.RightLowerArm), rightHand,
                    CrawlHands.PalmBasis(animator, rightHand, false));
            }
            leftArmClearance?.RestoreOwnOutput();
            rightArmClearance?.RestoreOwnOutput();

            Vector3 ground = GroundPoint();
            Vector3 facing = source.Facing.sqrMagnitude > 1e-6f ? source.Facing.normalized : transform.forward;

            Vector3 gaitTravel = Vector3.ProjectOnPlane(source.WorldVelocity, Vector3.up);
            Vector3 gaitRight = Vector3.Cross(Vector3.up, facing).normalized;
            float lateralShare = gaitTravel.sqrMagnitude > .0025f
                ? Mathf.Abs(Vector3.Dot(gaitTravel.normalized, gaitRight)) : 0f;
            float desiredLateral = source.IsGrounded && !samplingRecoveryIdle
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.55f, .9f, lateralShare)) : 0f;
            lateralGaitWeight = Mathf.MoveTowards(lateralGaitWeight, desiredLateral, dt / .15f);
            planner.LateralWeight = lateralGaitWeight;

            // Any world foot target that moves off the pose grid has to force a sample rather than
            // wait for the next 12 fps boundary — see FootPlanner.Stepped, which is already
            // outside RigMetrics.ReachLimit at walking pace by the time the boundary arrives, and
            // TwoBoneIk answers that by silently straightening the leg.
            bool offGrid = false;

            bool suppressed = ZoneWeight.Silences(legWeight);
            if (wasSuppressed && !suppressed)
            {
                // Coming back from a full-body clip. The planted positions and the spring
                // velocities describe a pose that no longer exists; resuming from them makes the
                // first step after standing up kick backwards.
                planner.Reset(
                    ground, facing, Vector3.up,
                    StridePhase.StepInterval(metrics.Scaled(strideFactor)), metrics);
                hips.Reset();
                chain.ResetMotion();
                heldGround = ground;
                heldLeftFoot = planner.Left.Position;
                heldRightFoot = planner.Right.Position;
                // The torso ease must not carry across the clip's tenure — the pose it would ease
                // from no longer exists, same reason as the planner reset above. Snapping both
                // ends to the held solve makes the forced tick below start the ease from it.
                tweenFromHips = heldHips;
                tweenFromSway = heldSway;
                offGrid = true;
            }

            wasSuppressed = suppressed;

            float horizontalDisplacement = Vector3.ProjectOnPlane(ground - previousGround, Vector3.up).magnitude;
            previousGround = ground;

            WrongnessProfile wrongness = Wrongness.Evaluate(source.Wrongness);
            if (stealthTarget == null) stealthTarget = GetComponent<DarkFantasy.Stealth.StealthTarget>();
            var patrol = source as PlatformPatrol;
            var posture = patrol != null && patrol.Sneaking ? DarkFantasy.Stealth.LowPosture.Crawl
                : source is DarkFantasy.Net.RemoteLocomotionSource remote ? remote.Posture
                : stealthTarget != null ? stealthTarget.Posture : DarkFantasy.Stealth.LowPosture.Standing;
            if (crawlItems == null) crawlItems = GetComponent<DarkFantasy.Items.ItemHands>();
            int occupiedHands = crawlItems != null && crawlItems.Held != null ? crawlItems.Held.HandCount : 0;
            bool canPose = !suppressed && !samplingRecoveryIdle && !SeatedHipHeight.HasValue;
            crawlWeight = canPose ? Mathf.MoveTowards(crawlWeight,
                posture == DarkFantasy.Stealth.LowPosture.Crawl && DarkFantasy.Stealth.StealthTarget.CanCrawl(occupiedHands) ? 1f : 0f,
                dt / Mathf.Max(.1f, sneakBlendSeconds)) : 0f;
            crouchWeight = canPose ? Mathf.MoveTowards(crouchWeight,
                posture == DarkFantasy.Stealth.LowPosture.Crouch ? 1f : 0f, dt / WatcherStyleMotionSource.CrouchBlendSeconds) : 0f;
            sneakWeight = Mathf.Max(crawlWeight, crouchWeight);
            float strideLength = metrics.Scaled(strideFactor) * Mathf.Lerp(1f, sneakStrideScale, sneakWeight);

            // The two ground-steepness numbers, derived here once and handed to both consumers, so
            // the planner cannot commit to a ramp the pelvis has no legal height on and the pelvis
            // cannot refuse to descend into a ramp the planner has accepted. Both serialized fields
            // above are appetites; SlopeBudget only ever tightens the slope and only ever loosens
            // the descent. Cheap enough to redo per frame — strideFactor and the metrics are both
            // live-editable, and caching them would be one more thing to invalidate.
            float slopeDegrees = SlopeBudget.MaxDegrees(metrics, strideLength, maxSlopeDegrees);
            float descentFactor = SlopeBudget.DescentFactor(
                metrics, strideLength, slopeDegrees, hipsDescentFactor);

            if (!suppressed)
            {
                // One call, no branch. Which of hang / land / tick this frame gets is FootPlanner's
                // decision and lives inside it, where it is unit-testable — this is the third time
                // that decision has been wrong, and both previous versions were an `if` right here
                // with no test able to see it. The orchestrator's job is the order things are
                // written in, not the gait's state machine.
                // Direction of travel, flattened. Zero when standing or turning on the spot, which
                // is what makes the planner fall back to facing there.
                Vector3 travel = Vector3.ProjectOnPlane(source.WorldVelocity, Vector3.up);

                // The gait profile follows the direction of travel relative to the facing. A
                // backwards walk is not a mirrored forward walk: the feet stay near-under the
                // body and the front foot releases early, or the torso sails backwards while the
                // feet linger out front — the tester's "туловище летит, ноги волочатся".
                float backwardShare = travel.sqrMagnitude > .0001f
                    ? -Vector3.Dot(travel.normalized, facing) : 0f;
                float backwardBlend = Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(.15f, .7f, backwardShare)) * (1f - lateralGaitWeight);

                // Backing up takes SHORTER steps, and this is the only knob that actually fixes
                // "ноги отстают": the stride is a distance, so how far the trailing foot lingers
                // in front of the face is stride minus the plant lead — fixed geometry that no
                // speed change can shrink. Rescaled here, before anything consumes it, so the
                // planner's interval, the reach estimates, the hips ceiling and the gait pump all
                // agree on the same backward stride.
                strideLength *= Mathf.Lerp(1f, Mathf.Clamp(backwardStrideFactor, .4f, 1f), backwardBlend);

                // The artist sets the landing point in METRES; the bias sliders are the fallback.
                // Converted here because the planner thinks in stride fractions.
                float aheadMetres = Mathf.Lerp(forwardPlantAheadMetres, backwardPlantAheadMetres, backwardBlend);
                planner.PlantBias = aheadMetres > 0f && strideLength > 1e-4f
                    ? Mathf.Clamp(aheadMetres / strideLength, 0.1f, 0.9f)
                    : Mathf.Lerp(plantBias, backwardPlantBias, backwardBlend);
                planner.CrossMargin = strideLength
                    * Mathf.Lerp(crossMarginFactor, backwardCrossMarginFactor, backwardBlend);
                planner.Step(
                    dt, source.IsGrounded, ground, facing, travel, Vector3.up,
                    horizontalDisplacement, source.YawRate,
                    strideLength, metrics.Scaled(arcFactor) * Mathf.Lerp(1f, sneakFootLiftScale, sneakWeight),
                    swingDuty, swingCeiling, slopeDegrees,
                    probeHeightFactor, maxDropFactor, descentFactor,
                    metrics.Scaled(Mathf.Max(contactGraceFactor, 0f)),
                    metrics, wrongness, probe);

                // Step clears the flag on entry whatever it then does, so this is safe to read on
                // every frame including airborne ones — left latched across a flight it would force
                // every frame off the grid and quietly turn the pose clock off. It is set both by
                // an ordinary step trigger and by a touchdown, because both move a world target.
                offGrid |= planner.Stepped;
            }

            // The plane the plant was measured against, and how far the body has since left it.
            // Identical to the live plane on every frame except the ones inside the contact grace,
            // where the feet hold the lip and the capsule does not — see FootPlanner.PlantGround
            // for the cancellation that welds the pelvis to the lip when the two are taken to be
            // one number. Zero the rest of the time, so nothing below changes off that path.
            Vector3 plantGround = suppressed ? ground : planner.PlantGround;
            float bodyOffPlant = ground.y - plantGround.y;

            // World foot targets and the hips' local offsets step on the pose grid; the IK solve and
            // the hips' tracking of the capsule do not. See design/12.
            bool tick = clock.Tick(Time.time, offGrid);
            if (tick)
            {
                // The torso's ease restarts from whatever pose is showing RIGHT NOW — the tweened
                // value, evaluated before sinceHipsSolve resets — never from the previous solve.
                // Steps force ticks off the grid, so cells are cut short constantly; restarting
                // from the previous solve would snap the torso back through ground it had already
                // eased across, which is the exact kick this tween exists to remove.
                float shownT = TorsoTweenT();
                tweenFromHips = HipsSolver.Result.Tween(tweenFromHips, heldHips, shownT);
                tweenFromSway = Mathf.Lerp(tweenFromSway, heldSway, shownT);

                // The captured Height is a height above the OLD plane, and the next line swaps
                // the plane out from under it. ApplyHips composes heldGround.y + Height, so on a
                // slope — where the plant plane climbs every cell, 0.0279 m per cell at walk
                // speed on 40 degrees — an unrebased capture pops the pelvis by exactly the
                // plane delta at every tick and eases it back across the cell: a sawtooth the
                // flat-ground bench can never show. Folding the delta into the captured height
                // keeps the COMPOSED height continuous across the swap, which is the tween's
                // whole contract.
                tweenFromHips.Height += heldGround.y - plantGround.y;

                // Sampled with the feet, never separately: the height solved below is a height
                // above THIS plane, and ApplyHips adds this plane back on. See heldGround.
                heldGround = plantGround;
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

                // No trail allowance here any more. The hips ceiling is solved for the DESIGNED
                // step interval and holds there — HipsSolver.HorizontalFromJoint no longer follows
                // a foot beyond the design, so a deep-trailing foot slides at the clamp instead of
                // dragging the pelvis down after itself. Budgeting the ceiling for the trail was
                // the previous attempt at the same symptom, and it traded the per-footfall dive
                // for a permanent crouch; the cap trades it for a trailing shuffle, which is the
                // look this character wants.
                heldHips = hips.Solve(
                    sinceHipsSolve,
                    heldLeftFoot - heldGround,
                    heldRightFoot - heldGround,
                    source.Acceleration, facing, source.LandingImpact,
                    stepPhase, strideLength, metrics, wrongness,
                    bobScale, descentFactor,
                    leanPerAcceleration, maxLeanDegrees, yawLagTime, maxYawLagDegrees,
                    squatFactorPerImpact, squatRecoveryTime);

                // Acknowledged in the same branch that read it, which is half of the latch protocol
                // on ILocomotionSource.LandingImpact: consume outside this branch and every landing
                // that misses a tick is destroyed silently — four in five at 60 fps against a 12 fps
                // grid — and it reads afterwards as a squat that needs tuning.
                source.ConsumeLandingImpact();

                heldSway = HipsSolver.LateralSway(stepPhase, metrics, wrongness);

                if (!torsoTweenSeeded)
                {
                    tweenFromHips = heldHips;
                    tweenFromSway = heldSway;
                    torsoTweenSeeded = true;
                }

                sinceHipsSolve = 0f;
            }

            if (planner.Hanging && !suppressed)
            {
                // Re-derived every frame rather than held, and that is not the world quantisation
                // being broken. design/12 puts the airborne legs in the LOCAL column ("tuck и reach
                // в воздухе | локальное | да"), and the local quantity here — the stance offset from
                // the body — is a constant, so holding it changes nothing at all. What must not be
                // held is its conversion into world, because that conversion IS the hips following
                // the capsule, the one row of that table marked "не квантуется". Hold it and the
                // legs are stretched by however far the body travelled inside the cell: 0.46 m at
                // this rig's take-off speed on a 12 fps grid, against a ReachLimit of 0.4540, which
                // TwoBoneIk answers by straightening.
                //
                // Gated on the planner's own verdict and not on !IsGrounded: inside the contact
                // grace the feet are still planted in the world, and re-reading them every frame
                // there would take them off the pose grid for nothing.
                //
                // The ground plane comes with them, for the same reason it is held with them on a
                // tick: the pelvis height is a height above the plane the feet were measured from.
                // Refreshed here it is the live capsule every frame, which is exactly the "hips
                // follow the root" row design/12 marks as not quantised — hold it through a jump
                // and the pelvis freezes while the feet ride the body.
                heldGround = plantGround;

                // design/12's tuck and reach: rising, the foot targets lift toward the pelvis;
                // at the apex both terms are zero; falling, the legs extend back to rest. The
                // SHAPE of the tuck is the artist's — lift, shift-behind and stagger are three
                // inspector dials, live in play, because a straight-up symmetric fold reads as
                // the legs being crumpled rather than gathered.
                float lift = AirPose.FootLift(
                    source.VerticalSpeed, source.TakeoffSpeed, source.TerminalSpeed,
                    metrics.Scaled(airTuckFactor));
                float tuckT = AirPose.Tuck(source.VerticalSpeed, source.TakeoffSpeed)
                    - AirPose.Reach(source.VerticalSpeed, source.TerminalSpeed);
                tuckT = Mathf.Clamp01(tuckT);

                Vector3 tuck = Vector3.up * lift
                    - facing * (metrics.Scaled(airTuckBackFactor) * tuckT);
                Vector3 split = facing * (metrics.Scaled(airSplitFactor) * tuckT * 0.5f);

                heldLeftFoot = planner.Left.Position + tuck - split;
                heldLeftNormal = planner.Left.Normal;
                heldRightFoot = planner.Right.Position + tuck + split;
                heldRightNormal = planner.Right.Normal;
            }

            // The feet apply the HELD pose — that quantisation is the look. The torso applies the
            // tween: the pelvis rotation is a lever the head and arms hang 0.7 m up, and a held
            // solve released once per cell kicks them all at 12 Hz — the eighth play test's
            // "туловище, голова и руки дергаются". torsoSmoothing 0 collapses the tween to the
            // held value exactly.
            bool authored = !suppressed
                && walkingClip != null && runningClip != null && animator.isHuman;
            if (authored)
            {
                if (locomotionPose == null)
                    locomotionPose = new HybridLocomotionPose(animator, walkingClip, runningClip,
                        recoveryRestBones, recoveryRestPositions, recoveryRestRotations, springs, idleElbowDegrees);
                Vector3 travel = Vector3.ProjectOnPlane(source.WorldVelocity, Vector3.up);
                float walkSpeed = authoredMover != null ? authoredMover.WalkSpeed : strideLength * 2f;
                float runSpeed = authoredMover != null ? authoredMover.SprintSpeed : strideLength * 4f;
                if (source is ILocomotionSpeeds speedProfile)
                {
                    walkSpeed = speedProfile.WalkSpeed;
                    runSpeed = speedProfile.SprintSpeed;
                }
                locomotionPose.Apply(dt, tick, planner.AuthoredGaitPhase, swingDuty, travel.magnitude,
                    walkSpeed, runSpeed, source.IsGrounded && !planner.Hanging,
                    travel.sqrMagnitude > .0001f ? Vector3.Dot(travel.normalized, facing) : 0f, samplingRecoveryIdle ? 0f : authoredBodySmoothTime, lateralGaitWeight, samplingRecoveryIdle);
            }
            else if (locomotionPose != null)
            {
                locomotionPose.Dispose();
                locomotionPose = null;
            }
            float authoredWeight = authored ? locomotionPose.Weight : 0f;
            float authoredArmWeight = authored ? locomotionPose.ArmWeight : 0f;
            float torsoT = TorsoTweenT();
            ApplyHips(
                facing, bodyOffPlant,
                HipsSolver.Result.Tween(tweenFromHips, heldHips, torsoT),
                Mathf.Lerp(tweenFromSway, heldSway, torsoT), authored);
            if (SeatedHipHeight is float seat)
            {
                var hipsPosition = transform.position + Vector3.up * (seat - transform.position.y);
                hipsBone.SetPositionAndRotation(hipsPosition, hipsBone.parent.rotation * hipsRestLocalRotation);
                var ankles = transform.position + facing * (metrics.Thigh * .75f) + Vector3.up * metrics.AnkleHeight;
                var stance = Vector3.Cross(Vector3.up, facing) * (metrics.StanceWidth * seatedStanceScale * .5f);
                ApplyLeg(ref leftLeg, ankles - stance, Vector3.up,
                    Quaternion.AngleAxis(-seatedToeOut, Vector3.up) * facing);
                ApplyLeg(ref rightLeg, ankles + stance, Vector3.up,
                    Quaternion.AngleAxis(seatedToeOut, Vector3.up) * facing);
            }
            else
            {
                ApplyLeg(ref leftLeg, heldLeftFoot, heldLeftNormal, facing, authoredWeight, planner.Left);
                ApplyLeg(ref rightLeg, heldRightFoot, heldRightNormal, facing, authoredWeight, planner.Right);
            }

            // Airborne the springs are driven by vertical VELOCITY, not by the flight's constant
            // gravity: the arms must run against the torso — down hard at take-off, neutral at
            // the apex, up on the fall — and a constant drive would hold them at one deflection
            // for the whole arc.
            //
            // Grounded and moving, the gait pump takes over: the stride phase swings the arms,
            // nods the head and counter-rotates the chest through each spring's own
            // GaitSwingDegrees, faded in with speed so a standing body goes still. Springs alone
            // cannot do this — a steady walk carries almost no acceleration, which is why the
            // upper body read as dead next to the legs.
            float stridePhase = planner.GaitPhase;
            float speedNow = Vector3.ProjectOnPlane(source.WorldVelocity, Vector3.up).magnitude;

            // Normalised against a real speed, not the stride, and NOT saturated at 1: the old
            // clamp01(speed/stride) hit full amplitude at 0.44 m/s — a crawl — so walk and
            // sprint moved the upper body identically, the fifteenth play test's "не поддаётся
            // скорости". Now amplitude rides speed to 1.6x and the swing frequency already rides
            // it for free (the pump is keyed to stride phase, which is distance).
            float gaitAmount = source.IsGrounded
                ? Mathf.Min(speedNow / Mathf.Max(pumpSpeedReference, 0.1f), 1.6f)
                  * Mathf.Max(gaitPumpScale, 0f) * (1f - authoredWeight)
                : 0f;

            // `true`, not `tick`: the springs integrate every frame. Draining the bank only on
            // pose ticks made the sprung angles jump through ~7 substeps once per cell — the arms
            // and head stepped at 12 Hz on top of a gait pump that was already evaluated per
            // frame, so the upper body twitched even when the drive was smooth. The fixed 120 Hz
            // substep inside Tick is what keeps stiffness framerate-independent, not the gating;
            // the feet's quantisation lives in the held targets, not here.
            // The ragdoll half of the upper body: on top of linear acceleration (starts, stops,
            // landings — AirPose.SpringDrive), turning at speed slings the sprung mass OUTWARD.
            // Without this term the springs are blind to yaw — a hard 180 at a sprint left the
            // arms hanging straight down, which is exactly the "wired to the step, not to the
            // world" read the ragdoll direction replaces.
            // Floored at 1 m/s: the physical centrifugal term is YawRate x speed, which is
            // exactly zero turning on the spot — and a body spinning in place with two embalmed
            // arms was the eighteenth play test's "руки игнорируют повороты". The floor keeps a
            // standing spin slinging the arms a little; at any real speed the true product wins.
            Vector3 right = Vector3.Cross(Vector3.up, facing).normalized;
            Vector3 fling = right * (source.YawRate * Mathf.Max(speedNow, 1f) * yawFlingFactor);
            // Only horizontal drive is delayed: keep takeoff/landing response intact.
            Vector3 horizontalAcceleration = Vector3.ProjectOnPlane(source.Acceleration, Vector3.up);
            momentumAcceleration = Vector3.Lerp(momentumAcceleration,
                Vector3.ClampMagnitude(horizontalAcceleration, 12f), 1f - Mathf.Exp(-dt / .18f));
            float desiredLean = authored && source.IsGrounded
                ? 6f * locomotionPose.RunBlend * authoredWeight
                    - Mathf.Clamp(Vector3.Dot(momentumAcceleration, facing) * 1.1f, -7f, 7f)
                : 0f;
            runningLean = Mathf.Lerp(runningLean, desiredLean, 1f - Mathf.Exp(-dt / .22f));
            float desiredSideLean = authored && source.IsGrounded && speedNow > .05f
                ? -4f * lateralGaitWeight * Vector3.Dot(gaitTravel.normalized, right) : 0f;
            lateralLean = Mathf.Lerp(lateralLean, desiredSideLean, 1f - Mathf.Exp(-dt / .15f));
            // Pitch-only spring axes cannot respond to yaw torque. Give the clean authored
            // torso/shoulders a separate bounded angular lag, including its settling tail.
            float momentumBlend = 1f - Mathf.Exp(-dt / .18f);
            bool groundedMomentum = authored && source.IsGrounded;
            turningLag = Mathf.Lerp(turningLag, groundedMomentum
                ? Mathf.Clamp(-source.YawRate * 7f, -16f, 16f) : 0f, momentumBlend);
            armMomentum = Mathf.Lerp(armMomentum, groundedMomentum
                ? Mathf.Clamp(Vector3.Dot(momentumAcceleration, facing) * 1.6f, -14f, 14f)
                : 0f, momentumBlend);

            // The flight pose rides vertical VELOCITY, normalised to the rig's own take-off
            // speed: rising presses the arms in, the apex is idle, falling reaches them toward
            // the head, and the grounded zero turns every landing into a sprung snap-back. The
            // per-shoulder angles live on the springs (AirbornePress/RaiseDegrees).
            bool groundedNow = source.IsGrounded;
            float airborneLift = groundedNow
                ? 0f
                : Mathf.Clamp(
                    source.VerticalSpeed / Mathf.Max(airPoseSpeedReference, 0.1f), -1f, 1f);

            // Both ground transitions kick the airborne pose toward the press: leaving the
            // floor, the body is gone before the sprung pose can follow; touching it, the
            // fall's momentum must visibly carry the arms through idle into the torso. Scaled
            // by the edge's own vertical speed, so a kerb nudges and a jump slams — the flat
            // walk's isGrounded flicker carries ~no vertical speed and kicks nothing.
            if (groundedNow != wasGroundedForAirPose)
            {
                float edgeSpeed = groundedNow
                    ? Mathf.Abs(lastAirborneVerticalSpeed)
                    : Mathf.Max(source.VerticalSpeed, 0f);
                chain.KickAirPose(springs, Mathf.Clamp01(
                    edgeSpeed / Mathf.Max(airPoseSpeedReference, 0.1f)));
            }

            wasGroundedForAirPose = groundedNow;
            lastAirborneVerticalSpeed = source.VerticalSpeed;

            for (int i = 0; i < poseShifts.Count; i++)
            {
                chain.SetPoseShiftTarget(springs, poseShifts[i].bone, poseShifts[i].degrees);
            }
            // Commands can arrive while the rig is disabled for a full-body clip. Settle
            // after applying them, and after any suppression transition reset above.
            if (samplingRecoveryIdle) chain.ResetMotion(settlePoseShift: true);

            chain.Tick(
                dt, springs,
                AirPose.SpringDrive(authored
                    ? Vector3.up * source.Acceleration.y + momentumAcceleration * 2.4f
                    : source.Acceleration) + fling,
                bodyWeight, true, stridePhase, gaitAmount, airborneLift, authored);
            // Use actual foot separation, not GaitPhase: support delays may hold that phase
            // at whole/half cycles, where a sine pump is exactly zero. This also works sideways
            // and backwards while the forward-only source clips are faded out.
            Vector3 armTravel = Vector3.ProjectOnPlane(source.WorldVelocity, Vector3.up);
            float footCounterSwing = armTravel.sqrMagnitude > .0001f
                ? Mathf.Clamp(Vector3.Dot(planner.Left.Position - planner.Right.Position + right * metrics.StanceWidth,
                    armTravel.normalized) / Mathf.Max(strideLength * .5f, .01f), -1f, 1f) : 0f;
            // Blend reversal across backward diagonals rather than flipping the target
            // abruptly at one velocity threshold. The native arm base continues through it.
            float forwardTravel = armTravel.sqrMagnitude > .0001f
                ? Vector3.Dot(armTravel.normalized, facing) : 1f;
            footCounterSwing *= 2f * Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(-.35f, .1f, forwardTravel)) - 1f;
            float shoulderTarget = authored && source.IsGrounded
                ? footCounterSwing * Mathf.Lerp(10f, 28f, locomotionPose.ArmRunBlend)
                    * Mathf.Lerp(1f, .35f, lateralGaitWeight)
                    * Mathf.Clamp01(speedNow / Mathf.Max(strideLength, .1f))
                    * (1f - authoredArmWeight * .5f) * Mathf.Lerp(1f, .4f, crawlWeight) : 0f;
            shoulderSwing = Mathf.Lerp(shoulderSwing, shoulderTarget, 1f - Mathf.Exp(-dt / .07f));
            if (authored && !suppressed && !ZoneWeight.Silences(bodyWeight))
            {
                if (leftUpperArm != null)
                    leftUpperArm.rotation = Quaternion.AngleAxis(shoulderSwing * bodyWeight, right)
                        * leftUpperArm.rotation;
                if (rightUpperArm != null)
                    rightUpperArm.rotation = Quaternion.AngleAxis(-shoulderSwing * bodyWeight, right)
                        * rightUpperArm.rotation;
            }
            // Rotate the upper torso around the travel-right axis, leaving pelvis/foot IK grounded.
            if (authored && !suppressed && !ZoneWeight.Silences(bodyWeight))
            {
                Transform chest = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Chest)
                    ?? DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Spine);
                if (chest != null)
                    chest.rotation = Quaternion.AngleAxis(lateralLean * bodyWeight, facing)
                        * Quaternion.AngleAxis(turningLag * bodyWeight, Vector3.up)
                        * Quaternion.AngleAxis((runningLean + crawlChestPitch * crawlWeight + WatcherStyleMotionSource.CrouchTorsoPitch * crouchWeight) * bodyWeight, right) * chest.rotation;
                Quaternion armLag = Quaternion.AngleAxis(turningLag * .5f * bodyWeight, Vector3.up)
                    * Quaternion.AngleAxis(armMomentum * bodyWeight, right);
                if (leftUpperArm != null) leftUpperArm.rotation = armLag * leftUpperArm.rotation;
                if (rightUpperArm != null) rightUpperArm.rotation = armLag * rightUpperArm.rotation;
            }
            if (authored && !suppressed && crawlWeight > 0f && !ZoneWeight.Silences(bodyWeight))
            {
                // Authoring poses are restored every frame by HybridLocomotionPose; this layer cannot accumulate.
                float amount = crawlWeight * bodyWeight;
                Transform head = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Head);
                if (head != null)
                {
                    // Cancel the posture bend before blending, so entry/exit cannot add a second head nod.
                    head.rotation = Quaternion.AngleAxis(-(crawlPelvisPitch + crawlChestPitch - 10f) * amount, right) * head.rotation;
                    Quaternion incoming = Quaternion.Inverse(transform.rotation) * head.rotation;
                    if (!crawlHeadSeeded)
                    {
                        crawlHeadShown = incoming;
                        crawlHeadSeeded = true;
                    }
                    Quaternion targetHead = Quaternion.AngleAxis(10f * amount, Vector3.right) * crawlHeadRest;
                    crawlHeadShown = Quaternion.Slerp(crawlHeadShown, targetHead,
                        1f - Mathf.Exp(-Mathf.Max(0f, dt) / Mathf.Max(.02f, crawlHeadResponse)));
                    head.rotation = Quaternion.Slerp(head.rotation, transform.rotation * crawlHeadShown, amount);
                }
                if (occupiedHands == 1)
                    ApplySneakArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, facing, right, amount);
            }
            if (authored && crouchWeight > 0f && CharacterBones.Resolve(animator, HumanBodyBones.Head) is Transform crouchHead)
                crouchHead.rotation = Quaternion.AngleAxis(-WatcherStyleMotionSource.CrouchTorsoPitch * crouchWeight * bodyWeight, right) * crouchHead.rotation;
            if (!suppressed && SeatedSurfaceHeight is float seatSurface && !ZoneWeight.Silences(bodyWeight))
            {
                // Shift the shoulders over the rear palm targets to keep them within arm reach.
                if (CharacterBones.Resolve(animator, HumanBodyBones.Spine) is Transform spine)
                {
                    var lean = Quaternion.AngleAxis(-16f, right);
                    spine.rotation = lean * spine.rotation;
                    if (CharacterBones.Resolve(animator, HumanBodyBones.Head) is Transform head)
                        head.rotation = Quaternion.Inverse(lean) * head.rotation;
                }
                bool heldInLeft = occupiedHands == 1 && crawlItems.UsesLeftHand;
                if (occupiedHands == 0 || occupiedHands == 1 && !heldInLeft)
                    RestSeatedHand(leftArmClearance, seatSurface, -right, facing);
                if (occupiedHands == 0 || heldInLeft)
                    RestSeatedHand(rightArmClearance, seatSurface, right, facing);
            }
            else if (!suppressed && !ZoneWeight.Silences(bodyWeight) && armSpreadDegrees > 0f
                && leftUpperArm != null && rightUpperArm != null)
            {
                Vector3 centre = (leftUpperArm.position + rightUpperArm.position) * .5f;
                Vector3 across = (rightUpperArm.position - leftUpperArm.position).normalized;
                Vector3 up = Vector3.ProjectOnPlane(centre - hipsBone.position, across).normalized;
                Vector3 forward = Vector3.Cross(across, up).normalized;
                float halfWidth = Vector3.Distance(leftUpperArm.position, rightUpperArm.position) * .5f;
                leftArmClearance.Apply(-across, up, forward, hipsBone.position, centre, halfWidth,
                    armSpreadDegrees, dt, samplingRecoveryIdle, bodyWeight);
                rightArmClearance.Apply(across, up, forward, hipsBone.position, centre, halfWidth,
                    armSpreadDegrees, dt, samplingRecoveryIdle, bodyWeight,
                    carriedObject, carriedCentre, carriedRadius, carriedTorsoMargin);
            }
            else
            {
                leftArmClearance?.Reset();
                rightArmClearance?.Reset();
            }
            if (authored && !suppressed && !ZoneWeight.Silences(bodyWeight))
            {
                if (crawlHands == null) crawlHands = new CrawlHands(animator, transform);
                crawlHands.Apply(dt, crawlWeight * bodyWeight, facing, source.GroundPoint, source.WorldVelocity,
                    planner.Left.Swinging, planner.Right.Swinging, groundMask, crawlPalmLift, crawlHandStepSeconds, occupiedHands);
            }
            else crawlHands?.Reset();
            if (crawlWeight <= .001f || suppressed) crawlHeadSeeded = false;
            if (!samplingRecoveryIdle)
            {
                bool stationary = source.IsGrounded && !planner.Hanging
                    && Vector3.ProjectOnPlane(source.WorldVelocity, Vector3.up).sqrMagnitude < .0009f
                    && Mathf.Abs(source.YawRate) < .03f && !planner.Left.Swinging && !planner.Right.Swinging;
                stationarySeconds = stationary ? stationarySeconds + Time.deltaTime : 0f;
                if (stationarySeconds >= .35f)
                {
                    Quaternion inverse = Quaternion.Inverse(transform.rotation);
                    standingLeftOffset = inverse * (planner.Left.Position - source.GroundPoint);
                    standingRightOffset = inverse * (planner.Right.Position - source.GroundPoint);
                    standingPlaneOffset = inverse * (planner.PlantGround - source.GroundPoint);
                    standingLeftNormal = inverse * planner.Left.Normal;
                    standingRightNormal = inverse * planner.Right.Normal;
                    standingPlantBias = planner.PlantBias;
                    hasStandingPlants = true;
                }
            }

        }

        /// <summary>
        /// Where the torso is along its ease across the current pose cell, 0..1.
        ///
        /// Nominal cell length is <c>1/poseFps</c>; a cell cut short by a step's forced tick simply
        /// restarts the ease from the shown pose (see the capture at the tick). At
        /// <see cref="torsoSmoothing"/> 0 this is a constant 1 — the held solve, applied the frame
        /// it lands, exactly the pre-tween behaviour.
        /// </summary>
        private float TorsoTweenT()
        {
            // Live pose mode has nothing to ease BETWEEN: at poseFps <= 0 every frame is a tick
            // and each solve must land the frame it is made. Left engaged, the Max() below turns
            // "live" into a phantom one-second cell and the applied torso becomes an exponential
            // filter with a ~1 s time constant — squats and leans fading in over a second on the
            // exact setting that promises no quantisation at all.
            if (poseFps <= 0)
            {
                return 1f;
            }

            float cell = Mathf.Clamp01(sinceHipsSolve * Mathf.Max(poseFps, 1f));
            return Mathf.Lerp(1f, cell, Mathf.Clamp01(torsoSmoothing));
        }

        /// <param name="bodyOffPlant">How far the capsule's own ground plane has fallen below (or
        /// risen above) the plane the held feet were solved against, which is nonzero only while
        /// <c>FootPlanner</c> is holding a plant through a contact dropout. Added to the pelvis
        /// rather than folded into the solve, because it is the one quantity design/12 marks as not
        /// quantised — the hips following the root — and because the solve has to keep measuring
        /// the feet from the plane they are actually standing on. See
        /// <see cref="FootPlanner.PlantGround"/>.</param>
        public static float SneakHipHeight(float baseHeight, float higherFoot, float lowering, float clearance)
        {
            // On a high step, stop lowering before the shorter leg can fold through itself.
            return Mathf.Min(baseHeight, Mathf.Max(baseHeight - Mathf.Max(0f, lowering), higherFoot + clearance));
        }

        private void RestSeatedHand(ArmPoseClearance arm, float surface, Vector3 outward, Vector3 facing)
        {
            var wrist = hipsBone.position + (outward * .82f - facing * .42f) * metrics.Thigh;
            wrist.y = surface + .025f;
            arm?.RestAt(wrist, outward * .6f - facing, (facing + outward * .15f).normalized);
        }

        private void ApplySneakArm(HumanBodyBones upperSlot, HumanBodyBones lowerSlot, HumanBodyBones handSlot,
            Vector3 facing, Vector3 right, float weight)
        {
            Transform upper = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, upperSlot);
            Transform lower = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, lowerSlot);
            Transform hand = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, handSlot);
            if (upper == null || lower == null || hand == null) return;
            upper.rotation = Quaternion.AngleAxis(-10f * weight, right) * upper.rotation;
            Vector3 current = hand.position - lower.position;
            if (current.sqrMagnitude < .000001f) return;
            Vector3 desired = (facing * .8f - Vector3.up * .35f).normalized;
            Quaternion bend = Quaternion.FromToRotation(current.normalized, desired);
            lower.rotation = Quaternion.Slerp(Quaternion.identity, bend, weight * .4f) * lower.rotation;
        }

        private void ApplyHips(
            Vector3 facing, float bodyOffPlant, HipsSolver.Result shown, float shownSway, bool authoredBase = false)
        {
            if (ZoneWeight.Silences(legWeight))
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
            if (!authoredBase && hipsWritten
                && ZoneWeight.IsOwnOutput(hipsBone.localPosition, hipsLastLocalPosition)
                && ZoneWeight.IsOwnOutput(hipsBone.localRotation, hipsLastLocalRotation))
            {
                hipsBone.localPosition = hipsRestLocalPosition;
                hipsBone.localRotation = hipsRestLocalRotation;
            }

            Vector3 right = Vector3.Cross(Vector3.up, facing).normalized;

            // heldGround, not the live ground point. The height was solved as a height above the
            // plane the held feet were measured from, so that is the plane it goes back onto; see
            // heldGround for what a cell of ramp costs when the two are allowed to differ.
            Vector3 target = hipsBone.position;
            target.y = Mathf.Lerp(
                hipsBone.position.y, SneakHipHeight(heldGround.y + shown.Height + bodyOffPlant,
                    Mathf.Max(heldLeftFoot.y, heldRightFoot.y),
                    metrics.Scaled(crawlLowering * crawlWeight + WatcherStyleMotionSource.CrouchLowering * crouchWeight),
                    Mathf.Abs(metrics.Thigh - metrics.Shin) + metrics.Scaled(.04f)), legWeight);
            target += right * (shownSway * legWeight * Mathf.Lerp(1f, .25f, sneakWeight));
            hipsBone.position = target;

            // About the character's own right and forward, not world X and Z. Applied about world
            // axes the lean is only correct when the character faces +Z: at 90 degrees of yaw a
            // forward acceleration leans it sideways, and at 180 it leans backwards.
            Quaternion lean = Quaternion.AngleAxis((shown.Pitch + crawlPelvisPitch * crawlWeight) * legWeight, right)
                              * Quaternion.AngleAxis(shown.Roll * legWeight, facing)
                              * Quaternion.AngleAxis(shown.YawLag * legWeight, Vector3.up);
            hipsBone.rotation = lean * hipsBone.rotation;

            hipsLastLocalPosition = hipsBone.localPosition;
            hipsLastLocalRotation = hipsBone.localRotation;
            hipsWritten = true;
        }

        /// <summary>
        /// One leg, solved at full strength and then blended against the incoming pose by
        /// <see cref="legWeight"/> — the same thing that weight means on the pelvis, where it is a
        /// Lerp on the height and a scale on pitch, roll and yaw lag.
        ///
        /// It used to be a boolean here: below the threshold skip, above it write the solve at full
        /// strength. Partial weight is a designed case and not an edge — the rebase guard above
        /// exists for nothing else — so at weight 0.5 that gave a half-placed pelvis with both legs
        /// solved 100% against it, which is a pose no zone mask ever asked for.
        ///
        /// Blended on the local rotations, which is what an Animator mask does and what makes the
        /// blend independent of the parent: writing the parent's blended rotation first moves the
        /// children in world, but their locals — the things being blended — do not move with it.
        /// </summary>
        private void ApplyLeg(ref LegBones leg, Vector3 footTarget, Vector3 footNormal, Vector3 facing,
            float authoredWeight = 0f, FootPlanner.Foot plannedFoot = default)
        {
            if (!leg.IsBound || ZoneWeight.Silences(legWeight))
            {
                return;
            }

            // The same rebase, and the same reason, as ApplyHips: when nothing else posed these
            // bones the "incoming" rotation is this component's own output from last frame, and
            // blending toward the solve from there is an exponential that converges on full
            // strength within a few frames. Recognise our own untouched output and blend from the
            // rest pose instead, so a partial weight means the same thing with and without an
            // Animator. All three bones together, because they are written together.
            if (leg.Written
                && ZoneWeight.IsOwnOutput(leg.Upper.localRotation, leg.UpperLast)
                && ZoneWeight.IsOwnOutput(leg.Lower.localRotation, leg.LowerLast)
                && ZoneWeight.IsOwnOutput(leg.Foot.localRotation, leg.FootLast))
            {
                leg.Upper.localRotation = leg.UpperRest;
                leg.Lower.localRotation = leg.LowerRest;
                leg.Foot.localRotation = leg.FootRest;
            }

            Quaternion incomingUpper = leg.Upper.localRotation;
            Quaternion incomingLower = leg.Lower.localRotation;
            Quaternion incomingFoot = leg.Foot.localRotation;

            // Pulled onto the reach envelope first, measured from the joint the chain actually
            // starts at — every reservation upstream of this is a prediction made from last pose
            // tick's feet, and TwoBoneIk answers whatever is left over by straightening the leg
            // rather than by failing. See ReachEnvelope for what the residues are.
            footTarget = ReachEnvelope.Clamp(leg.Upper.position, footTarget, metrics.ReachLimit);

            Quaternion authoredFootRotation = leg.Foot.rotation;
            Vector3 kneePole = Vector3.ProjectOnPlane(leg.Lower.position - leg.Upper.position,
                leg.Foot.position - leg.Upper.position);
            // Authored knee direction survives IK, while the planter still owns contact and reach.
            Vector3 bend = kneePole.sqrMagnitude > .00001f && Vector3.Dot(kneePole.normalized, facing) > .2f
                ? Vector3.Slerp(facing, kneePole.normalized, authoredWeight) : facing;
            Vector3 mid, end;
            TwoBoneIk.Solve(leg.Upper.position, metrics.Thigh, metrics.Shin, footTarget, bend, out mid, out end);

            leg.Upper.rotation =
                Quaternion.FromToRotation(leg.Lower.position - leg.Upper.position, mid - leg.Upper.position)
                * leg.Upper.rotation;
            leg.Lower.rotation =
                Quaternion.FromToRotation(leg.Foot.position - leg.Lower.position, end - mid)
                * leg.Lower.rotation;
            // The sole axis was measured off this rig's bind pose, never taken to be the bone's
            // local +Y — see MeasureSoleAxis. Corrective rather than additive, like the two lines
            // above it: once the sole lies on the normal, FromToRotation is the identity.
            leg.Foot.rotation =
                Quaternion.FromToRotation(leg.Foot.TransformDirection(leg.SoleAxis), footNormal)
                * leg.Foot.rotation;

            // The sole alignment is the MINIMAL rotation and says nothing about yaw, so the toe
            // direction inherited whatever twist the chain above carried — the feet visibly
            // turned and pitched their toes into the ground. Second correction, about the surface
            // normal only (both vectors are flattened into the surface plane, so FromToRotation
            // between them IS a rotation about the normal): steer the measured toe axis to the
            // character's facing on the ground plane.
            Vector3 toeNow = Vector3.ProjectOnPlane(
                leg.Foot.TransformDirection(leg.ToeAxis), footNormal);
            Vector3 toeWanted = Vector3.ProjectOnPlane(facing, footNormal);
            if (toeNow.sqrMagnitude > 1e-8f && toeWanted.sqrMagnitude > 1e-8f)
            {
                leg.Foot.rotation =
                    Quaternion.FromToRotation(toeNow.normalized, toeWanted.normalized)
                    * leg.Foot.rotation;
            }

            // Preserve authored toe roll in mid-swing; exact surface alignment at lift-off/landing.
            float toeRoll = plannedFoot.Swinging
                ? Mathf.Sin(Mathf.Clamp01(plannedFoot.SwingProgress) * Mathf.PI) * authoredWeight : 0f;
            leg.Foot.rotation = Quaternion.Slerp(leg.Foot.rotation, authoredFootRotation, toeRoll);

            // Unconditionally, with no `if (legWeight < 1f)` around it. ZoneWeight.Blend already
            // short-circuits full weight to exactly the solved rotation, so the guard bought
            // nothing and cost the one thing that matters here: it was an untested branch in the
            // middle of the only zone-mask behaviour this component has, and deleting it left every
            // ZoneWeight test green while the legs ran at full strength under a partial mask.
            leg.Upper.localRotation = ZoneWeight.Blend(incomingUpper, leg.Upper.localRotation, legWeight);
            leg.Lower.localRotation = ZoneWeight.Blend(incomingLower, leg.Lower.localRotation, legWeight);
            leg.Foot.localRotation = ZoneWeight.Blend(incomingFoot, leg.Foot.localRotation, legWeight);

            leg.UpperLast = leg.Upper.localRotation;
            leg.LowerLast = leg.Lower.localRotation;
            leg.FootLast = leg.Foot.localRotation;
            leg.Written = true;
        }

        private void OnDisable()
        {
            locomotionPose?.Dispose();
            locomotionPose = null;
            sneakWeight = crawlWeight = crouchWeight = 0f;
            crawlHeadSeeded = false;
            crawlHands?.Reset();
            momentumAcceleration = Vector3.zero;
            runningLean = turningLag = armMomentum = shoulderSwing = lateralGaitWeight = lateralLean = 0f;
            leftArmClearance?.Reset();
            rightArmClearance?.Reset();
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

            // The held plane for the pelvis line, so the gizmo shows where the pelvis actually is,
            // and the live one for the ground marker, so the gap between them is visible rather
            // than hidden.
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(heldGround, heldGround + Vector3.up * heldHips.Height);
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(GroundPoint(), metrics.Scaled(0.04f));
        }
    }
}
