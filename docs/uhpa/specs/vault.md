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
