# UHPA: procedural running vault

Round 2, 9 November 2026. The target is the supplied GASP clothed-character crossing: head up, a moderate sideways trunk tilt, a forward/down planting hand, paired lateral leg swing, brief support and a continuous running exit. This is one selected variant; the orange character and some real speed vaults use a more horizontal body. No reference animation, skeleton or sampled motion curve is imported.

## Reference measurements and limits

Primary local source: `animation-samples-launch-header-01-3017858c41a0.mp4` (1920×1080, 60 Hz), first 2.4 seconds. Analysis frames are sampled at 30 Hz without retiming. Reference and analysis artifacts remain outside the repository, under the scratch root in the verification section.

| Measurement | Source / method | Result and use |
| --- | --- | --- |
| Primary crossing silhouette | Supplied GASP, .800/.867/.933s; manual hips/neck marks in 960×540 analysis frames | Projected tilt from vertical 38.9°/25.3°/25.4°, approximately ±10° from landmark ambiguity. These combine roll and pitch; they are **not three independent 3D pelvis angles**. |
| Primary palm timing | Supplied GASP onset around .700–.733 s, release around .867–.900 s | Roughly .13–.20 s visible support, uncertainty about 1–2 analysis frames. Feet have already left the ground. The clip cuts before a reliable complete landing measurement. |
| Pelvis tilt/yaw | [SFU/NUS capture library](https://mocap.cs.sfu.ca/), [0017 SpeedVault001 BVH](https://mocap.cs.sfu.ca/nusmocap/0017_SpeedVault001.bvh), reconstructed global joint transforms at 120 Hz | f148/156: frontal tilt 31.4°/37.8°, yaw 13.1°/9.1°. f164/172: tilt 45.0°/49.5°, yaw 4.8°/−1.8°. Current moderate pose is a constrained fit within this observed range, not a direct Euler-channel copy. |
| Folded-leg geometry | SFU0017, hip-joint→ankle in pelvis coordinates, divided by rest thigh+shin length L | Left f164=(.057,−.243,.480)L; f172=(.035,−.257,.428)L. Rounded seed (.05,−.25,.45)L. The other leg folds later; these data do not justify a long identical pose for both legs. |
| Folding duration | SFU0017 right knee, 0° straight | f144: 13.93° → f172: 141.73° over .233 s; main rise f148: 30.97° → f164: 133.53° over .133 s. Both knees exceed 100° only f158–188: .250 s. No stationary maximal-tuck plateau. |
| Hand-support duration | SFU0017 low right-wrist velocity; threshold sensitivity | Below .5/.75/1 L/s gives .108/.167/.192 s. This is an inferred contact proxy, not a force/contact sensor. The 5/30 s procedural cap is selected within this interval and primary GASP timing; reach may shorten it. |
| Counter-arm | SFU0017 f156–180 | Elbow flexion 95.7°→65.7°; upper-arm elevation from downward trunk 75.4°→57.1°, directed backward/outward. The vault now uses its captured running arm and running counter-swing instead of a 120° jump raise or nearly straight 17° elbow. |
| Height above support | SFU0017 f156/164/172/180 | Hips minus support-side wrist=.406/.536/.594/.580L; hipsY/wristY=1.392/1.527/1.571/1.526. **Hips/wrist proxies only**: neither a mass-weighted COM nor wall geometry is in the BVH. Exact COM/wall height cannot be recovered from these references. Runtime hips/top ratios are measured separately. |
| Additional side-view shape | [London Parkour side-view tutorial](https://londonparkour.com/tutorials/speed-vault-side-view/), official 720p video | Projected trunk approximately 35–45° in inspected crossing frames, head above hips, hand reaches forward/down. Video is explicitly slow motion with unknown playback factor: its seconds do not supply motion constants. |
| Variation / running exit | [London Parkour standard speed](https://londonparkour.com/tutorials/standard-speed/), [American Parkour](https://americanparkour.com/resources/speed-vault-tutorial/) | Sequential-foot exit and momentum are supported. APK explicitly describes a horizontal contact variant; the slower London demonstration has around .5 s support. Neither implies one universal torso angle/duration. |
| Geometry/context and transition mechanics | [GASPALS traversal documentation](https://docs.polygonhive.com/gaspals/systems/traversal/), [open GASP C++ rewrite](https://github.com/CoffeeVampir3/Unreal-3rd-Person-Parkour/blob/main/Source/GameAnimationSample/Private/Parkour/ParkourComponent.cpp), [Epic sample documentation](https://dev.epicgames.com/documentation/en-us/unreal-engine/game-animation-sample-project-in-unreal-engine) | Front/back ledges and landing floor supply targets; named montage windows govern warping. Epic documents traversal-tail selection via `JustTraversed`. These sources provide **no universal palm-contact duration or pelvis angles**. Original GASP numeric chooser thresholds remain unverified. |

SFU frame indices are zero-based in the analysis scripts. Forward kinematics respects each BVH channel order and parent transform. Measurements use a horizontal travel frame from the first approach; they do not mix the return pass. An independent audit found bone-length variation <5e−16 L and rotation orthogonality error <1.4e−15 in double precision. Frontal tilt is atan2(pelvisUp·right,pelvisUp·up), not a Unity Euler Z angle. SFU0017 leans forward; it cannot substantiate a backward lean. The supplied single perspective cannot uniquely determine true pelvis yaw, roll, backward lean or COM. Numerical fits are labelled as such instead of relabelling guesses as measurements.

## Procedural design

The host keeps the straight running root. `GaitVault.cs` selects a feasible final same-side foot stance, launches under real gravity, plants that side's palm on the wall top, swings the legs on the other side, lands sequentially and reseeds the running gait without a reset. `MantleCycle.KneeBend` and station 10 are unchanged.

The measured folded-leg seed is adapted to each rig: solve a common lateral ankle displacement so its sole envelope clears the pelvis capsule's bottom, bounded by actual leg reach. Planning evaluates the same bounded vector as posing. This moves the legs to the side instead of using an additional trunk roll to reach the wall. Geometric safety adaptation is not claimed to be mocap reconstruction.

The complete posed pelvis/thigh/shin/sole envelope determines hips clearance. Front/back sole bounds locate the trail leg's crossing window. The lead swing reaches its deepest fold during palm/hip passage, subject to enough recovery time before landing, then immediately extends. Its Hermite entry preserves the captured running position and velocity; its recovery uses a cubic smoothstep to avoid the quintic's sharper speed peak. The trail leg retains its later landing endpoint. These are procedural phase fits to the reference event order, not imported motion curves.

Each candidate is evaluated at 120 Hz using the corrected final paired targets, including foot ordering, hip flexion, ankle limits and actual sole geometry. Existing regression budgets reject excessive knee-direction turns and knee/ankle displacement. Low walls can require a lift-before-face Hermite waypoint derived from the measured foot envelope; the planner selects that path only when the ordinary swing cannot clear. These are sampled checks, not continuous-time swept collision detection.

Hips flight is ballistic with configured gravity and captured forward speed. Candidate remaining stance durations and launch heights are tested against clearance, arm reach and corrected planted-leg feasibility. Supported preparation uses a quintic matching captured height and zero core velocity/acceleration to launch height, vertical velocity and −g. Its analytic peak acceleration is checked before accepting a candidate; actual solved acceleration also includes the captured entry-velocity correction and is tested separately. Low-wall landing height is capped by the posed crossing envelope, followed by the existing landing absorption and spring return to running.

The palm starts at the captured running wrist/palm. Its approach passes an edge-clear waypoint derived from the measured palm size, then plants within the top's supported depth. No above-wall artistic Bézier controls remain. The free arm preserves its captured pose into takeoff and uses the running counter-swing. The head compensates the trunk rotation to stay upright along travel. Torso style persists through full fold and actual palm support and fades into landing. Full fold remains a continuous join even when its minimum travel time extends beyond the geometric crossing window.

Palm support ends at the measured cap even when airborne IK is still needed for recovery. The released palm lifts by its measured span and advances with running speed. The earliest sampled-clear arm return is selected geometrically and finishes before the gait handoff. The forearm envelope tapers to measured palm thickness at the wrist when the fallback hand is thinner than the proximal capsule; calibrated showcase capsules remain unchanged. Elbow planes interpolate by angle about the blended shoulder-to-wrist axis, avoiding cancellation between opposing linear bend hints. The same vault-only helper is used by planning and the motion source. A captured angle reference for each approach/return fade keeps interpolation continuous across the signed-angle branch cut. Arm clearance uses both release-relative and fixed 120 Hz grids; this includes the 30/60/120 Hz evaluation times used by verification.

The profile is the showcase's tuning source. Defaults and profile capture must agree. Algorithm search counts and finite-difference steps are numerical accuracy choices, not motion measurements. Existing capsule radii, query thresholds, test-course spacing/speeds and the 23 g acceleration budget remain engineering policy from round 1; they are not relabelled as measured human motion. Their body-relative units and limitations remain explicit.

## Settings removed or replaced

- Removed extra reach roll, plant-arm raise, straight free-elbow pose, unused extra hip margin, minimum-rise floor, guessed front-fold offset, the unsupported 30° airborne foot-pitch setting, and the separate backward-lean setting. Airborne soles now use the rig calibration and anatomical ankle limiter.
- Pelvis yaw 10° and bounded roll 50° are constrained fits inside the measured SFU range; they are not independent 3D angles measured from the primary camera. No separate backward lean is added; the unsupported 15° pose was removed after the neutral-back trial retained all 18 crossings.
- Folded seed (.05,−.25,.45)L follows SFU selected frames; lateral adaptation follows measured rig geometry.
- Palm support cap 5/30 s and release blend 2/30 s follow the primary sampled support/release interval, with the SFU threshold uncertainty above.
- The inherited minimum fold-time factor 0.5 remains a normalized timing fit/hypothesis: `0.5 sqrt(L/g)` gives about 0.138 s on Watcher and 0.152 s on mannequin, inside the measured SFU rise interval. Entry/exit springs, clearance radii and broad eligibility thresholds remain engineering controls, not reference measurements.

## Query and host contract

- `UHPAVaultQuery.Allowed` means coarse traversal eligibility. The query uses front rays, three top samples, a back-face ray, one landing-floor point and one headroom ray. A point-ray result is not a swept full-body clearance guarantee.
- Headroom is sampled at the support floor plus `H`, not over the entire planned raised head trajectory. Landing support is sampled beyond the maximum accepted depth, not independently under both computed landing footprints. Hosts needing arbitrary ceilings, gaps or narrow landing platforms must verify the planned swept body and landing contacts before committing movement.
- Top samples use a fixed lateral spread; the actual palm point uses measured shoulder geometry and can differ from those sample positions. The current query does not re-probe the final planted palm or identify a support collider for it.
- The two query stages retain the request's input across frames. The accepted obstacle/ground heights are then captured for the vault. Moving/deforming obstacles and moving landing surfaces are unsupported; a host must provide stable geometry or add invalidation and replanning.
- Planning treats the obstacle as a flat-topped wall extruded indefinitely along its lateral axis. PlayMode checks finite wall boxes. Neither representation is a general irregular-mesh collision solver, and accepted slope tolerances do not establish a full sloped-top contact solution.
- The host owns root translation, collision and traversal arbitration. The demonstration follows a kinematic straight route and keeps the root at the support-floor level while the pose lifts the hips. A gameplay controller must supply its own swept capsule/root path and must not interpret visual clearance as controller collision clearance.
- Maintain the captured forward speed and straight approach during an active vault. Mid-vault turning/stopping, collisions that block root movement, cancellation and traversal arbitration require host policy beyond this station demonstration. Capture refuses active jump/crawl/mantle; that exclusion is not a complete controller arbitration system.
- The showcase suppresses terrain-foot results while the vault command is armed and through the whole vault/exit blend; otherwise ordinary gait can snap an approaching foot to the wall top before capture. Other hosts must provide an equivalent handoff to fresh landing-foot probes; this suppression is not automatic inside every package consumer.
- Unreachable palm targets are marked unplanted and clamped to arm reach; contact feasibility does not fade palm weight by itself. Report actual planted-frame count and solved palm error rather than assuming a planned hand window stayed in contact throughout.
- Continuous segment-to-box distance checks cover each evaluated frame's capsule segment. They are not continuous-time collision detection between frames. Final acceptance should name the sampling rate, proxy radii and numerical tolerance.

## Final verification

The exact round 1 baseline was reproduced in this checkout: strict station plus film 2/2 passed, 18/18 passages. Watcher pelvis roll reached 109.96°, planned tuck holds .193/.245/.245 s for knee/hip/chest walls; palm windows .091/.225/.230 s. Hips peaks were 11.8 g Watcher, 20.5 g mannequin, 10.2 g slow Watcher. This is the controlled before-state; the older original implementation failures are recorded in the round 1 handoff.

The accepted runtime candidate (ad) passes the strict station test: 18/18 crossings, zero missed crossings, resets or non-finite inputs; maximum measured wall penetration rounds to 0.00000 L on all rigs. The final films and full suites are complete on this source.

| Strict metric, 60 Hz evaluated bones | Watcher | Mannequin | Slow Watcher |
| --- | ---: | ---: | ---: |
| Crossings | 6/6 | 6/6 | 6/6 |
| Hips acceleration peak | 10.8 g | 14.1 g | 18.0 g |
| Knee-direction step maximum | 25.5° | 18.7° | 25.0° |
| Hip flexion maximum | 116.0° | 112.6° | 116.0° |
| Planted palm error maximum | 0.00001 L | 0.00001 L | 0.00001 L |
| Contact cap | .167 s | .167 s | .167 s |

Full EditMode passes **482/482** across both UHPA assemblies. Full PlayMode passes **298/300** across all four UHPA assemblies, with exactly the two user-declared baseline failures and no additional failures:

- `CrawlShowcaseTests.ThreeBodiesAndHeldVariantsKeepEvaluatedSupportsForFiveSeconds`: zombie knee/shin floor Y −.00259016 m against the existing −.00138985 m tolerance.
- `TerrainShowcaseTests.EveryBodyClimbsAndDescendsItsCourseCleanly`: station 5 mannequin hips acceleration 38.5246 g against the existing 35 g budget.

Those unrelated assertions remain unchanged. The strict vault test passes inside the full suite. New EditMode regressions cover trajectory joins and acceleration extrema, measured-sole adaptation/reach, style continuity, tapered capsule distance and elbow-plane continuity under moving inputs. All temporary film helpers were removed before the full suites; generated scenes and output are excluded from the commit.

### Controlled before/after and visual assessment

Watcher outbound telemetry was sampled at 60 Hz; contact sheets show every other frame at 15 fps from 30 fps PNGs. The same three course walls and measured rig were used for the reproduced round-1 baseline and final films.

| Watcher measurement | Round 1 | Round 2 |
| --- | ---: | ---: |
| Maximum projected pelvis roll | 109.96° | 49.57° |
| Highest takeoff wrist relative to head | +.0924 L | −.3865 L |
| Planned tuck / trail crossing window, low–hip–chest | .193 / .245 / .245 s | .055 / .198 / .198 s |
| Palm support, low–hip–chest | .091 / .225 / .230 s | .076 / .167 / .164 s |

The old window held both targets tucked. The new window describes the trail leg only: the lead leg has a continuous incoming swing and begins landing recovery at its event-derived peak. It is not valid to call the entire new window a simultaneous stationary tuck.

| Final Watcher hip-midpoint crossing | Low wall | Hip wall | Chest wall |
| --- | ---: | ---: | ---: |
| Evaluated left/right knee flexion | 102° / 23° | 93° / 91° | 94° / 93° |
| Evaluated hips height / wall height | 1.540 | 1.299 | 1.298 |
| Actual planted samples at 60 Hz | 5 | 10 | 10 |

All three rigs' outbound courses were filmed in side and three-quarter views, tiled at 15 fps and inspected. Six phase-matched Watcher sheets compare approach, plant/support, hip crossing, release, landing and run-out with the primary GASP and London footage. The primary camera cuts before reliable landing/run-out; those cells are marked unavailable rather than filled with another character's motion.

The inversion and double-arm raise are gone. Hip/chest support now shows paired bent legs, with head up and a continuous running exit. **This is not a frame-exact reproduction:** the fold remains broader/shallower than the primary character, the free-arm counterbalance is lower, and low-wall support is shorter and finishes before the hips reach the wall midpoint. Both knees exceed 100° in flight for only .100/.017/.000 s on the three Watcher walls; the final support pose should not be described as matching SFU's deeper 100°+ fold. Rig reach, clearance and anatomical limits constrain the adaptation. True mass-weighted COM and independent 3D pelvis angles remain unmeasured.

The acceleration change is not uniformly better: Watcher and mannequin improve from 11.8/20.5 g; slow Watcher rises from 10.2 to 18.0 g, within the unchanged 23 g project budget. The reference measurements do not establish that budget as human physiology.

Collision, floor, ankle, reach, foot-order, knee-turn and gait-continuity assertions retain their original bounds. The new style regression uses a fixed 60° envelope (observed SFU tilt up to about 50°, plus the primary landmark uncertainty of about 10°), independent of tunable profile angles. This is stricter than the WIP's original 65.1° formula. Neck-to-hips tilt is not exactly the pelvis Euler angle because of rig shape and residual entry pose.

Scratch artifact root (uncommitted): `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/vault-v2/`. Research findings and independent audit live in `research/reference-findings-20261109.md` and `verification/reference-resume-audit-20261109.md`; primary landmarks live in `reference/primary-landmarks.json`. Downloads, FK output, films, logs and temporary film helpers must not be committed.

### Final artifact locations

All paths below are relative to the scratch root above and remain uncommitted:

- `verified-watcher-film-20261109-{q,s}-15fps.png`
- `verified-mannequin-film-20261109-{q,s}-15fps.png`
- `verified-slow-film-20261109-{q,s}-15fps.png`
- `phase-comparison-verified-20261109/{gasp,london}-wall{1,2,3}.png`, with frame-selection CSV, metadata and `comparison-notes-verified.md`.
- Each film directory contains 30 fps source PNGs and 60 Hz evaluated-bone telemetry. Strict station evidence: `runs/verified-watcher-20261109.xml` and `.log`.

- Full-suite results: `runs/final-20261109-edit.xml` / `.log` (482/482) and `runs/final-20261109-play.xml` / `.log` (298/300, known failures above). Generated full-suite reports were moved to `full-suite-generated-output-20261109/` in scratch.

## Round 3: low running hurdle and high approach (9 November 2026)

The requested experience is continuous running with an obstacle-dependent action: a knee-height wall gets a hands-free running leap, a hip-height wall keeps round-two speed-vault support, and a chest-height wall gets anticipatory braking and a running recovery. These are accepted task requirements. Eligibility and speed parameters below remain prototype policy, not universal human limits.

### Additional references and measurement definitions

| Claim / measurement | Primary source | Application / limits |
| --- | --- | --- |
| Non-specialist running leaps over obstacles at .55 and .60 leg length; 14 adults, 448 trials, no obstacle contacts | [Daniels & Burn 2021, *Visuomotor control of leaping over a raised obstacle is sensitive to small baseline displacements*](https://pmc.ncbi.nlm.nih.gov/articles/PMC8074954/), [published PDF](https://e-space.mmu.ac.uk/627376/7/rsos.201877.pdf) | .60 is the upper **tested** low-obstacle domain, adopted as a conservative hurdle eligibility setting. It is not a biological hurdle/vault transition. The paper reports standing greater-trochanter height; equating this with its L is an inference. UHPA uses standing hip-to-floor height as a proxy, bounded below by segment reach (`MinimumLegReach`). This mapping is not an exact anatomical calibration. |
| Control-condition takeoff .67±.02 / .72±.02 L and landing .52±.02 / .50±.02 L for low/high obstacles | Same paper, Table 1, B0 baseline directly beneath raised bar | Distances use trail-toe marker during final stance and lead-toe marker during first landing stance. They are **not hip/root distances**, nor exact toe-tip distances. A solid wall has additional thickness absent from the thin bar. Use these to assess event order and proportional scale; actual sole/capsule clearance determines procedural targets. |
| Trail-foot apex/clearance exceeds lead; lead normally reaches its apex on the landing side, trail on approach side | Same paper, Results | Supports unequal leg paths and sequential landing. No fixed symmetric bilateral tuck is inferred. |
| Elite hurdle step 3.80±.13 m / 3.16±.11 m, flight .33±.02 s / .28±.02 s, takeoff shares 59% / 66% (men/women) | [Hanley et al. 2021](https://www.frontiersin.org/journals/sports-and-active-living/articles/10.3389/fspor.2021.704308/full) | Estimated takeoff distances 2.24 / 2.09 m derive from rounded group means. Sprint hurdles differ from this slower low-barrier leap; no fixed 2 m takeoff constant is applied to every rig. |
| Preparatory mechanics change during the last two steps and final-step forward speed falls | [Mauroy et al. 2014](https://pubmed.ncbi.nlm.nih.gov/24390689/) | Evidence for anticipation, not for a universal chest-height hand-vault slowdown percentage. |
| Knee-driven lead, delayed folded trail, lead-foot landing then running | [ActiveSG technique sequence](https://www.activesgcircle.gov.sg/learn/athletics/how-to-improve-your-hurdles-technique) | Inspected six-frame instructional silhouette. Qualitative reference, no recoverable seconds or trunk-angle calibration. |
| Geometry/context selects traversal and traversal tails return to locomotion | [Epic Game Animation Sample documentation](https://dev.epicgames.com/documentation/en-us/unreal-engine/game-animation-sample-project-in-unreal-engine), supplied GASP video | Existing batched front/top/back/landing queries and the traversal owner are retained. The local clip's moving camera and cuts do not establish metric approach-speed ratios. |

The low-leap paper found **no significant height effect on approach speed** (p=.561). Its normalized whole-traversal speeds .85/.83 versus approach 1.03 imply roughly .825/.806, but do not measure instantaneous takeoff speed and do not concern chest-height hand vaults. The high-vault speed fraction is an explicitly labelled engineering adaptation/hypothesis; it must be judged from this task's measured and filmed result. The paper's Discussion contains a contradictory sentence about traversal speed differences; the numbers above refer to its explicit Results.

### Implementation contract

`VaultCycle.IsHurdle` classifies geometry without station indices or hand availability. Low candidates use the same lead/trail ankle construction and profile split/hip/knee settings as `GaitJump`, extracted as `RunningJumpAnkleOffset`. The existing traversal owner retains the supported one-foot takeoff, ballistic hips, measured-sole/leg-capsule validation, anatomical limits, sequential landing and exit inertialization. This is a jump-style path inside the traversal planner, not a synthetic `JumpRequested` sent to a host that never moves vertically. No animation clip or mocap curve is imported. Planning retains the cached Burst function-pointer dispatch and fixed-capacity candidate list.

Analytic hurdle bounds evaluate both lead assignments for each limb, so asymmetric rigs cannot be ranked using only a left-lead envelope. Final candidates still validate the actual selected legs at 120 Hz. The hurdle has no vault roll/yaw and no palm weight/contact. Both arms use the running jump's contralateral profile angles with captured entry and continuous recovery. Hand occupancy does not reject a low no-hand query; all existing obstacle/landing/headroom checks remain.

The host consumes the package's height-based approach-speed policy. It reduces actual route speed over a body/gait-derived final-step interval, waits for the requested approach speed before arming a constant-speed pose plan, holds that captured speed throughout traversal, then restores running speed. The gait therefore receives shorter/slower real approach strides rather than only a retimed animation. Normal terrain-foot probes remain suppressed while a traversal obstacle is owned, including braking and exit. Middle-wall pose mechanics, station-11 jumps/drops and mantle code remain outside this change.

### Final profile settings and validation

| Setting | Value | Basis |
| --- | ---: | --- |
| `HurdleMaximumLegFraction` | .60 standing-leg proxy | Upper tested obstacle ratio in Daniels & Burn; eligibility policy, not a biological maximum |
| `HurdleTakeoffLegFraction` | .72 standing-leg proxy | High-obstacle B0 trail-toe distance; prospective final-foot target only |
| `HurdleReferenceSpeed` | 1.03 × √(g × standing-leg proxy) | Pooled approach mean from the paper; scaling takeoff distance proportionally through the origin is our engineering hypothesis, not the paper's fitted regression |
| `HurdleJumpFraction` | .50 segment L | Existing running-jump rise budget; hand vault retains its previous 1.40 L budget |
| `VaultSlowHeightFraction` | .65 H | Authored onset that leaves the middle wall at full speed |
| `VaultSlowSpeedFraction` | .85 | Authored high-wall target, interpolated using measured chest/shoulder height |
| `VaultSlowApproachSteps` | 2 support contacts | Last-two-step preparation reference; duration uses current duty factor, stride and run speed |

All seven settings have profile initializers, Capture/default/validation parity. The showcase consumes the profile. Trail abduction derives from measured thigh/pelvis envelopes; it is not a fixed style angle. Final feet and analytic candidates use the same anatomical span and hinge plane. An evolving folded lead-foot bound cannot prematurely reject the actual unfinished swing; sampled full-body clearance remains authoritative. Original minimum-energy hand-vault candidates are searched first; extra lift candidates are fallback only, with captured-host clearance/load checks dispatched through a cached Burst function pointer. No new physics query, mantle edit or hot-path managed allocation was added.

The final station test keeps full leg/foot/palm/capsule checks and anatomy limits, adds zero low-wall palm weight/contact, high-wall braking, full-speed middle crossings in both directions, and post-high recovery. A no-hand plan exposes no palm time window. `JumpDropShowcaseTests` required no expectation change: its station-11 jump/drop behavior and assertions remain unchanged.

**Visual comparison.** [Lawrence Clarke's hurdle training footage](https://www.youtube.com/watch?v=m8bQ3k0grSE) was downloaded for analysis and inspected alongside the ActiveSG sequence, the supplied GASP clip and final Watcher frames. This is oblique/panning sprint-hurdle footage with unknown slow-motion factor, so it supplies pose order rather than calibrated timing or speed. Final Watcher shows knee-driven lead, delayed folded/abducted trail and lead-foot landing without palms. It is more upright, holds one forearm higher, and has a deeper recovery crouch than the athlete. The side view projects the trailing shin backward; rear frames confirm the lateral fold. This is a procedural low-wall leap, not a mocap match. The original middle speed-vault roll/arm construction is retained, but the altered approach phase gives Watcher's outbound middle plant four 60 Hz samples (~.067 s), so frame-identical round-two timing is not claimed.

Final 30 fps PNGs were tiled at **15 fps**, and all six side/rear sheets were opened and inspected. Local artifacts (untracked, deliberately outside the repository):

- Scratch root: `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/vault-v3/`.
- `u-film/watcher/{side-15fps.png,rear-15fps.png,telemetry.csv}`; same paths under `mannequin/` and `slow/`.
- `research/watcher-athlete-six-phases.png`, `research/lawrence-clearance-15fps.png` and `research/active-sg-hurdle-sequence.jpg`.
- Controlled original-branch baseline: `runs/baseline.xml`, `runs/baseline.log`, `baseline/`; final focused station/film: `runs/u.xml`, `runs/u.log` (2/2 passed); targeted rules: `runs/u-edit.xml` (47/47 passed).

Final measurements and full-suite results follow below. Capsule clearance is sampled/static-course validation; continuous full-mesh collision on arbitrary geometry, force-plate dynamics and user visual acceptance are not established.


**Measured before → after** (controlled foundation versus final candidate, strict station at 60 Hz):

| Rig | Low planted-palm frames, outbound/return | Peak hips acceleration g | High / running speed | Middle / running speed, minimum | Post-high / running speed |
| --- | --- | ---: | ---: | ---: | ---: |
| Watcher | 5/3 → 0/0 | 10.8 → 18.2 | .8906 | .9999 | 1.0001 |
| Mannequin | 6/7 → 0/0 | 14.1 → 17.3 | .8501 | .9999 | 1.0000 |
| Slow Watcher | 4/5 → 0/0 | 18.0 → 11.6 | .8907 | .9999 | 1.0001 |

High ratios are maxima across both crossings; middle ratios are minima, so neither metric hides a failed direction. All 18 crossings complete, zero misses/resets/nonfinite outputs, wall-capsule penetration **0.00000 segment L** at printed precision, low palm weight zero. Knee-direction turn peaks 25.0° / 22.8° / 26.2°; hip flexion 116° / 110.7° / 116°. Ankle dorsiflexion ≤39° (40° limit), plantarflexion ≤45° (45° limit). Target/floor errors are approximately .00001 L. Hips acceleration is higher than the old low hand-vault for two rigs; it remains within existing station acceptance and is reported rather than hidden.

| Outbound low hurdle | Flight s | Trail-toe distance before face / standing-leg proxy | Lead-toe distance beyond back / standing-leg proxy | Forward trunk lean |
| --- | ---: | ---: | ---: | ---: |
| Watcher | .480 | .729 | 1.208 | 1.544° |
| Mannequin | .559 | 1.140 | 1.198 | 3.440° |
| Slow Watcher | .541 | .552 | 1.215 | 1.133° |

Event toe positions interpolate the recorded 60 Hz evaluated toe-marker proxy around takeoff/landing. They are not root distances, heel distances or exact paper markers. Landing is farther than the paper's thin-bar .50–.52 L, and mannequin takeoff also differs substantially; solid-wall capsule clearance, leg proportions and supported gait phase constrain this implementation. Watcher's baseline low hand-vault flight .256 s becomes a .480 s hands-free leap; baseline low planned palm support .0761 s becomes zero. The sprint reference's .28–.33 s flight is not reproduced.

Final default **13-Watcher** showcase `director.Tick`: max **21.3416 ms**, p99 **7.5676 ms**, filmed frames154–455. Stopwatch excludes camera rendering/PNG encoding: this establishes CPU tick cost in this capture, not a whole rendered-frame ceiling. The separate 39-actor mannequin/slow captures max40.6479/40.7759 ms. No claim of controlled overall before/after GPU performance.


High approach telemetry shows root-speed reduction over approximately .300/.500/.367 s (Watcher/mannequin/slow, 60 Hz observation). Planned stride changes 2.052520→2.007117 / 2.334184→2.262155 / 1.943214→1.914488 segment L (−2.21/−3.09/−1.48%); planned frequency 1.969909→1.804338 / 1.577059→1.432905 / 1.664621→1.510323 Hz (−8.40/−9.14/−9.27%). These are gait-state stride/frequency, not independently measured consecutive footprint spacing. Both ends of braking are present in the films. The dominant visual change is slower cadence; stride shortening is modest.


**Final full suites:** UHPA EditMode **554/554 passed** (`runs/full-edit-final.xml`,96.91s). UHPA PlayMode **301/303 passed** (`runs/full-play-final.xml`,484.42s), with exactly the two user-listed known failures: `CrawlShowcaseTests.ThreeBodiesAndHeldVariantsKeepEvaluatedSupportsForFiveSeconds` (zombie knee/shin floor −.002590m) and `TerrainShowcaseTests.EveryBodyClimbsAndDescendsItsCourseCleanly` (station5 mannequin hips38.524555g >35g). No new failures; vault station and station11 jump/drop checks pass. Temporary film tools removed before full suites; tracked project settings/matrix restored after runs, task-generated scenes/output moved to scratch. No push.
