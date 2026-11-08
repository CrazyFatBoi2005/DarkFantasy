# UHPA: procedural running vault

Implementation contract and parameter provenance, 9 November 2026. Procedural speed vault and station 12 are implemented; verification evidence and scope limits are recorded below.

## Intended experience and scope

Keep the running route continuous: a thin obstacle changes the runner's pose and support contacts without turning traversal into a stop-and-climb. Implement one style first: a speed vault with one hand on the top, legs clearing on the other side of that hand, sequential landing, and continuation into the next stride. All animation is procedural and uses the measured rig; no reference motion is imported.

The supplied GASP reference sheet contains several variants. Some frames show a lateral hand-supported crossing, others a tucked or hurdle-like crossing and a more reclined exit. These are visual observations, not evidence of a single universal contact sequence. A true speed vault and a lazy vault must not be conflated: the primary technique sources below distinguish them.

Alternatives considered: a no-hand hurdle simplifies contact planning but misses the requested hand plant; a lazy vault suits an oblique approach and can switch hands, but changes the chosen style; a speed vault best serves the straight running route and reference's momentum. Deep obstacles remain the mantle layer's responsibility. No change to `MantleCycle.cs` or station 10 is required.

## Evidence and source verification

| Claim | Source 1 | Source 2 | Confidence / limitation |
| --- | --- | --- | --- |
| GASP uses mocap, motion matching and chooser filtering; traversal exits can select the tail of the traversal animation for a smoother return to locomotion. | [Epic sample documentation](https://dev.epicgames.com/documentation/en-us/unreal-engine/game-animation-sample-project-in-unreal-engine), `JustTraversed`, Choosers | [Epic sample announcement](https://www.unrealengine.com/blog/game-animation-sample?lang=en-US) | High. Transfer the contextual selection and transition principles, not mocap. |
| Traversal measures front/back ledges and landing floor; chooser inputs include height, depth and speed; warping targets are `FrontLedge`, `BackLedge`, `BackFloor`. | [GASPALS author documentation](https://docs.polygonhive.com/gaspals/systems/traversal/), “How a traversal happens” | [Epic motion-warping documentation](https://dev.epicgames.com/documentation/en-us/unreal-engine/motion-warping-in-unreal-engine) verifies named targets/windows in general | High for the documented GASP derivative; **[UNVERIFIED]** exact original GASP Blueprint implementation and numeric thresholds. No original GASP assets were inspected. |
| A speed vault takes off from the same-side foot as the plant hand; both feet leave the ground before hand contact. | [American Parkour / Mark Toorock](https://americanparkour.com/resources/speed-vault-tutorial/) | [Australian Parkour Association technique manual](https://motricidadehumana.org/wp-content/uploads/2015/08/parkour-techniques-and-movements.pdf), printed pp. 20–22 / PDF pp. 22–24 | High for the selected technique. Left hand + left final takeoff foot means legs pass to the right. |
| Run-up momentum carries the speed vault; the hand stabilizes and helps restore posture; sequential foot contact permits a running exit. | [American Parkour](https://americanparkour.com/resources/speed-vault-tutorial/) | [APA manual](https://motricidadehumana.org/wp-content/uploads/2015/08/parkour-techniques-and-movements.pdf), pp. 20–22 | High qualitative evidence; no universal duration, takeoff angle or support-force curve follows from it. |
| Lazy vault is an oblique passage with outside-leg lift, inside-leg tuck and a hand exchange; it is not the selected straight speed-vault pattern. | [APA manual](https://motricidadehumana.org/wp-content/uploads/2015/08/parkour-techniques-and-movements.pdf), pp. 23–25 | [Parkour UK competency checklist](https://parkour.uk/wp-content/uploads/2018/03/L2CCPK-PK-Competency-Assessment-Checklist.pdf) lists speed and lazy/thief separately | High for the manual's convention; terminology varies. A supported foot tap is a progression, not the requested clean crossing. |
| Support phases matter: hand/foot loading and hand-only support have different mechanical roles. | [Maldonado et al., kong-vault inverse dynamics](https://www.tandfonline.com/doi/full/10.1080/10255842.2020.1714932) | [Adams, vault/landing study](https://www.researchgate.net/publication/342978645_Common_parkour_vaulting_techniques_landing_styles_and_their_effects_on_landing_forces) | Moderate applicability: kong/step/dash evidence must not supply speed-vault constants. Adams is an undergraduate thesis, not a speed-vault normative dataset. |
| A few key poses plus procedural interpolation are a viable animation approach, demonstrated with Overgrowth. | [David Rosen, GDC 2014](https://www.gdcvault.com/play/1020583/Animation-Bootcamp-An-Indie-Approach), session description | [Rosen's presentation slides](https://media.gdcvault.com/GDC2014/Presentations/Rosen_David_Animation_Bootcamp_An.pdf), indexed text identifies bicubic interpolation | High for the approach; does not prescribe vault timing or clearance. The full 50 MB PDF exceeded the web fetch limit. |
| Inertialization tracks pose differences and initial velocity, then removes the correction over a transition with overshoot controls. | [David Bollo, GDC 2018 slides](https://media.gdcvault.com/gdc2018/presentations/bollo_david_inertialization_high_performance.pdf), slides 17–35 | [Epic blend-node documentation](https://dev.epicgames.com/documentation/unreal-engine/animation-blueprint-blend-nodes-in-unreal-engine?lang=en-US) | High. Bollo's finite-duration quintic and a damped-spring implementation are different methods; neither source supplies this project's half-life. Overshoot controls limit the parameters, so velocity preservation is not unconditional. |

The selected speed-vault sequence, GASPALS selection/targets, Rosen approach and Bollo method were rechecked against the linked sources during the resumed implementation and independently reviewed. [Wolfire's 2005 article](https://www.wolfire.com/blog/2005/08/physics-based-animation/) describes COM-driven balance experiments; it is not evidence for the later few-keyframe interpolation method. American Parkour supports the same-side takeoff and hand stabilization; the APA manual explicitly supports feet leaving before the hand plant and sequential landing.

## Runtime design

`GaitVault.cs` adds a gait-owned state machine and pure `VaultCycle` geometry helpers; `UHPAVaultQuery.cs` separates coarse obstacle detection from motion planning. `GaitCycle` applies the layer additively. Shared data/settings/profile additions expose its command, state, diagnostics and tuning. The existing IK path receives the hinge and hand-contact output; vault calls `MantleCycle.KneeBend` and does not change `MantleCycle.cs` or station 10.

The selected technique pairs the final takeoff foot with the same-side hand. Both feet leave before palm contact, the legs fold toward the opposite side, and the lead then trail foot land into running. Capture starts from an actual planted gait stance, preserves its outgoing pose with decaying offsets, and compares feasible remaining-stance durations. It requires a reachable takeoff leg and a nonempty reachable palm interval. For above-hip obstacles only, the profile permits a limited stance extension, still subject to leg reach. A held same-side hand cannot plant; the layer can wait for another feasible stance but does not switch this technique to an opposite-hand vault.

The crossing pose combines pelvis yaw/roll, a backward lean, tucked legs and a counterbalancing free arm. The hand target is on the top plane with lateral placement derived from the measured shoulder. A reach search chooses additional roll and sampled plant/release times. The palm reaches over the front edge through a body-relative Bézier curve and lifts on release. This is procedural pose construction, not motion matching or imported mocap.

### Ballistic clearance and supported phases

Use `L = MinimumLegReach`, measured height `H`, actual limb lengths, reference joint positions and configured gravity `g`. The hips are a practical COM proxy, not a mass-weighted whole-body COM estimate. During flight the hips use captured forward speed and real gravity:

`x(t) = p + v t`, `y(t) = y0 + vy t − g t² / 2`.

For required height `Y` at depth `xe`, `te = (xe − p) / v > 0` and `vy ≥ (Y − y0) / te + g te / 2`. The planner evaluates both ends of an expanded crossing interval: a concave parabola reaches its minimum at an endpoint. It selects the lowest feasible vertical speed, bounded by `sqrt(2 g × VaultJumpFraction × L)`, and rejects plans above the cap. Minimum folding time is expressed in the body gravitational time scale `sqrt(L/g)`; speed therefore changes the required takeoff distance rather than imposing a fixed metre offset.

`HipClearance` evaluates the planned crossing pose: both measured hip joints, knees from the existing hinge helper, tucked ankle offsets, pelvis/thigh/shin proxy radii and four sole points. The lowest point plus the profile margin determines the required hips height. This is a posed geometry bound; the final corrected and solved pose still needs per-frame tests. `VaultCycle.Penetration` computes distance along a complete segment to the wall's depth/height rectangle, avoiding gaps between segment samples. The wall model is infinite laterally.

Takeoff loading and landing absorption are supported phases. Loading uses a smooth load curve followed by the push. With `max |S″| = 10 / sqrt(3)`, the load duration is constrained by `ts ≥ (10 / sqrt(3)) vy / (VaultLoadAccelerationG × g)`. The default acceleration budget comes from the lower end of the user's jump comparison, not human physiology. This analytic load bound does not certify the acceleration of the final entry/exit-corrected hips; that is measured separately.

### Landing height and gait return

`LandingHeight` is recomputed from the rig and landing floor rather than from a preceding vault's compressed landing pose. Start with neutral standing hips above the mean sole floor minus the existing gait rest lowering. Let `lead = max(VaultLandingReachFraction × L, 0.5 × dutyFactor × stride)`. For each leg, set `d = ankleReference − hipJointReference`, `R = LegExtensionLimit × leg.Reach`, and

`verticalReach = sqrt(max(0, R² − d.x² − (d.z + lead)²))`.

The permitted hips height is that leg's floor-relative ankle height, minus its hip-joint offset from the hips reference, plus `verticalReach`. Use the minimum of neutral height and both leg bounds. This derives a landing height compatible with both measured leg reaches at the planned forward step. It is a geometric planning bound, not a full proof after every ankle/flexion correction; solved ankle error and sole-floor clearance remain measured. The descending quadratic supplies touchdown time, and the takeoff minimum also ensures the arc can reach the chosen landing height.

Paired-foot ordering and contact limits are applied iteratively. Contact limiting uses the anatomical hip joint and hinge knee, constrains ankle angles, and lifts sole points above the selected front/back support floor. Airborne hip flexion uses an internal 116° limit, leaving four degrees below the user's 120° acceptance ceiling for numerical/solver effects. The allowance is an implementation choice, not a physiological claim.

The layer seeds running gait from the final contacts without incrementing its reset count; the jump layer's spring receives remaining landing absorption. Exit offsets predict one outgoing frame and then decay with the project's critically damped transition. This is inspired by pose-offset transitions but is not Bollo's finite-duration quintic, nor by itself a proof of velocity continuity.

## Parameter provenance


Values below match the current serialized `UHPAGaitProfile` initializers and their captured `UHPAGaitSettings` values. The showcase uses the profile; `Settings.Default` is not its tuning source. Every geometric multiplier or pose value without a measured derivation remains a tuning hypothesis. No value is claimed to be an original GASP traversal threshold.

| Parameter / current value | Derivation or status |
| --- | --- |
| `L`, `H`, limb lengths and joint positions | Measured baked rig data; `L = MinimumLegReach`. |
| Station knee/hip/chest heights | Measured joint landmarks minus mean sole-contact floor; knee wall is at least the existing step-over boundary `0.5 L` plus clearance. Missing chest uses the shoulder midpoint. |
| Station wall depth `0.12 H`, spacing `6 L` | Test-course design hypotheses, not reference measurements. |
| Station speed, Fr `1.25` / `0.8` | Test-course speed choices; convert by `v = sqrt(Fr × g × L)`. Vault minimum speed reuses the gait's run-exit Froude setting. |
| `VaultMaximumHeightFraction = 1` | Broad eligibility cap selected to include the measured mannequin chest landmark. The contact/trajectory planner must still reject infeasible cases. |
| `VaultMaximumDepthFraction = 0.33` | Thin/deep routing hypothesis. Not verified against original Epic chooser tables. |
| Lookahead `0.42 H + 0.55 v` | Profile query-reach hypothesis. Speed dependence follows the traversal design principle; these coefficients are project choices. |
| Landing probe offset `0.5 L`, floor-step allowance `0.25 L` | Query tolerances/placement hypotheses. They do not establish support beneath every predicted landing contact. |
| `VaultJumpFraction = 1.4` | Current profile rationale records the measured mannequin chest-course requirement as **1.319 L**, rounded upward to **1.4 L**. This is project traversal capacity for the measured rig/course, not human jump-height data. Maximum takeoff speed is `sqrt(2 g × 1.4 L)`. |
| Posed-leg clearance | Compute required height from the actual crossing pose's pelvis, thigh/shin capsule and sole envelope, then add the margin; it is not a generic hurdle COM-rise constant. |
| Margin `0.05 L`; additional hips margin `0 L` | Exposed clearance hypotheses; final solved-pose tests determine adequacy. |
| Capsule radii: thigh `0.05 H`, shin `0.035 H`, pelvis `0.0955 H` | Exposed rig-shape proxies, not measured mesh envelopes. Rendered skin can differ; inspect films as well. |
| Minimum rise `0.06 H` | Artistic/planning floor, not a sourced speed-vault norm. Actual required trajectory may demand more. |
| Stance duration `0.25–1.25 ×` actual remaining stance | Search range hypothesis. Values above 1 are considered only for obstacles above measured hip height and remain subject to takeoff-leg reach. |
| Minimum fold duration `0.65 sqrt(L/g)` | Profile timing hypothesis scaled by the body's gravitational time scale. The dimensional scaling is derived; coefficient `0.65` is tuning. |
| Tuck offsets: side `0.15 L`, down `0.35 L`, forward `0.35 L` | Artistic pose hypotheses in the pelvis frame, transformed through measured hip joints. |
| Pelvis yaw `15°`, roll `65°`, trunk lean-back `15°`; extra reach roll up to `45°` | Exposed artistic/reach settings. Reference frames provide qualitative direction, not measured universal angles. |
| Arm reach `0.97 ×` measured maximum | Contact margin hypothesis. Accepted plant/release times come from sampled shoulder-to-wrist reach; a nominal reach setting is not a contact-duration constant. |
| Hand release `0.08 s` | Exposed contact-transition hypothesis. |
| Landing reach `0.2 L` | Exposed stride hypothesis; actual lead is the larger of this and half the running stance distance. Landing hips are capped by both measured leg reaches at this lead, as derived below. |
| Toe-off roll `28°` over `0.08 s`; plantarflexion limit `45°` | Exposed artistic/contact settings. Plantarflexion limit is an angular ceiling, not necessarily the raw airborne foot pose. |
| Entry half-life `0.06 s`; exit half-life `0.09 s`, exit window `0.4 s` | Exposed project spring-transition choices; neither Rosen nor Bollo supplies these values. |
| Hip flexion acceptance `120°`; internal allowance `116°` | User requirement, with a four-degree solver allowance; validate actual solved bones. |

The remaining exposed shape and timing settings are:

| Additional setting / default | Derivation or status |
| --- | --- |
| `VaultFoldFrontFraction = 0.55` | Leading leg envelope before the wall / L; planning hypothesis. |
| `VaultBallisticPaddingFraction = 0.35` | Padding / L on each side; expanded interval depth is `depth + 2 × padding × L`, retaining the former `0.7 L` total. |
| `VaultRotationBlendSeconds = 0.15` | Entry pelvis and head rotation timing; artistic transition hypothesis. |
| `VaultFlightFootDegrees = 30` | Raw flight foot pose before ankle/contact limits; artistic default, distinct from the plantarflexion ceiling. |
| `VaultReachArmDegrees = 70` | Plant-side reach pose before palm IK; artistic default. |
| `VaultFreeElbowRadians = 0.3` | Flight elbow pose, stored in radians to preserve the existing exact value; artistic default. |
| `VaultLoadAccelerationG = 23` | Configured-gravity multiplier for the takeoff-loading bound. The default uses the lower end of the user's jump comparison; it is not a researched human acceleration standard. |
| Back-face allowance `2 × VaultClearanceFraction × L` | Reuses the profile clearance margin; default `2 × 0.05 L = 0.1 L`. |
| Cross-end minimum time `VaultStartHalfLife` | Reuses the entry time scale; default `0.06 s`, matching the former fixed value. |

The fixed normalized palm Bézier control points are **chosen body-relative curve controls**, not measured motion-capture data or researched numerical standards. Relative to the planned palm, the approach points use backward/up offsets `(0.45, 0.20) L`, `(0.35, 0.20) L`, `(0.10, 0.12) L`, then the palm itself. They define an overhead approach shape; actual wrist reach is limited separately. The release offsets `0.04 L` backward and `0.08 L` upward are likewise artistic curve controls. No original GASP threshold or parkour biomechanics claim is attached to these coefficients.

Other fixed contact-window guesses and gaze/balance ratios remain documented pose hypotheses. Numerical search iteration counts and finite-difference intervals are algorithmic accuracy choices, distinct from artistic tunables. Back-face clearance and the minimum cross-end interval explicitly derive from the existing clearance and entry settings. PlayMode proxy radii read each body's captured settings, matching runtime and EditMode.

## Query and host contract


- `UHPAVaultQuery.Allowed` means coarse traversal eligibility. The query uses front rays, three top samples, a back-face ray, one landing-floor point and one headroom ray. A point-ray result is not a swept full-body clearance guarantee.
- Headroom is sampled at the support floor plus `H`, not over the entire planned raised head trajectory. Landing support is sampled beyond the maximum accepted depth, not independently under both computed landing footprints. Hosts needing arbitrary ceilings, gaps or narrow landing platforms must verify the planned swept body and landing contacts before committing movement.
- Top samples use a fixed lateral spread; the actual palm point uses measured shoulder geometry and can differ from those sample positions. The current query does not re-probe the final planted palm or identify a support collider for it.
- The two query stages retain the request's input across frames. The accepted obstacle/ground heights are then captured for the vault. Moving/deforming obstacles and moving landing surfaces are unsupported; a host must provide stable geometry or add invalidation and replanning.
- Planning treats the obstacle as a flat-topped wall extruded indefinitely along its lateral axis. PlayMode checks finite wall boxes. Neither representation is a general irregular-mesh collision solver, and accepted slope tolerances do not establish a full sloped-top contact solution.
- The host owns root translation, collision and traversal arbitration. The demonstration follows a kinematic straight route and keeps the root at the support-floor level while the pose lifts the hips. A gameplay controller must supply its own swept capsule/root path and must not interpret visual clearance as controller collision clearance.
- Maintain the captured forward speed and straight approach during an active vault. Mid-vault turning/stopping, collisions that block root movement, cancellation and traversal arbitration require host policy beyond this station demonstration. Capture refuses active jump/crawl/mantle; that exclusion is not a complete controller arbitration system.
- The showcase suppresses stale terrain-foot results for the whole vault/exit blend. Other hosts must provide an equivalent handoff to fresh landing-foot probes; this suppression is not automatic inside every package consumer.
- Unreachable palm targets are marked unplanted and clamped to arm reach; contact feasibility does not fade palm weight by itself. Report actual planted-frame count and solved palm error rather than assuming a planned hand window stayed in contact throughout.
- Continuous segment-to-box distance checks cover each evaluated frame's capsule segment. They are not continuous-time collision detection between frames. Final acceptance should name the sampling rate, proxy radii and numerical tolerance.

## Showcase and verification contract

Station 12, “Перелёт через препятствия”, uses Watcher, slow Watcher and mannequin, each with knee/hip/chest-relative walls. `V` selects it directly and `[` / `]` traverse the full station list. The root follows a straight kinematic running route, with stopping and turning beyond the walls; the return journey crosses the same walls in reverse order. The scene is rebuilt through `UHPA → Playground → Rebuild Terrain Showcase`; adding this station raises the expected terrain body count from 33 to 36.

EditMode coverage includes query classification and nonfinite inputs, thin/deep/low/high obstacles, sampled support/headroom rejection, analytic penetration, feasible/rejected trajectories, contact ordering, scale and frame-rate variants, starting-phase variants, continuity and geometric limits. These tests are finite scenario coverage, not all-rig or all-terrain guarantees.

The current PlayMode test evaluates actual solved bones and foot proxies at 60 Hz against finite wall boxes. It requires all three bodies to complete all three walls in both directions (18 passages total), at least one planted palm frame per passage, no gait resets or nonfinite state, and wall/floor penetration no larger than the unchanged numerical allowance `0.002 L`. Capsule segment distance is evaluated continuously along each segment at each tested frame; it is not swept collision detection between simulation frames. Proxy radii use the body's captured settings. The test also strictly checks knee turn below 30°, hip flexion at most 120.01°, separated feet, ankle angles within their profile limits plus 0.1° measurement tolerance, and requested-versus-solved ankle error at most 0.005 L. Hips acceleration and actual palm error are logged. The EditMode geometric oracle uses the hinge helper; the PlayMode evaluated bones provide the constrained-IK verification for the three showcase bodies.

Render Watcher at least 15 fps from side and three-quarter-behind. Keep `yield return null` after each `director.Tick` so skinned meshes render the new pose. Inspect takeoff, plant, crossing, release, landing and next stride against the supplied reference. Films supplement proxy tests because capsule radii are not exact mesh envelopes. Temporary film helpers and generated output are excluded from the commit.

## Verification record

The resumed baseline ran 11 targeted EditMode tests: **8 passed / 3 failed**. The failures were low/hip crossing knee pops and no chest-wall takeoff. The baseline film run completed two of three Watcher outbound walls and exposed penetration. Later diagnostics expanded foot/hand/head proxies and added floor/ankle checks; compare like-for-like measurements and name changed proxies rather than attributing every difference to motion alone.

| Evidence | Result |
| --- | --- |
| Targeted EditMode | `runs/iteration-t-edit.xml`: **15/15 passed**, including three heights, three approach phases, 0.75/1.5 rig scales and 30/60/120 Hz cases. |
| Station 12 | `runs/iteration-t-film.xml`: strict station check and film passed; **18/18 passages**, six per body, no misses/resets/nonfinite state. Each passage has actual planted palm frames. |
| Solved-pose clearance at 60 Hz | All bodies: wall penetration **0.00000 L**, worst floor sole penetration **0.00001 L** (rounded). Unchanged strict tolerance is 0.002 L. |
| Watcher | Hips **11.8 g**, knee turn **21.8°**, hip flexion **116.0°**, feet crossing **−0.0631 L** (negative means separated). Palm error **0.00001 L**; ankle target error **0.00001 L**. |
| Mannequin | Hips **20.5 g**, knee turn **17.7°**, hip flexion **112.4°**, feet crossing **−0.0884 L**; ankle target error **0.00002 L**. Hips peak is in the route's run-out, after the vault. |
| Slow Watcher | Hips **10.2 g**, knee turn **20.7°**, hip flexion **116.0°**, feet crossing **−0.0624 L**; worst ankle target error **0.00288 L**, on an airborne foot. |
| Ankle angles | All three: actual dorsiflexion **39.0°** (profile 40°), plantarflexion **45.0°** (profile 45°). |
| Scene rebuild | Rebuilt through `GaitShowcaseSceneSetup.BuildTerrainScene(false)` and saved with the existing GUID. Semantic comparison of all 476 YAML objects found no content difference: station 12 is constructed by runtime code. Original internal IDs retained to avoid unrelated scene churn. Rebuilt file/log/comparison retained in scratch. |
| Full UHPA EditMode | **444/444 passed**, zero skipped: package 419/419 (`runs/final-full-edit-20261109.xml`) and playground editor fixtures 25/25 (`runs/final-playground-edit-20261109.xml`); matching logs alongside. |
| Full UHPA PlayMode | **298/300 passed**, zero skipped, across all four UHPA PlayMode assemblies: package/host 265/265 (`runs/final-full-play-20261109.xml`); showcase/performance 33/35 (`runs/final-showcase-performance-play-20261109.xml`). Only the two allowed baseline failures remain: `CrawlShowcaseTests.ThreeBodiesAndHeldVariantsKeepEvaluatedSupportsForFiveSeconds` (zombie knee/shin below floor) and `TerrainShowcaseTests.EveryBodyClimbsAndDescendsItsCourseCleanly` (station 5 mannequin hips 38.52 g against 35 g). Vault passes the strengthened strict checks; no new failures. |

Baseline Watcher was **2/3** outbound with **0.22072 L** wall penetration, **27.1 g** hips peak, **53.6°** knee turn, **189.7°** measured hip flexion and **+0.15 L** crossed feet. Final Watcher is **6/6** across both directions with the values above. The later test adds stricter proxy/floor/ankle coverage; the baseline is evidence of the old defects, not a controlled biomechanical experiment.

### Inspected film and reference comparison

Artifact root (local, deliberately uncommitted):
`/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/vault/`

- `final-quarter-15fps-20261109.png`: three-quarter-behind contact sheet, inspected across all three walls.
- `final-side-15fps-20261109.png`: side contact sheet, inspected across all three walls.
- `final-quarter-30fps-20261109.mp4` and `final-side-30fps-20261109.mp4`: films from 148 rendered frames per view in `iteration-t-film/`.
- `vault.png` / `overview.png`: supplied reference sheets. Original video remains in the user's Downloads folder.

The films show a continuous approach, a top palm plant, lateral folded-leg clearance, sequential landing and an immediate running exit. The selected side vault reads clearly in both views. Compared with the GASP mocap, this version has a more horizontal/rolled body, a longer tuck hold and a more stylized free-arm reach. It does not reproduce the reference's subtle torso timing or its multiple vault variants. No mesh intersection or knee flip is visible in the inspected sheets; capsule tests provide the quantitative clearance evidence, with the proxy limitations above.

Temporary film/rebuild scripts were removed from Assets before the full suites. Frames, videos, logs and generated output assets are not committed. No push is authorized. Additional vault styles, dynamic-obstacle replanning and a general gameplay collision/controller implementation remain outside this change.
