using UnityEngine;

namespace UHPA.Gait
{
    /// <summary>Capture on the main thread, then copy the value snapshot into jobs.</summary>
    [CreateAssetMenu(menuName = "UHPA/Gait Cycle Profile")]
    public sealed class UHPAGaitProfile : ScriptableObject
    {
        [Header("Walls (§6a; clearance and hold hypotheses)")]
        [SerializeField, Range(.02f,.3f), Tooltip("Seconds to reach the wall before the planted hold; reference-informed timing hypothesis.") ]
        private float wallBraceReachSeconds = .08f;
        [SerializeField, Range(.02f,.5f), Tooltip("Seconds to release and return from the brace; timing hypothesis.") ]
        private float wallBraceReturnSeconds = .12f;
        [SerializeField, Range(0f,1f), Tooltip("Palm height below shoulder divided by measured upper-arm length; chest-height pose hypothesis.") ]
        private float wallBraceShoulderDropFraction = .5f;
        [SerializeField, Range(.5f,.98f), Tooltip("Farthest reachable wall as a fraction of measured arm reach; keeps an elbow flexion reserve.") ]
        private float wallBraceReachFraction = .9f;
        [SerializeField, Range(.3f,1f), Tooltip("Low hand probe drop below shoulder divided by measured arm reach.") ]
        private float wallProbeHandDropFraction = .8f;
        [SerializeField, Range(.1f,2f), Tooltip("Minimum side-probe lead/trail divided by leg reach; measured arm reach may require more.") ]
        private float wallProbeLookaheadFraction = .5f;

        [SerializeField, Range(.001f,.2f), Tooltip("Complete sole clearance from a tall vertical face, divided by leg reach.")]
        private float wallFootClearanceFraction = .05f;
        [SerializeField, Range(.001f,.2f), Tooltip("Free-hand surface clearance divided by leg reach.")]
        private float wallHandClearanceFraction = .03f;
        [SerializeField, Range(.3f,.5f), Tooltip("Fully planted wall-palm duration in seconds, excluding reach and return; hypothesis.")]
        private float wallBraceSeconds = .4f;
        [SerializeField, Range(.01f,1f), Tooltip("Minimum pre-stop speed squared / gravity / leg reach; separates walk from slow approach.")]
        private float wallBraceFroude = .15f;
        [SerializeField, Range(0f,10f), Tooltip("Small backward trunk lean during the wall brace; hypothesis.")]
        private float wallBraceLeanDegrees = 4f;

        [Header("Healthy crawl")]
        [SerializeField, Range(.001f,.1f), Tooltip("Crawl speed squared divided by gravity times leg reach; balance hypothesis.")]
        private float crawlFroude = .03f;
        [SerializeField, Range(.1f,.5f), Tooltip("Distance per crawl cycle divided by leg reach.")]
        private float crawlStrideFraction = .8f;
        [SerializeField, Range(.1f,1f), Tooltip("Speed multiplier with one occupied hand.")]
        private float crawlHeldSpeedFactor = .7f;
        [SerializeField, Range(.1f,1f), Tooltip("Speed multiplier per missing leg (three supports). Unvalidated balance hypothesis: reuses the one-hand factor.")]
        private float crawlMissingLegSpeedFactor = .7f;
        [SerializeField, Range(.05f,2f), Tooltip("Seconds to blend between standing and crawl pose.")]
        private float crawlTransitionSeconds = .4f;
        [SerializeField, Range(.001f,.1f), Tooltip("Fallback palm sole depth divided by leg reach.")]
        private float crawlPalmOffsetFraction = .025f;
        [SerializeField, Range(.25f,1.5f), Tooltip("Crawl cadence on stairs over the flat cadence. The stairs speed cap is this times stair stride over profile stride (one tread per cycle). Hypothesis 1.")]
        private float crawlStairCadenceFraction = 1f;
        [Header("Motion (§1–5)")]
        [SerializeField, Range(0.001f, 1f), Tooltip("Exponential velocity response time in seconds.")]
        private float speedResponseSeconds = 0.12f;
        [SerializeField, Range(0.1f, 30f), Tooltip("Gravity used for dimensionless Froude speed, in metres per second squared.")]
        private float gravity = 9.81f;
        [SerializeField, Range(0.01f, 3f), Tooltip("Enter running above this Froude number.")]
        private float runEnterFroude = 0.55f;
        [SerializeField, Range(0f, 3f), Tooltip("Return to walking below this Froude number.")]
        private float runExitFroude = 0.45f;
        [SerializeField, Range(0.001f, 0.2f), Tooltip("Idle speed divided by sqrt(gravity times leg reach).")]
        private float idleSpeedFraction = 0.05f;
        [SerializeField, Range(0.001f, 1f), Tooltip("Idle yaw threshold in radians per second.")]
        private float idleYawRate = 0.15f;
        [SerializeField, Range(0.1f, 5f), Tooltip("Alexander stride coefficient.")]
        private float strideCoefficient = 2.3f;
        [SerializeField, Range(0.05f, 1f), Tooltip("Alexander Froude exponent.")]
        private float strideExponent = 0.3f;
        [SerializeField, Range(0.01f, 4f), Tooltip("Minimum walking stride divided by leg reach.")]
        private float walkStrideMinFraction = 0.4f;
        [SerializeField, Range(0.01f, 4f), Tooltip("Maximum walking stride divided by leg reach.")]
        private float walkStrideMaxFraction = 2f;
        [SerializeField, Range(0.01f, 5f), Tooltip("Minimum running stride divided by leg reach.")]
        private float runStrideMinFraction = 0.8f;
        [SerializeField, Range(0.01f, 5f), Tooltip("Maximum running stride divided by leg reach.")]
        private float runStrideMaxFraction = 3f;
        [SerializeField, Range(0.05f, 4f), Tooltip("Minimum walking strides per second.")]
        private float walkFrequencyMin = 0.6f;
        [SerializeField, Range(0.05f, 4f), Tooltip("Maximum walking strides per second.")]
        private float walkFrequencyMax = 1.2f;
        [SerializeField, Range(0.05f, 5f), Tooltip("Minimum running strides per second.")]
        private float runFrequencyMin = 1.2f;
        [SerializeField, Range(0.05f, 5f), Tooltip("Maximum running strides per second.")]
        private float runFrequencyMax = 1.8f;
        [SerializeField, Range(0.1f, 1f), Tooltip("Backward stride multiplier.")]
        private float backwardStrideFactor = 0.7f;
        [SerializeField, Range(0.05f, 2f), Tooltip("Maximum sideways stride divided by leg reach.")]
        private float sidewaysStrideMaxFraction = 0.6f;
        [SerializeField, Range(0.01f, 0.25f), Tooltip("Maximum cycle advance per caller frame before a soft reset.")]
        private float phaseAdvanceMax = 0.25f;
        [SerializeField, Range(0.5f, 0.9f), Tooltip("Walking duty factor at zero speed.")]
        private float walkDutySlow = 0.65f;
        [SerializeField, Range(0.5f, 0.9f), Tooltip("Walking duty factor at the walk Froude limit.")]
        private float walkDutyFast = 0.55f;
        [SerializeField, Range(0.01f, 3f), Tooltip("Froude range for walking duty factor.")]
        private float walkDutyFroude = 0.5f;
        [SerializeField, Range(0.1f, 0.49f), Tooltip("Running duty factor at the start of its Froude range.")]
        private float runDutySlow = 0.42f;
        [SerializeField, Range(0.1f, 0.49f), Tooltip("Running duty factor at the end of its Froude range.")]
        private float runDutyFast = 0.3f;
        [SerializeField, Range(0f, 3f), Tooltip("Start of the running duty Froude range.")]
        private float runDutyFroudeStart = 0.5f;
        [SerializeField, Range(0.01f, 5f), Tooltip("Width of the running duty Froude range.")]
        private float runDutyFroudeRange = 2.5f;
        [SerializeField, Range(0.001f, 1f), Tooltip("Exponential stride, cadence and duty response time in seconds.")]
        private float gaitResponseSeconds = 0.2f;
        [Header("Feet (§6–8)")]
        [SerializeField, Range(0f, 2f), Tooltip("Gain for the velocity-change capture correction.")]
        private float capturePointGain = 0.5f;
        [SerializeField, Range(0.1f, 0.9f), Tooltip("Freeze the landing anchor at this swing fraction.")]
        private float retargetUntil = 0.7f;
        [SerializeField, Range(0.25f, 1f), Tooltip("Minimum distance from the centre line divided by hip width.")]
        private float minimumHalfWidthFraction = 0.5f;
        [SerializeField, Range(0.001f, 0.5f), Tooltip("Swing height divided by leg reach.")]
        private float footLiftFraction = 0.08f;
        [SerializeField, Range(0.26f, 0.8f), Tooltip("Swing fraction of maximum clearance.")]
        private float swingPeak = 0.4f;
        [SerializeField, Range(0f, 1f), Tooltip("Clearance multiplier at zero Froude speed.")]
        private float liftSpeedBase = 0.6f;
        [SerializeField, Range(0.01f, 3f), Tooltip("Froude speed for full swing clearance.")]
        private float liftFroude = 0.5f;
        [SerializeField, Range(1f, 3f), Tooltip("Running clearance multiplier.")]
        private float runLiftFactor = 1.5f;
        [SerializeField, Range(0f, 45f), Tooltip("Walking heel strike pitch, positive toe up.")]
        private float walkHeelDegrees = 12f;
        [SerializeField, Range(0f, 60f), Tooltip("Walking toe off pitch magnitude.")]
        private float walkToeDegrees = 30f;
        [SerializeField, Range(0f, 45f), Tooltip("Running heel strike pitch, positive toe up.")]
        private float runHeelDegrees = 4f;
        [SerializeField, Range(0f, 60f), Tooltip("Running toe off pitch magnitude.")]
        private float runToeDegrees = 35f;
        [SerializeField, Range(0.01f, 0.4f), Tooltip("Stance fraction ending the heel strike.")]
        private float heelRollEnd = 0.15f;
        [SerializeField, Range(0.5f, 0.99f), Tooltip("Stance fraction starting toe off.")]
        private float toeRollStart = 0.7f;
        [SerializeField, Range(0.05f, 0.3f), Tooltip("Fallback sole length divided by body height.")]
        private float footLengthHeightFraction = 0.15f;
        [SerializeField, Range(1f, 240f), Tooltip("Pitch slew limit; at most two degrees per 120 Hz sample.")]
        private float rollRateDegrees = 240f;
        [SerializeField, Range(10f, 60f), Tooltip("Weight-bearing ankle dorsiflexion limit (shin over foot, from the bind pose). Beyond it the heel rises onto the toes. 40 deg: weight-bearing lunge norm (Bennell et al. 1998) and the mean peak on a 30 deg incline (Robbins, Grimmitt & Hoogkamer, UMass).")]
        private float ankleDorsiflexionDegrees = 40f;
        [SerializeField, Range(20f, 80f), Tooltip("Obstacle swing plantarflexion bound. AMSSM reference range 40-50 degrees; 50 also retains the existing terrain acceptance bound. Profile choice, not a universal human maximum.")]
        private float anklePlantarflexionDegrees = 50f;
        [SerializeField, Range(0f, 60f), Tooltip("Foot inversion limit (sole turned inward) when a foot follows a side slope. 35 deg: AAOS normal range of motion.")]
        private float ankleInversionDegrees = 35f;
        [SerializeField, Range(0f, 45f), Tooltip("Foot eversion limit (sole turned outward). 15 deg: AAOS normal range of motion. Beyond the limits the foot rests on its edge.")]
        private float ankleEversionDegrees = 15f;
        [SerializeField, Range(0f, 0.3f), Tooltip("Half-life (s) of the critically damped spring that smooths the pelvis target, so phase restarts and landing re-plans do not jump it. 0 disables. Leg reach still caps the smoothed height.")]
        private float pelvisSmoothingHalfLife = 0.05f;
        [Header("Footholds (terrain §2/§6 — initial hypotheses)")]
        [SerializeField, Range(0f, .1f), Tooltip("Clearance above the measured terrain while an unsupported landing is replanned; divided by measured leg length (terrain §3 hypothesis).")]
        private float footholdClearanceFraction = .04f;
        [SerializeField, Range(.01f, .5f), Tooltip("Largest local height change classified as rough ground, divided by measured leg length; larger steps keep the stair planner.")]
        private float roughGroundHeightFraction = .2f;
        [SerializeField, Range(.5f, 1f), Tooltip("Minimum supported sole sample fraction; exposed edges require all four samples.")]
        private float footholdSupportFraction = .75f;
        [SerializeField, Range(.001f, .05f), Tooltip("Sole plane agreement divided by measured leg length.")]
        private float footholdPlaneToleranceFraction = .02f;
        [SerializeField, Range(0f, 60f), Tooltip("Maximum candidate surface slope in degrees.")]
        private float footholdSlopeDegrees = 35f;
        [SerializeField, Range(.01f, .3f), Tooltip("First candidate offset divided by current stride. Second offset is twice this.")]
        private float footholdOffsetFraction = .15f;
        [SerializeField, Range(.01f, .5f), Tooltip("Side candidate offset divided by measured hip width.")]
        private float footholdSideOffsetFraction = .1f;
        [SerializeField, Range(1f, 1.2f), Tooltip("Maximum same-foot gap chord relative to the maximum ordinary stride. Reach still limits it.")]
        private float gapStepExtension = 1.2f;
        [SerializeField, Range(0f, .02f), Tooltip("Small surface-height changes divided by measured leg length are filtered.")]
        private float microTerrainFraction = .01f;
        [SerializeField, Range(0f, .3f), Tooltip("Micro-surface filtering half-life in seconds; upward clearance is never delayed.")]
        private float microTerrainHalfLife = .05f;
        [SerializeField, Range(0f, 1f), Tooltip("Torso lean toward the slope or stair pitch along the walking direction, as a fraction of it (terrain spec §4: 0.5, a hypothesis). Uphill and up stairs the trunk leans forward (Leroux, Fung & Barbeau 2002; stair ascent at least twice the level-walking flexion); down slopes it leans back; down stairs it stays upright.")]
        private float terrainLeanFraction = 0.5f;
        [SerializeField, Range(0f, 20f), Tooltip("Largest backward torso lean walking down a slope (terrain spec §4: 8 deg). Leroux et al. 2002: the trunk tilts back progressively with the downhill grade.")]
        private float downhillLeanMaxDegrees = 8f;
        [SerializeField, Range(1f, 45f), Tooltip("Force walking when the grade along actual travel is below minus this angle. Terrain spec §4 policy hypothesis (15 degrees), not a measured human gait transition. Downhill stability: Hunter et al. 2010, PMID 20399434.")]
        private float downhillRunLimitDegrees = 15f;
        [SerializeField, Range(0f, 10f), Tooltip("Grade must recover this many degrees before running resumes. Terrain spec §4 hysteresis hypothesis (3 degrees); avoids toggling near the limit.")]
        private float downhillRunHysteresisDegrees = 3f;
        [SerializeField, Range(0f, 8f), Tooltip("Down stairs the head pitches toward the treads this many steps ahead (Zietz & Hollands 2009: about 3), only by the extra angle compared with level ground at that distance; the eyes cover the rest. 0 disables.")]
        private float stairGazeTreads = 3f;
        [SerializeField, Range(.1f, 1f), Tooltip("Above this riser / leg length, the trailing foot joins the leading foot on each tread. Terrain spec §5 hypothesis: .45 L. Step-to lead/trail asymmetry: Reid et al. 2007, PMID 17986909.")]
        private float stairStepToRiseFraction = .45f;
        [SerializeField, Range(0.1f, 1f), Tooltip("Highest surface a walking foot steps onto or over, fraction of leg length (terrain spec §3: 0.5, the knee up to the hip). Higher is a wall: the foot stays on its own level in front of it (climbing it is the mantle's job).")]
        private float stepOverFraction = 0.5f;
        [SerializeField, Range(.5f, 3f), Tooltip("Forward terrain scan / measured leg length; 2.25 L lets a swing see a 0.6 L wide box with its far floor before the swing before take-off starts (a 1.5 L horizon admitted the box mid-swing and popped the foot 0.29 L in one frame). Engineering horizon, not a human limit.")]
        private float obstacleLookaheadFraction = 2.25f;
        [SerializeField, Range(.005f, .2f), Tooltip("Whole-sole obstacle clearance / L. Terrain spec safety hypothesis; lead and trail are checked independently (Patla 1996, Loverro 2013).")]
        private float obstacleClearanceFraction = .04f;
        [SerializeField, Range(0f, 20f), Tooltip("Toe-up pitch during obstacle crossing, degrees. Terrain spec hypothesis; anatomical ankle limits still apply.")]
        private float obstacleToeUpDegrees = 10f;
        [SerializeField, Range(.005f, .3f), Tooltip("Toe clearance above the obstacle / L. Proportional fit hypothesis informed by human obstacle trajectories; finite limb volumes are verified independently.")]
        private float obstacleToeClearanceFraction = .14f;
        [SerializeField, Range(.1f, .5f), Tooltip("Toe setback before the box / L. .30 L is a project fit hypothesis, not the step-length percentages in Chou & Draganich.")]
        private float obstacleSetbackFraction = .3f;
        [SerializeField, Range(.04f, .5f), Tooltip("Preferred heel setback beyond the back face / L. .2 L is a reference-informed fit; a measured whole-foot minimum is the second candidate when full-limb reach rejects it.")]
        private float obstacleLandingSetbackFraction = .2f;
        [SerializeField, Range(0f, .2f), Tooltip("Anticipatory pelvis rise / L during crossing; bounded by planted-leg reach. Reference-inspired proportional fit hypothesis.")]
        private float obstaclePelvisRiseFraction = .08f;
        [Header("Jump (docs/uhpa/specs/jump.md)")]
        [SerializeField, Range(0f, 1f), Tooltip("Seconds the controller waits after the jump press before taking off, so the crouch shows (user decision 2026-11-08: a short delay; 0 = instant). A human countermovement takes 0.5-0.9 s, too slow for play.")]
        private float jumpTakeoffSeconds = 0.12f;
        [SerializeField, Range(0f, 0.5f), Tooltip("Full preparation depth, fraction of leg length. Reduced by available delay / reference preparation, so the short input window uses a small dip and completes extension on the ground. Halved for running.")]
        private float jumpCrouchFraction = 0.25f;
        [SerializeField, Range(0f, 0.4f), Tooltip("Standing foot lift at apex / leg length. MoCap Online side reference suggests .2-.3 L projected shortening; .25 is the midpoint. Running uses a stride pose from joint angles instead.")]
        private float jumpTuckFraction = 0.25f;
        [SerializeField, Range(0f, 0.5f), Tooltip("Seconds before the host's predicted touchdown over which the legs straighten (knee 14-25 deg at contact, biplane fluoroscopy).")]
        private float jumpPreExtendSeconds = 0.12f;
        [SerializeField, Range(0f, 0.3f), Tooltip("Landing absorption depth of the pelvis at a slow touchdown, fraction of leg length (hypothesis).")]
        private float jumpAbsorbMinFraction = 0.05f;
        [SerializeField, Range(0.05f, 0.5f), Tooltip("Landing absorption depth at the impact speed of a one-leg-length fall, fraction of leg length (spec: 0.3-0.45; DeVita & Skelly 1992). Its duration follows from the impact speed.")]
        private float jumpAbsorbMaxFraction = 0.35f;
        [SerializeField, Range(0f, 90f), Tooltip("Arm swing back during the crouch (hypothesis). Lees et al. 2004: the arm swing adds 10-15 % of jump height; the take-off shoulder angle is among the main determinants of jump height.")]
        private float jumpArmBackDegrees = 45f;
        [SerializeField, Range(0f, 170f), Tooltip("Standing propulsion arm drive; sweeps back/down by apex, then toward neutral before contact. Running uses a separate contralateral drive.")]
        private float jumpArmForwardDegrees = 120f;
        [SerializeField, Range(0f, 60f), Tooltip("Trunk lean forward at the bottom of the crouch and of the landing absorption (hypothesis; the trunk flexes with the hips to keep the centre of mass over the feet).")]
        private float jumpCrouchLeanDegrees = 35f;
        [SerializeField, Range(.05f, .95f), Tooltip("Standing lowering / total preparation: .701 / (.701 + .301), CMJ study PMC11208864. Phase ratio only; the controller delay remains a game-response choice.")]
        private float jumpCompressionFraction = .701f / (.701f + .301f);
        [SerializeField, Range(.05f, .95f), Tooltip("Running single-leg lowering / support: .054 / .233, PMC4234967. Begins propulsion while the foot is still supporting the body.")]
        private float jumpRunningCompressionFraction = .054f / .233f;
        [SerializeField, Range(0f, .5f), Tooltip("Running flight stride blend: .5 gives the full joint-angle pose, 0 neutral legs. Retains the prior half-leg split control; positions are derived from actual segment lengths.")]
        private float jumpSplitFraction = .5f;
        [SerializeField, Range(0f, 40f), Tooltip("Ground-relative landing sole pitch, informed by 21.25-degree anatomical plantarflexion in Heebner 2017 (PMC5763249). The angles differ when the shin is not vertical. Heel settles during absorption; final anatomical ankle range is bounded separately.")]
        private float jumpLandingToeDegrees = 21.25f;
        [Header("Obstacle approach and running hurdle (vault.md)")]
        [SerializeField, Range(0f, 1f), Tooltip("Highest hands-free obstacle / standing hip-to-floor leg height. Conservative mapping of the .55/.60 trochanter-height obstacles in Daniels & Burn 2021; not a biological limit.")]
        private float hurdleMaximumLegFraction = .6f;
        [SerializeField, Range(0f, 2f), Tooltip("Maximum hurdle ballistic rise / segment reach. Same .5 L running jump as the approved station11; geometric clearance chooses less when feasible.")]
        private float hurdleJumpFraction = .5f;
        [SerializeField, Range(0f, 2f), Tooltip("Target low-leap final toe-marker distance / standing leg height: Daniels & Burn 2021 high control mean. Adapted by relative speed; reach limits remain authoritative.")]
        private float hurdleTakeoffLegFraction = .72f;
        [SerializeField, Range(.1f, 3f), Tooltip("Reference v/sqrt(g*standing leg height): pooled approach mean1.03 in Daniels & Burn 2021. Proportional speed scaling of final-foot target is an engineering hypothesis, not their regression law.")]
        private float hurdleReferenceSpeed = 1.03f;
        [SerializeField, Range(.3f, 1f), Tooltip("Begin high-vault approach reduction above this obstacle height / H. Authored hypothesis.")]
        private float vaultSlowHeightFraction = .65f;
        [SerializeField, Range(.5f, 1f), Tooltip("High-vault approach / running speed. Authored .85 hypothesis; hold through traversal, recover after landing.")]
        private float vaultSlowSpeedFraction = .85f;
        [SerializeField, Range(1f, 4f), Tooltip("Approach reduction window in running steps, following anticipatory two-step preparation; high hand-vault mapping is a hypothesis.")]
        private float vaultSlowApproachSteps = 2f;
        [Header("Vault (docs/uhpa/specs/vault.md)")]
        [SerializeField, Range(0.3f, 1f), Tooltip("Maximum obstacle height / H; project eligibility limit, not a measured human limit.")]
        private float vaultMaximumHeightFraction = 1f;
        [SerializeField, Range(0.05f, 0.5f), Tooltip("Maximum obstacle depth / H; project eligibility limit, not a measured human limit.")]
        private float vaultMaximumDepthFraction = .33f;
        [SerializeField, Range(0.1f, 2f), Tooltip("Landing probe offset beyond maximum obstacle depth / L.")]
        private float vaultLandingProbeFraction = .5f;
        [SerializeField, Range(0f, 0.5f), Tooltip("Allowed landing floor height difference / L.")]
        private float vaultLandingStepFraction = .25f;
        [SerializeField, Range(0.1f, 2f), Tooltip("Forward probe base reach / H.")]
        private float vaultLookaheadHeightFraction = .42f;
        [SerializeField, Range(0.05f, 2f), Tooltip("Additional probe reach = speed times this many seconds.")]
        private float vaultLookaheadSeconds = .55f;

        [SerializeField, Range(0f, 0.3f), Tooltip("Obstacle clearance margin / leg reach L; engineering safety allowance, not measured motion.")]
        private float vaultClearanceFraction = 0.05f;
        [SerializeField, Range(0.05f, 2f), Tooltip("Maximum ballistic rise / leg reach L. Cap derived for the measured chest course including the posed limb envelope (1.319 L required, rounded to 1.4 L); a project ability setting, not human biomechanical data.")]
        private float vaultJumpFraction = 1.4f;
        [SerializeField, Range(0f, 80f), Tooltip("Pelvis turn toward the legs' side, degrees. The 10-degree fit lies within SFU0017 frames 148–180 heading magnitudes (0–13 degrees); it is not a copied Euler channel.")]
        private float vaultPelvisYawDegrees = 10f;
        [SerializeField, Range(0f, 80f), Tooltip("Pelvis tilt with legs' side up, degrees. The 50-degree constrained fit follows SFU0017 frames 148–180 frontal tilt (31–50 degrees); final trunk orientation is verified separately.")]
        private float vaultPelvisRollDegrees = 50f;
        [SerializeField, Range(.001f, .2f), Tooltip("Thigh clearance capsule radius / H; engineering collision proxy, not measured mesh bounds.")]
        private float vaultThighRadiusFraction = .05f;
        [SerializeField, Range(.001f, .2f), Tooltip("Shin clearance capsule radius / H; engineering collision proxy, not measured mesh bounds.")]
        private float vaultShinRadiusFraction = .035f;
        [SerializeField, Range(.001f, .3f), Tooltip("Pelvis clearance capsule radius / H; engineering collision proxy, not measured mesh bounds.")]
        private float vaultPelvisRadiusFraction = .0955f;
        [SerializeField, Range(.05f, 1f), Tooltip("Shortest candidate takeoff duration / actual remaining stance; planner search bound, not a measured timing fraction.")]
        private float vaultStanceMinimumFactor = .25f;
        [SerializeField, Range(.05f, 1.5f), Tooltip("Longest candidate takeoff duration / actual remaining stance; planner search bound. Values above 1 extend the remaining stance and remain subject to takeoff-leg reach.")]
        private float vaultStanceMaximumFactor = 1.25f;
        [SerializeField, Range(.2f, 1.5f), Tooltip("Minimum tuck travel time / sqrt(L/g). The 0.5 factor remains a timing hypothesis; SFU0017's measured folding rise is 0.133–0.233 seconds, without a fixed hold.")]
        private float vaultFoldTimeFactor = .5f;
        [SerializeField, Range(0f, 70f), Tooltip("Maximum airborne anatomical ankle plantarflexion, degrees; engineering pose limit, not the reference's ground-relative toe pitch.")]
        private float vaultPlantarflexionDegrees = 45f;
        [SerializeField, Range(.01f, .5f), Tooltip("Hand release blend, seconds. Two 30-Hz frames follow the primary GASP release interval; this is a transition fit, not measured force-contact duration.")]
        private float vaultHandReleaseSeconds = 2f / 30f;
        [SerializeField, Range(.01f, 1f), Tooltip("Support cap: five 30-Hz frames, within GASP's visible 0.13–0.20 s and SFU0017's inferred 0.108–0.192 s support. Reach can shorten it.")]
        private float vaultHandContactSeconds = 5f / 30f;
        [SerializeField, Range(0f, .5f), Tooltip("Landing foot reach ahead of hips / leg reach L; stride-tuning hypothesis.")]
        private float vaultLandingReachFraction = .2f;
        [SerializeField, Range(.01f, .5f), Tooltip("Exit pose decay half-life, seconds; engineering transition control, not a motion measurement.")]
        private float vaultInertiaHalfLife = .09f;
        [SerializeField, Range(.05f, 2f), Tooltip("Exit transition duration, seconds; engineering transition control, not a motion measurement.")]
        private float vaultBlendOutSeconds = .4f;
        [SerializeField, Range(.01f, .5f), Tooltip("Entry pose decay half-life, seconds; engineering transition control, not a motion measurement.")]
        private float vaultStartHalfLife = .06f;
        [SerializeField, Range(0f, .5f), Tooltip("Tucked ankle side offset from hip / L in the pelvis frame. The 0.05 seed rounds SFU0017 left-leg frames 164–172 (0.035–0.057); clearance adapts it per rig.")]
        private float vaultTuckSideFraction = .05f;
        [SerializeField, Range(0f, 1f), Tooltip("Tucked ankle downward offset from hip / L in the pelvis frame. The 0.25 seed rounds SFU0017 left-leg frames 164–172 (0.243–0.257); not a symmetric held pose.")]
        private float vaultTuckDownFraction = .25f;
        [SerializeField, Range(0f, 1f), Tooltip("Tucked ankle forward offset from hip / L in the pelvis frame. The 0.45 seed rounds SFU0017 left-leg frames 164–172 (0.428–0.480); not a symmetric held pose.")]
        private float vaultTuckForwardFraction = .45f;
        [SerializeField, Range(.01f, 1f), Tooltip("Entry pelvis/head rotation blend duration, seconds; engineering transition control, not a motion measurement.")]
        private float vaultRotationBlendSeconds = .15f;
        [SerializeField, Range(1f, 100f), Tooltip("Takeoff load acceleration bound in multiples of configured gravity; project limit based on the supplied jump comparison, not human biomechanical data.")]
        private float vaultLoadAccelerationG = 23f;
        [SerializeField, Range(.01f, 2f), Tooltip("MoCap Online 30.27-30.95 s standing preparation. Available input delay / this duration scales dip amplitude, an explicit gameplay compromise.")]
        private float jumpStandingPreparationSeconds = .68f;
        [SerializeField, Range(.01f, 1f), Tooltip("Single-leg running support .233 s in PMC4234967. Shorter controller preparation reduces the supported dip, not input responsiveness.")]
        private float jumpRunningPreparationSeconds = .233f;
        [SerializeField, Range(0f, 100f), Tooltip("Leading thigh forward from down in running flight. Conservative75-degree style hypothesis; oblique Epic13:11.55 projects about108degrees, not a calibrated3D angle.")]
        private float jumpLeadHipDegrees = 75f;
        [SerializeField, Range(-45f, 0f), Tooltip("Trailing thigh behind down in running flight. -25 lies within the Epic projected20-35degree backward range.")]
        private float jumpTrailHipDegrees = -25f;
        [SerializeField, Range(0f, 120f), Tooltip("Running airborne knee flexion, 70degrees within projected Epic lead60-80/trail55-85 ranges. Uses measured upper/lower segments and the existing knee hinge.")]
        private float jumpFlightKneeDegrees = 70f;
        [SerializeField, Range(.1f, 1f), Tooltip("Timing hypothesis: Epic takeoff791.23s, split791.45s, broad apex791.65-791.70s; use .22/.45 of ascent; the .12s launch window remains the minimum transfer time.")]
        private float jumpRunPoseAscentFraction = .22f / .45f;
        [SerializeField, Range(0f, 120f), Tooltip("Forward running shoulder angle, opposite the lead thigh. 80degrees interprets Epic13:11.55 projected76degrees relative to torso; oblique view uncertainty. The other arm remains back.")]
        private float jumpRunArmDegrees = 80f;
        [SerializeField, Range(0f, 120f), Tooltip("Forward elbow flexion in running flight. 35degrees is within the Epic13:11.55 projected20-40 range; opens the inherited85degree running elbow so the hand reaches forward.")]
        private float jumpRunForwardElbowDegrees = 35f;
        [SerializeField, Range(0f, 1f), Tooltip("Impact height / L up to which a moving landing returns fully into stride. .5L is the brief's smallest drop, a style hypothesis; deeper impacts blend toward bilateral absorption.")]
        private float jumpStrideLandingHeightFraction = .5f;
        [SerializeField, Range(1f, 3f), Tooltip("Impact height / L at maximum moving/drop absorption. 1.5L is the largest requested showcase drop; smaller impacts scale linearly by height, consistent with increasing drop flexion.")]
        private float jumpDropMaxHeightFraction = 1.5f;
        [Header("Body (§9–10)")]
        [SerializeField, Range(0f, 0.4f), Tooltip("Rest lowering divided by leg reach.")]
        private float pelvisRestLowerFraction = 0.04f;
        [SerializeField, Range(0f, 0.5f), Tooltip("Total pelvis drop budget divided by leg reach.")]
        private float maxPelvisDropFraction = 0.2f;
        [SerializeField, Range(0.5f, 0.999f), Tooltip("Maximum supported leg extension divided by its reach.")]
        private float legExtensionLimit = 0.98f;
        [SerializeField, Range(0f, 0.1f), Tooltip("Walking vertical amplitude divided by leg reach.")]
        private float walkBobFraction = 0.025f;
        [SerializeField, Range(0.01f, 2f), Tooltip("Froude speed for full walking bob.")]
        private float walkBobFroude = 0.25f;
        [SerializeField, Range(0f, 0.15f), Tooltip("Running vertical amplitude divided by leg reach.")]
        private float runBobFraction = 0.04f;
        [SerializeField, Range(0f, 0.5f), Tooltip("Lateral pelvis amplitude divided by hip width.")]
        private float lateralSwayWidthFraction = 0.2f;
        [SerializeField, Range(0.01f, 3f), Tooltip("Froude speed at which lateral sway disappears.")]
        private float swayFroude = 0.5f;
        [SerializeField, Range(0f, 15f), Tooltip("Pelvis yaw amplitude.")]
        private float pelvisYawDegrees = 4f;
        [SerializeField, Range(0.01f, 2f), Tooltip("Speed for full pelvis yaw divided by sqrt(gravity times leg reach).")]
        private float pelvisYawSpeedFraction = 0.5f;
        [SerializeField, Range(0f, 15f), Tooltip("Pelvis drop angle toward the swinging side.")]
        private float pelvisListDegrees = 3f;
        [SerializeField, Range(0f, 4f), Tooltip("Acceleration divided by gravity converted to lean radians.")]
        private float accelerationLeanGain = 1f;
        [SerializeField, Range(-30f, 0f), Tooltip("Minimum acceleration lean.")]
        private float leanMinDegrees = -8f;
        [SerializeField, Range(0f, 30f), Tooltip("Maximum acceleration lean.")]
        private float leanMaxDegrees = 12f;
        [SerializeField, Range(0f, 15f), Tooltip("Walking speed lean.")]
        private float walkLeanDegrees = 2f;
        [SerializeField, Range(0f, 20f), Tooltip("Running speed lean at low Froude speed.")]
        private float runLeanMinDegrees = 6f;
        [SerializeField, Range(0f, 25f), Tooltip("Running speed lean at high Froude speed.")]
        private float runLeanMaxDegrees = 10f;
        [SerializeField, Range(0.001f, 1f), Tooltip("Exponential torso lean response in seconds.")]
        private float leanResponseSeconds = 0.15f;
        [SerializeField, Range(0f, 1f), Tooltip("Fraction of pelvis yaw cancelled by the torso.")]
        private float torsoCounterRotation = 0.7f;
        [SerializeField, Range(0f, 60f), Tooltip("Walking shoulder swing amplitude.")]
        private float walkArmDegrees = 18f;
        [SerializeField, Range(0.01f, 2f), Tooltip("Froude speed for full walking arm swing.")]
        private float armFroude = 0.25f;
        [SerializeField, Range(0f, 80f), Tooltip("Running shoulder swing amplitude.")]
        private float runArmDegrees = 35f;
        [SerializeField, Range(0f, 120f), Tooltip("Walking elbow bend.")]
        private float walkElbowDegrees = 15f;
        [SerializeField, Range(0f, 150f), Tooltip("Running elbow bend.")]
        private float runElbowDegrees = 85f;
        [Header("Transitions (§11)")]
        [SerializeField, Range(0.001f, 0.1f), Tooltip("Maximum neutral foot error divided by leg reach.")]
        private float settleFraction = 0.015f;
        [SerializeField, Range(0.05f, 0.8f), Tooltip("Neutral error requiring two sequential placement steps.")]
        private float twoSettleStepsFraction = 0.3f;
        [SerializeField, Range(0.01f, 1f), Tooltip("Duration of pelvis return to rest after settling.")]
        private float restReturnSeconds = 0.3f;
        [SerializeField, Range(1f, 90f), Tooltip("Foot heading error that starts a turn step.")]
        private float turnStepDegrees = 25f;
        [SerializeField, Range(0.1f, 1f), Tooltip("Root displacement divided by leg reach that triggers a reset.")]
        private float rootJumpFraction = 0.5f;
        [SerializeField, Range(0.01f, 1f), Tooltip("Duration of neutral contact recovery after a root jump.")]
        private float softResetSeconds = 0.15f;
        [Header("Mantle (terrain §6b)")]
        [SerializeField, Range(0.5f, 6f), Tooltip("Mantle time: T = k·sqrt(L/g) + c·Δh/L. Hypothesis.")]
        private float mantleTimeK = 0.9f;
        [SerializeField, Range(0f, 2f), Tooltip("Mantle time per leg reach of ledge height (c). Hypothesis.")]
        private float mantleTimeC = 0.6f;
        [SerializeField, Range(.25f, 3f), Tooltip("Seconds from first palm contact to standing over both feet at the low reference height. Approved timing target; approach remains separate.")]
        private float mantleLowClimbSeconds = 1f;
        [SerializeField, Range(.25f, 3f), Tooltip("Seconds from first palm contact to standing over both feet at the high reference height; interpolates by ledge height.")]
        private float mantleHighClimbSeconds = 1.5f;
        [SerializeField, Range(90f, 150f), Tooltip("Mantle lead leg: largest hip flexion against the pelvis (degrees). AAOS normal range, knee bent: 120.")]
        private float mantleHipFlexionDegrees = 120f;
        [SerializeField, Range(0f, 1f), Tooltip("Mantle: smallest knee-to-trunk distance, fraction of the thigh length. Hypothesis.")]
        private float mantleKneeClearanceFraction = 0.45f;

        public int LastValidationClampCount { get; private set; }

        public UHPAGaitSettings Capture()
        {
            var settings = new UHPAGaitSettings
            {
                WallBraceReachSeconds = wallBraceReachSeconds, WallBraceReturnSeconds = wallBraceReturnSeconds, WallBraceShoulderDropFraction = wallBraceShoulderDropFraction, WallBraceReachFraction = wallBraceReachFraction, WallProbeHandDropFraction = wallProbeHandDropFraction, WallProbeLookaheadFraction = wallProbeLookaheadFraction,
                WallFootClearanceFraction = wallFootClearanceFraction, WallHandClearanceFraction = wallHandClearanceFraction,
                WallBraceSeconds = wallBraceSeconds, WallBraceFroude = wallBraceFroude, WallBraceLeanDegrees = wallBraceLeanDegrees,
                CrawlFroude = crawlFroude, CrawlStrideFraction = crawlStrideFraction,
                CrawlHeldSpeedFactor = crawlHeldSpeedFactor, CrawlMissingLegSpeedFactor = crawlMissingLegSpeedFactor, CrawlTransitionSeconds = crawlTransitionSeconds,
                CrawlPalmOffsetFraction = crawlPalmOffsetFraction,
                CrawlStairCadenceFraction = crawlStairCadenceFraction,
                SpeedResponseSeconds = speedResponseSeconds,
                Gravity = gravity,
                RunEnterFroude = runEnterFroude,
                RunExitFroude = runExitFroude,
                IdleSpeedFraction = idleSpeedFraction,
                IdleYawRate = idleYawRate,
                StrideCoefficient = strideCoefficient,
                StrideExponent = strideExponent,
                WalkStrideMinFraction = walkStrideMinFraction,
                WalkStrideMaxFraction = walkStrideMaxFraction,
                RunStrideMinFraction = runStrideMinFraction,
                RunStrideMaxFraction = runStrideMaxFraction,
                WalkFrequencyMin = walkFrequencyMin,
                WalkFrequencyMax = walkFrequencyMax,
                RunFrequencyMin = runFrequencyMin,
                RunFrequencyMax = runFrequencyMax,
                BackwardStrideFactor = backwardStrideFactor,
                SidewaysStrideMaxFraction = sidewaysStrideMaxFraction,
                PhaseAdvanceMax = phaseAdvanceMax,
                WalkDutySlow = walkDutySlow,
                WalkDutyFast = walkDutyFast,
                WalkDutyFroude = walkDutyFroude,
                RunDutySlow = runDutySlow,
                RunDutyFast = runDutyFast,
                RunDutyFroudeStart = runDutyFroudeStart,
                RunDutyFroudeRange = runDutyFroudeRange,
                GaitResponseSeconds = gaitResponseSeconds,
                CapturePointGain = capturePointGain,
                RetargetUntil = retargetUntil,
                MinimumHalfWidthFraction = minimumHalfWidthFraction,
                FootLiftFraction = footLiftFraction,
                SwingPeak = swingPeak,
                LiftSpeedBase = liftSpeedBase,
                LiftFroude = liftFroude,
                RunLiftFactor = runLiftFactor,
                WalkHeelDegrees = walkHeelDegrees,
                WalkToeDegrees = walkToeDegrees,
                RunHeelDegrees = runHeelDegrees,
                RunToeDegrees = runToeDegrees,
                HeelRollEnd = heelRollEnd,
                ToeRollStart = toeRollStart,
                FootLengthHeightFraction = footLengthHeightFraction,
                RollRateDegrees = rollRateDegrees,
                AnkleDorsiflexionDegrees = ankleDorsiflexionDegrees,
                AnklePlantarflexionDegrees = anklePlantarflexionDegrees,
                AnkleInversionDegrees = ankleInversionDegrees,
                AnkleEversionDegrees = ankleEversionDegrees,
                PelvisSmoothingHalfLife = pelvisSmoothingHalfLife,
                FootholdClearanceFraction = footholdClearanceFraction,
                RoughGroundHeightFraction = roughGroundHeightFraction,
                FootholdSupportFraction = footholdSupportFraction,
                FootholdPlaneToleranceFraction = footholdPlaneToleranceFraction,
                FootholdSlopeDegrees = footholdSlopeDegrees,
                FootholdOffsetFraction = footholdOffsetFraction,
                FootholdSideOffsetFraction = footholdSideOffsetFraction,
                GapStepExtension = gapStepExtension,
                MicroTerrainFraction = microTerrainFraction,
                MicroTerrainHalfLife = microTerrainHalfLife,
                TerrainLeanFraction = terrainLeanFraction,
                DownhillLeanMaxDegrees = downhillLeanMaxDegrees,
                DownhillRunLimitDegrees = downhillRunLimitDegrees,
                DownhillRunHysteresisDegrees = downhillRunHysteresisDegrees,
                StairStepToRiseFraction = stairStepToRiseFraction,
                StairGazeTreads = stairGazeTreads,
                StepOverFraction = stepOverFraction,
                ObstacleLookaheadFraction = obstacleLookaheadFraction,
                ObstacleClearanceFraction = obstacleClearanceFraction,
                ObstacleToeUpDegrees = obstacleToeUpDegrees,
                ObstacleToeClearanceFraction = obstacleToeClearanceFraction, ObstacleSetbackFraction = obstacleSetbackFraction,
                ObstacleLandingSetbackFraction = obstacleLandingSetbackFraction,
                ObstaclePelvisRiseFraction = obstaclePelvisRiseFraction,
                JumpTakeoffSeconds = jumpTakeoffSeconds,
                JumpCrouchFraction = jumpCrouchFraction,
                JumpTuckFraction = jumpTuckFraction,
                JumpPreExtendSeconds = jumpPreExtendSeconds,
                JumpAbsorbMinFraction = jumpAbsorbMinFraction,
                JumpAbsorbMaxFraction = jumpAbsorbMaxFraction,
                JumpArmBackDegrees = jumpArmBackDegrees,
                JumpArmForwardDegrees = jumpArmForwardDegrees,
                JumpCrouchLeanDegrees = jumpCrouchLeanDegrees,
                JumpCompressionFraction = jumpCompressionFraction,
                JumpRunningCompressionFraction = jumpRunningCompressionFraction,
                JumpSplitFraction = jumpSplitFraction,
                JumpLandingToeDegrees = jumpLandingToeDegrees,
                HurdleReferenceSpeed = hurdleReferenceSpeed,
                HurdleTakeoffLegFraction = hurdleTakeoffLegFraction,
                HurdleJumpFraction = hurdleJumpFraction,
                HurdleMaximumLegFraction = hurdleMaximumLegFraction,
                VaultSlowHeightFraction = vaultSlowHeightFraction,
                VaultSlowSpeedFraction = vaultSlowSpeedFraction,
                VaultSlowApproachSteps = vaultSlowApproachSteps,
                VaultMaximumHeightFraction = vaultMaximumHeightFraction,
                VaultMaximumDepthFraction = vaultMaximumDepthFraction,
                VaultLandingProbeFraction = vaultLandingProbeFraction,
                VaultLandingStepFraction = vaultLandingStepFraction,
                VaultLookaheadHeightFraction = vaultLookaheadHeightFraction,
                VaultLookaheadSeconds = vaultLookaheadSeconds,
                VaultClearanceFraction = vaultClearanceFraction, VaultJumpFraction = vaultJumpFraction,
                VaultPelvisYawDegrees = vaultPelvisYawDegrees,
                VaultPelvisRollDegrees = vaultPelvisRollDegrees,
                VaultThighRadiusFraction = vaultThighRadiusFraction,
                VaultShinRadiusFraction = vaultShinRadiusFraction,
                VaultPelvisRadiusFraction = vaultPelvisRadiusFraction,
                VaultStanceMinimumFactor = vaultStanceMinimumFactor,
                VaultStanceMaximumFactor = vaultStanceMaximumFactor,
                VaultFoldTimeFactor = vaultFoldTimeFactor,
                VaultPlantarflexionDegrees = vaultPlantarflexionDegrees,
                VaultHandReleaseSeconds = vaultHandReleaseSeconds,
                VaultHandContactSeconds = vaultHandContactSeconds,
                VaultLandingReachFraction = vaultLandingReachFraction,
                VaultInertiaHalfLife = vaultInertiaHalfLife,
                VaultBlendOutSeconds = vaultBlendOutSeconds,
                VaultStartHalfLife = vaultStartHalfLife,
                VaultTuckSideFraction = vaultTuckSideFraction,
                VaultTuckDownFraction = vaultTuckDownFraction,
                VaultTuckForwardFraction = vaultTuckForwardFraction,
                VaultRotationBlendSeconds = vaultRotationBlendSeconds,
                VaultLoadAccelerationG = vaultLoadAccelerationG,
                JumpStandingPreparationSeconds = jumpStandingPreparationSeconds,
                JumpRunningPreparationSeconds = jumpRunningPreparationSeconds,
                JumpLeadHipDegrees = jumpLeadHipDegrees,
                JumpTrailHipDegrees = jumpTrailHipDegrees,
                JumpFlightKneeDegrees = jumpFlightKneeDegrees,
                JumpRunPoseAscentFraction = jumpRunPoseAscentFraction,
                JumpRunArmDegrees = jumpRunArmDegrees,
                JumpRunForwardElbowDegrees = jumpRunForwardElbowDegrees,
                JumpStrideLandingHeightFraction = jumpStrideLandingHeightFraction,
                JumpDropMaxHeightFraction = jumpDropMaxHeightFraction,
                PelvisRestLowerFraction = pelvisRestLowerFraction,
                MaxPelvisDropFraction = maxPelvisDropFraction,
                LegExtensionLimit = legExtensionLimit,
                WalkBobFraction = walkBobFraction,
                WalkBobFroude = walkBobFroude,
                RunBobFraction = runBobFraction,
                LateralSwayWidthFraction = lateralSwayWidthFraction,
                SwayFroude = swayFroude,
                PelvisYawDegrees = pelvisYawDegrees,
                PelvisYawSpeedFraction = pelvisYawSpeedFraction,
                PelvisListDegrees = pelvisListDegrees,
                AccelerationLeanGain = accelerationLeanGain,
                LeanMinDegrees = leanMinDegrees,
                LeanMaxDegrees = leanMaxDegrees,
                WalkLeanDegrees = walkLeanDegrees,
                RunLeanMinDegrees = runLeanMinDegrees,
                RunLeanMaxDegrees = runLeanMaxDegrees,
                LeanResponseSeconds = leanResponseSeconds,
                TorsoCounterRotation = torsoCounterRotation,
                WalkArmDegrees = walkArmDegrees,
                ArmFroude = armFroude,
                RunArmDegrees = runArmDegrees,
                WalkElbowDegrees = walkElbowDegrees,
                RunElbowDegrees = runElbowDegrees,
                SettleFraction = settleFraction,
                TwoSettleStepsFraction = twoSettleStepsFraction,
                RestReturnSeconds = restReturnSeconds,
                TurnStepDegrees = turnStepDegrees,
                RootJumpFraction = rootJumpFraction,
                SoftResetSeconds = softResetSeconds,
                MantleTimeK = mantleTimeK, MantleTimeC = mantleTimeC,
                MantleLowClimbSeconds = mantleLowClimbSeconds, MantleHighClimbSeconds = mantleHighClimbSeconds,
                MantleHipFlexionDegrees = mantleHipFlexionDegrees, MantleKneeClearanceFraction = mantleKneeClearanceFraction,
            };
            LastValidationClampCount = UHPAGaitValidation.Validate(ref settings);
            return settings;
        }
    }
}
