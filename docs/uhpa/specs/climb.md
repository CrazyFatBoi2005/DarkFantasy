# Reference-driven box climb

Status: implementation and visual validation in progress. Supersedes the left-lead, one-palm/press/knee-first mantle pose design; query height classes remain availability categories.

## Fast timing requirement — 2026-11-09

The accepted target is **about 1.0 seconds for the low box through 1.5 seconds for the high box**, measured from first edge-hand contact to upright support over both feet. Approach and walk-out are outside this interval. The pre-retiming working state is preserved in commit `093bf969`; its slow timing is superseded. Profile settings `MantleLowClimbSeconds` and `MantleHighClimbSeconds` expose the requested endpoints. Zero values in older serialized profiles migrate to 1.0/1.5 seconds.

The supplied UE5 quality film was independently decoded: 516 frames, 60 fps, 8.600 seconds. Its final high mantle first contacts the edge at frames394–396 and reaches near-upright walking at477–480: **1.350–1.433 seconds**. Both hands contact at397–399, compact foot placement occurs around450–456, and hand unloading around454–463. These are visual brackets, not force measurements. This is a jump/cat-hang with nearly simultaneous feet; it supplies timing and smoothness guidance, **not the required contact sequence**. [Epic's primary context](https://www.unrealengine.com/blog/game-animation-sample?lang=en-US) identifies the sample; the numeric timing comes from the local film, not the article.

Additional HOLD I9/I11 and London Parkour footage were inspected. I9 uses simultaneous feet and I11 knee support. London Parkour's [Stepping Up](https://londonparkour.com/tutorials/how-to-climbup-stepping-up/) (`0U8tpMvst8I`), [Side View](https://londonparkour.com/tutorials/climbup-side-view/) (`HwJHjgPDu-0`) and [Full](https://londonparkour.com/tutorials/how-to-climbup-full/) (`pMSvVRQ27OU`) show drills or slow/reversed playback; their encoded frame rates do not establish execution speed. No exact fast human outside-right-sole → left-sole → stand recording was established. These videos remain local viewing references, with no redistribution permission claimed.

A later dense BVH/author-MP4 measurement separates actual execution from preview playback. Every HOLD frame below uses the pinned recording's `.008342s` interval. First touch is bracketed from skeleton/edge geometry and visible author-rendered frames, not force or fingertip sensors.

| Clip | First edge hand (source frames) | Both feet | Upright | First hand→upright |
|---|---|---|---|---|
| I7 | 575–585 | 815–835 | 955–970 | 3.087–3.295s |
| I15 | 770–780 | 965–980 | 1095–1110 | 2.628–2.836s |
| I9 | 930–940 | 1065–1075 | 1180–1200 | 2.002–2.252s |
| I11 | 750–765 | 1035–1055 | 1255–1270 | 4.088–4.338s |
| I13 | 575–585 | 940–960 | 1135–1150 | 4.588–4.797s |

I9's nominal first-hand→takeoff phase is.66736s, takeoff→both feet.45881s, and both feet→upright1.00104s. Its gain comes mainly from bringing both feet up together, rather than proving uniformly shorter phases in the requested ordered action. I7 takes2.04379s to acquire both feet and1.12617s thereafter; I15 takes1.66840s and about1.04275s. I15 is visibly upright before its final1140 follow-through key, which must not inflate measured standing time. The only measured≈1.4s action here remains the different GASP traversal: first hand→both feet.900–1.033s, both feet→upright.350–.500s. Detailed ordered-action compression remains a design hypothesis. Measurements, source hashes and exact-frame sheets: scratch `fast-timing/candidate-timing-20261110/faster-hold-timing-research-20261110.{json,md}`; [pinned HOLD source and previews](https://github.com/rai-opensource/hold/tree/f80b04d384d4ec8922c88deada878c88597a3cf9), [CC BY4.0](https://github.com/rai-opensource/hold/blob/f80b04d384d4ec8922c88deada878c88597a3cf9/LICENSE).

The nonuniform phase schedule below is therefore explicitly a **retiming hypothesis**, informed by the measured ~1.4-second quality reference and the user's target. Captured geometry and contact order come from I7/I15. Support pauses and recentering shrink most; the high mantle retains more time for its initial pull and foot clearance. Source hand-anchor→stand durations are I7 `(960−600)×.008342 = 3.00312s` and I15 `(1140−795)×.008342 = 2.87799s`; these anchor times do not independently establish first finger contact.

| Event after hand anchor | Low fraction / seconds | High fraction / seconds |
|---|---:|---:|
| Right sole plant | .23 / .230 | .38 / .570 |
| Weight transfer | .36 / .360 | .49 / .735 |
| Left sole plant | .67 / .670 | .72 / 1.080 |
| Right recenter liftoff | .70 / .700 | .75 / 1.125 |
| Right recenter touchdown | .82 / .820 | .87 / 1.305 |
| Final recorded stand key | 1 / 1.000 | 1 / 1.500 |

These are construction-clock fractions before the physical standing-landmark correction, not final measured event times. A monotone C1 Hermite clock maps these events onto the recorded poses. Body, limbs and clearance transitions must all use that same source clock; accelerating a separate limb clock changes silhouettes. Approach keeps its source physical duration with the existing square-root body-size scaling hypothesis. The first schedule reached standing before its final captured key (.917–1.333s). A derived standing landmark now applies the profile interval to the standing event and retains the remaining source follow-through afterward. Its predicate and configured-interval tests pass. An independent geometric first-palm-contact observation starts the actual timer even before scheduled hand support. The earlier PlayMode draft measured about1.07–1.52s, but the completed clock-repair/ankle-depth film supersedes that result: low/middle/high observed intervals are Watcher1.15/1.25/1.95s, mannequin1.1667/1.25/2.00s, Zombie1.0667/1.45/1.90s. The long high intervals start at illegal entry-hand crossings from inside the box; actual-input tracing proves the IK goal itself takes that path. Scheduled stable-hand→standing remains1.5s. The user’s first-actual-contact timing and physical entry requirements are therefore **not yet met**, and no timer compensation is accepted as a repair.

Current validation is **failing**. The latest coherent source-foot/clavicle/body retarget film is `fast-film-20261110-013221`: all nine climbs complete, with24 verified640×480/15fps MP4s and six side/rear sheets independently inspected by the coordinator and film owner. First contact now includes both the calibrated palm proxy and actual hand-owned skin vertices/incident edges; the earlier proxy-only films could miss early material contact. Standing requires both calibrated soles supported, neutral hips height, and the hips projection inside the actual sole convex hull (a geometric support test, not a force/COM measurement). Observed first-hand-contact→standing intervals are:

| Body | Low | Middle | High |
|---|---:|---:|---:|
| Watcher | 1.150s | 1.433s | 2.000s |
| Mannequin | 1.300s | 1.500s | 2.033s |
| Zombie | 1.300s | 1.533s | 1.917s |

The high box still exceeds the requested interval. The focused suite now passes **91/91** (`fast-focused-20261110-013024`), including original low/middle/high fixtures and new source/retarget regressions. Actual maximum hips acceleration in the nine filmed cases is11.93g, below the unchanged21g bound; active leg-goal reach is≤.995. Repairs preserve the current signed annulus branch, decouple free-foot top-clearance height from the body trajectory, project free feet onto the physical reachable annulus and calibrated floor, and remove a floor-contact C0 jump at liftoff. None widens physical limits. These results supersede the old107.6g synthetic and60.36g actual failures.

Physical acceptance nevertheless remains blocked: entry hand goals/material still penetrate the box, ankles exceed their profile limits, and high Watcher has a.348L knee step/43.85° turn. Native IK reproduces requested endpoints and predicted knees, so these are retarget-trajectory defects. An independent knee-circle calculation proves that with the offending frame's hip and ankle fixed, the closest120°-valid knee is still.348L from the previous knee: changing only the knee pole cannot repair it. A proposed guarded-depth body correction was numerically rejected because it worsens that step to.389L. The actual trajectory must change; no knee/hip/continuity tolerance change is accepted. No final acceptance is claimed.

Earlier broad runs passed568/573 EditMode and299/303 PlayMode. Subsequent targeted packet/native and walking fixes pass; Terrain now has only the permitted pre-existing mannequin hips peak38.5246g. Final full suites must be repeated after physical mantle repairs. The first broad EditMode run aborted in Mono large-value argument copying; explicit boxing repairs that isolated NUnit assertion. Artifact paths below are relative to the task scratch directory. Earlier film/metrics sections are historical diagnostics, superseded by this status.

## Accepted motion and source

Both palms reach the real top edge, the **right sole** lands outside the current right-hand position, then the left sole lands, followed by standing and walking out. At least one palm supports the body until the right sole lands. The high reference releases/repositions the right hand before that touchdown; both palms are not required to remain planted throughout. No knee support. The UE5 sample is quality guidance only.

Primary reference: **HOLD I7, original 100% scale**, RAI Institute and Boston Dynamics, *HOLD: Humanoid Omniskill Loco-manipulation Dataset* (2026); performer Jonathan Foster. The dataset is real Vicon optical human mocap. We mirror left/right, retime the captured poses, flatten the lead edge/toe contact, and retarget measured positions to body dimensions and box geometry. The recorded low leading foot lifts during the reach; this overlap is retained, while its top touchdown remains after both hands. These are adaptations, not claims that the recording exactly matches the requested motion.

- [Repository/attribution](https://github.com/rai-opensource/hold)
- [Pinned original I7 BVH](https://media.githubusercontent.com/media/rai-opensource/hold/f80b04d384d4ec8922c88deada878c88597a3cf9/data/bvh/100_percent_scale/I7.bvh)
- [Pinned original I15 BVH](https://media.githubusercontent.com/media/rai-opensource/hold/f80b04d384d4ec8922c88deada878c88597a3cf9/data/bvh/100_percent_scale/I15.bvh): high-box geometry, frames676–1140; its spatial origin remains frame750.
- [Pinned license](https://github.com/rai-opensource/hold/blob/f80b04d384d4ec8922c88deada878c88597a3cf9/LICENSE): **Creative Commons Attribution 4.0 International**; redistribution/adaptation permitted with attribution, license notice and modification disclosure. [License terms](https://creativecommons.org/licenses/by/4.0/).
- [Processing/coordinate documentation](https://github.com/rai-opensource/hold/blob/f80b04d384d4ec8922c88deada878c88597a3cf9/docs/process.md): sole contacts are estimated, prop dimensions inferred from captured transforms; these are measurement limitations.
- [Authors' previews](https://github.com/rai-opensource/hold/blob/f80b04d384d4ec8922c88deada878c88597a3cf9/docs/preview.md): rendered skeletons and props, **not RGB camera footage**.

Only derived normalized numerical poses are committed; source BVHs remain in task scratch/downloads. I9, I11, I13, I15 were screened. I9 has a near-simultaneous feet-up technique; I13 uses knee support on the high box and is rejected. A later exact joint/prop reconstruction corrected the initial visual classification of I15: it is sole-first (the low knee is still in front of the face, then rises above the top before the foot contacts), with earlier body pull and a lead-side hand that releases/moves inward before sole contact. I15 supplies the measured high-reference body curve and timing; it is not treated as an exact held-two-hands/full-sole match. CMU was also searched, but its indexed stepstool/playground clips were less directly matched than I7.

Silhouette/technique supplements (viewing links, no video redistribution): [London Parkour: Two Foot Crane](https://londonparkour.com/tutorials/how-to-climbup-two-foot-crane/) and [Stepping Up](https://londonparkour.com/tutorials/how-to-climbup-stepping-up/). These show foot-to-side and weight transfer; their different wall starts are not the requested entry.


### Correction: estimated foot markers are not a shoe outline

Exact BVH hierarchy/offset inspection establishes that `SoleHeel_Estimated` is a child of the ankle with I7 local offset `(.00488,−.00250,−.10093)m`, almost straight downward, while `SoleToe_Estimated` is a child of the metatarsal joint with offset `(.00337,.00143,−.06982)m`. The pinned processing documentation promises estimated ground-flat bones, not anatomical posterior heels and distal toe tips. No foot mesh or full-shoe outline was found in the pinned dataset. At I7 frame645, the actual ankle is **−.048841L** behind the edge and **+.034247L** above the top; the estimated heel origin is+.006509L in depth but **−.063575L below the conservative top-height envelope**, while the toe origin is+.138395L in depth and+.011534L above it. Thus their projected horizontal interval cannot prove whole-sole support. At I15 frame885, actual ankle depth is−.092083L.

For the measured Watcher shoe, forcing full containment shifts its ankle inward by **.148993L** relative to the I7 source ankle; flattening that shoe additionally raises its ankle **.140828L**. Keeping source ankle depth instead yields approximately .65443 of the target shoe's depth interval on top (a geometric projection, not pressure or area). The next retarget must use the recorded ankle trajectory plus actual calibrated target shoe geometry, with a positive real top contact patch, rather than interpreting estimated marker names as full-shoe boundaries. Evidence and reproducible FK: scratch `fast-timing/source-footmarker-audit-20261109.md` and accompanying JSON/scripts. These findings explain a systematic retarget error; no successful physical result is claimed yet.

Actual ankle coordinates can be recovered without another trajectory approximation: `ankle = pelvis + pelvisDelta * sourceBindHipSocket + recordedHipToAnkleReach`. Measured mirrored right socket vectors in L are I7 `(.094679318852,−.002295469321,.003796331959)` and I15 `(.094729268102,−.001634246708,.002747678412)`; left is their negative. This reconstructs all32 retained source frames within9e−16L. Reconstruct endpoints before interpolation: reconstructing after quaternion interpolation can differ by .003204L. Scratch `fast-timing/source-ankle-coordinates-20261109.*` contains the derived numerical table and method. Full source foot rotation deltas, using the same frame0 baseline as the pelvis, are in `source-foot-quaternions-20261109.*`; their use must keep calibrated sole offsets and collision extents consistent with the foot orientation.

The runtime must use the canonical table's robust fixed edge, consistently with its pelvis/limb samples: first-right-contact ankle depths are **I7−.048721762550425L / I15−.091604780216633L**. The preceding marker audit used each frame's prop edge; its slightly different depths quantify the same pose in a different edge frame and must not be mixed with canonical pelvis coordinates.

The previous high-floor preparation reused I7's15.078°/16.243° proxy toe-off angles. I15's lead foot progresses from3.776° at795 through16.746° at806 to25.029° at808; ankle height rises .1241→.1592→.1828L. The high trailing proxy angle is17.713° at806 with substantial foot yaw (about36°). These proxy angles and full-quaternion forward pitch are different diagnostics. Full measured foot rotation is the grounded replacement for a reused low-clip angle, but its integration and resulting reach/clearance checks remain pending; the measurement alone does not prove it fixes the free-leg reach failure.

## Extraction

`climb-keyposes.json` and `climb-high-keyposes.json` are the canonical derived tables, including measured joint positions and joint-angle diagnostics. BVH local rotations are composed in declared channel order, then forward kinematics reconstructs world positions. The file uses Z-up metres; approach is +X and the original lead is left. Mirrored UHPA coordinates are `(right, up, depth) = (source Y − approach pelvis Y, source Z − floor Z, source X − front edge X) / L`. Source side labels are swapped. Angles are degrees; hip/shoulder flexion is sagittal projection, knee/elbow is 180° minus internal segment angle, ankle is 90° minus shin/toe angle, spine is trunk pitch minus pelvis pitch. They are diagnostics rather than universal anatomical Euler angles. Runtime knee hints use the measured knee minus its corresponding upper-leg hip joint, rather than the global pelvis. `pelvisRotationXYZW` additionally records full bind-relative pelvic rotation, with the matrix/baseline convention embedded in the JSON. This retains the source yaw/roll that a sagittal pitch alone loses (e.g. roughly34° roll at645). A dense scan of all source frames finds maximum gross sagittal hip flexion139.286° at637; the ten selected keys peak136.253° and therefore do not fully bound that diagnostic. Crucially, the full bind-relative pelvic-frame diagnostic (the runtime HipFlexion convention) peaks at **115.058° at689** for the lead leg and99.176° at805 for the trail leg. These projections measure different things: the recorded pelvic yaw/roll accounts for much of the apparent sagittal over-flexion. Both are retained and named separately in the JSON.

Source SHA-256: `7d45cc5ba01f2df5e90aa7e863ee6c5e43c9be0f9dc1f33df40b4fa2b4eb3ebd`. Recorded frame interval **0.008342 s** (~119.875 Hz), measured leg length **0.89921 m**, conservative estimated prop-top envelope **0.93740 m = 1.04247 L**. Source frames 540–960 span **3.50364 s**; normalized time is `(frame − 540)/420`. The source prop is slightly tilted; its maximum corner height is an envelope, not a surveyed horizontal platform height.

| Source frame | t | Pose (after mirror) | Pelvis right/up/depth (L) | Trunk/pelvis pitch (°) |
|---:|---:|---|---|---|
| 540 | 0.0000 | approach | 0.000/1.084/-0.835 | 8.8/-1.7 |
| 600 | 0.1429 | hands plant | -0.049/1.111/-0.462 | 22.9/8.3 |
| 615 | 0.1786 | right foot rising | -0.039/1.166/-0.394 | 25.3/8.6 |
| 645 | 0.2500 | right edge contact | -0.015/1.205/-0.284 | 25.0/-0.8 |
| 705 | 0.3929 | weight transfer | 0.090/1.253/-0.155 | 37.4/7.0 |
| 735 | 0.4643 | left foot lift | 0.235/1.474/-0.090 | 63.7/24.3 |
| 780 | 0.5714 | left clears edge | 0.389/1.815/0.025 | 86.5/41.5 |
| 825 | 0.6786 | left top contact | 0.271/1.890/-0.027 | 86.7/44.1 |
| 885 | 0.8214 | right recenter | 0.120/2.059/0.030 | 53.3/22.5 |
| 960 | 1.0000 | stand | 0.195/2.117/0.238 | 7.2/-3.7 |

Observed events are inferred from stable wrist/sole trajectories, not force plates. Both wrists stabilize near frame585–600 (t≈0.107–0.143); source lead lift begins around570 (t≈0.071), edge/toe contact around645 (t=0.250), lead-side hand release around660 (t≈0.286), opposite hand release around750 (t=0.500), trail top contact around825 (t≈0.679), lead recenter around870–900 (t≈0.786–0.857), upright by960. Frame570 is also retained as an exact contact-boundary sample: its measured forward/up hand apex is important because interpolation directly from540 to600 passes too close to the shoulder. The runtime keeps ten main artistic poses plus this measured boundary and necessary contact knots. The raw record overlaps reach and lead lift; the adapted cycle preserves that overlap and requires hand plant before top touchdown. Trail liftoff may overlap lead swing; **touchdown** order is right then left. The source briefly holds a crouched top-out; fast retiming compresses that hold while preserving its pose and support changes.

## Retarget and verification

The runtime retargets the same measured keys once per query into a compact blittable table. Monotone cubic Hermite curves interpolate pelvis and foot positions; measured knee/elbow bend planes are transported from recorded reach to actual reach before existing two-bone IK. Contact state is separate from source-pose drive: releasing a palm does not immediately blend that hand into walking through the box. Existing entry capture and exit inertialization remain.

Body geometry is measured through UHPA limb data and anatomy roles; runtime has no bone-name lookup. Neutral hip height is measured above the calibrated sole plane, not above the imported skeleton origin. Static source wrist trajectories drive reaching/recovery; planted targets stay on the real top. Fingers face into the box using calibrated palm/thumb axes. The right sole is flat and outside the right hand. Initial heel overhang can be a necessary proportion adaptation; left touchdown, right recenter and standing use the complete calibrated sole inside the real surface. The former I7 1.0/I15 .3432983 support-fraction interpretation is withdrawn: it projected two estimated marker origins, not a full shoe outline, and ignored their different heights relative to the conservative box envelope. The source-marker correction below is pending runtime verification. Walking feet prepare at floor launch anchors before the source swing.

Entry arm retarget uses the actual blended pelvis/spine/chest shoulder chain. Captured and source reaches blend direction and radius through the measured hand apex, then converge on the fixed surface contact. A Cartesian wrist offset could pass inside the limb's minimum reachable radius even though both endpoint poses were valid; the mannequin draft demonstrated that failure. The reference's raw high780 hand/elbow channel is retained coherently even though its body bounce is omitted.

Exit testing exposed an existing walking-roll defect on the zombie's long-thigh/short-shin/long-toe proportions: raising the heel increased ankle dorsiflexion, and an uncapped feed-forward correction amplified it into a35.2° frame. The protection is now scoped to measured long-thigh/short-shin anatomy whose ankle-to-toe lever exceeds its shin: it retains a valid phase/flat support before correction and caps the complete catch-up. Ordinary proportions retain the foundation roll/feed-forward behavior. This geometric selector is a validated scope hypothesis, not a universal proof of feedback direction. This preserves mantle-to-walk continuity without changing the mocap poses or widening acceptance bounds. Focused regressions use the measured asymmetric limb/foot dimensions and test ankle limits, reach, sole clearance and angular rate together.

The following are explicit **retarget hypotheses**, not mocap measurements:

| Adaptation | Value/rule | Grounding and limitation |
|---|---|---|
| Duration/body scale | Profile 1.0–1.5s hand-anchor→final key; source approach separately scaled by `sqrt(L / .89921)` | Fast schedule above supersedes whole-clip source duration; body-size scaling is a hypothesis. |
| Duration editor/validation range | .25–3.0 seconds | Interface guard hypothesis, not measured safe motion limits; acceptance targets remain1.0–1.5 seconds. |
| Contact/numerical guard | .005 L | Existing v4 collision-envelope tolerance, reused as a geometric guard. |
| Flat-sole edge lift | .05 L, including a .10 L swing contribution | Source estimated heel lies roughly .05 m below the lip during toe/edge contact; added whole-sole clearance is an adaptation. |
| Whole-sole crossing | 80% of swing | Adapted waypoint timing; source forefoot and heel cross separately. |
| Lower-box height delta | Apply during approach by hand plant | Retarget hypothesis outside the two measured heights; preserves subsequent source-relative upper-body geometry. |
| Higher-box height delta | Blend from the interpolated trail liftoff to lead touchdown | Extra rise after floor push; extrapolation outside the two measured heights. |
| Hand pose → walking | Fade over855–960 | Recovery adaptation, separate from measured contact releases660/750. |
| Preparation step arc | .106573371 L applied to either foot | Height measured for the source trailing sole at540; applying it to both preparations is a hypothesis. |
| Motion/collision acceptance | .005 L penetration, .01 L contact; existing continuity limits | Numerical QA hypotheses inherited from the earlier oracle, not scientific anatomical limits. |

Additional retarget assumptions are explicit: floor launch anchors use the recorded low-reference liftoff position; preparation uses staggered intervals ending at each measured liftoff; source I7 toe-off angles15.0784°/16.243° are reused for high preparation. Captured hand offsets fade horizontally by hand plant and vertically by the measured hand apex (570/780); the fade shape is an adaptation. I15's preparatory body bounce is omitted while its hand apex remains. Pole transport follows the shortest arc, and the reference-only lower-bone-frame follow weight is1; these preserve source bend orientation without claiming a measured new style parameter.

Free-flight retarget preserves the recorded FK hip-to-ankle radius after scaling the actual upper/lower segments, then fades onto fixed contact with the same contact-blend clock. This prevents world-position interpolation from shortening a dangling leg and folding its knee into the face. A floor guard uses the actual rotated sole minimum. The rounded whole-foot envelope radius is approximated by `min(calibrated half-width, half ankle-to-sole height)`; mesh thickness is not measured, so this radius is an explicit geometric hypothesis. Floor launch and swing anchors both respect that envelope at the measured toe-off angle. No sampled posture/clearance search is used.

Contact retarget uses analytic minimum/maximum reach from measured segments and profile joint limits, with the pelvis above planted ankles/wrists. This is a geometric retarget assumption, not a posture search. The inherited start half-life.1s, inertia half-life.09s, blend-out.45s, release span.1 normalized time, and query stand-depth guard.02L remain foundation hypotheses. Small1e−4/1e−6 guards and the−.99999 antiparallel cutoff are numerical safeguards. Source peak pitch values cap only added hinge; larger measured high-source rotations remain intact.

The source resampled at60Hz has maximum world-bone rotation9.913473°/frame, hand step.032640546 L, foot step.050678700 L and knee step.053375063 L (raw quaternion SLERP and linear position resampling; data included in JSON). Continuity QA uses an explicit **3× retarget margin hypothesis**, covering the retimed lead swing and smaller-body time scaling; these are not source measurements or thresholds chosen from the failing draft.

The source pelvis44.124112° and gross trunk86.678909° selected-key maxima are measured. They are not interchangeable with upper-spine joint rotation; diagnostics distinguish global segment inclination from joint rotation. Physical joint reach uses each body's measured upper/lower lengths and profile limits. Values beyond the two measured heights and the one source performer remain hypotheses until validated.

The fourth station10 cube remains the existing intentionally over-cap rejection case; the three climbable cubes are the completion targets. Actual film measurements, suite results and acceptance limitations are recorded below after each verified milestone; current draft is **not accepted**.


## High reference: HOLD I15

Same authors, performer, upstream revision and CC BY4.0 license as I7. [Pinned original I15 BVH](https://media.githubusercontent.com/media/rai-opensource/hold/f80b04d384d4ec8922c88deada878c88597a3cf9/data/bvh/100_percent_scale/I15.bvh). Derived data and full quaternion/angle conventions: `climb-high-keyposes.json`.

I15 frames676–1140 span **3.870688s**, with the same measured L=.89921m; conservative estimated top envelope **1.3243897m =1.47283694L**. At stable lead-foot placement the hips are about **.458L above the top**, versus .162L in I7: the high recording pulls the body up before bringing the foot onto the lip. Its full-pelvis lead-hip projection peaks **121.3604° at862**, versus115.058° in I7. This is measured high-pose evidence rather than an extrapolated low-box crouch.

| Frame | High normalized t | Measured event/pose |
|---:|---:|---|
|676|0.0000|Approach; both arms down before measured reach onset|
|750|0.1595|Earlier draft start already had arms70–78° raised; retained boundary|
|780|0.2241|Hand reach apex; recorded preparatory bounce is omitted from body channel|
|795|0.2565|Both hands planted, floor load|
|806|0.2802|Trail sole leaves floor|
|808|0.2845|Lead sole leaves floor|
|825|0.3211|Body pull before lead foot reaches top|
|855|0.3858|Lead foot near top; lead-side hand recovery|
|885|0.4504|Lead edge/toe contact stable|
|915|0.5151|Weight transfer|
|975|0.6444|Trail top contact|
|990|0.6767|Lead recenter begins|
|1080|0.8707|Lead recenter ends|
|1140|1.0000|Stand|

The initial750 crop omitted most hand reach. Measured bilateral elevation minima before sustained reaching occur at676/695;676 retains the complete approach, adding74frames=.617308s and giving.992698s to hand plant795. This restores recorded timing rather than compressing walking-to-reach into the old.37539s interval. The performer already has arms about70.5°/77.8° raised at750. The spatial lateral origin remains frame750 for numerical continuity; `referenceOriginFrame` records that distinction. Prelude artifacts: `I15-prelude-temporal-20261109.*` and `I15-prelude-source-vs-FK-20261109.jpg` in task scratch.

Floor departures use sole-minimum height above medianfloor+.01L for10 consecutive source frames after795; this is a contact-estimation hypothesis, not force measurement. Lead-side hand release originally begins around850–855, before the lead sole settles. The high runtime follows that recorded release around855 and retains the opposite planted hand through930. Both hands plant first; at right-foot touchdown the right hand has recovered inward, so the sole is outside its current position. The planted hand layout blends the measured I7/I15 layouts by height. Holding both palms at the low reference's narrow locations until high touchdown was an earlier draft assumption, not a user requirement or source measurement; it caused retarget over-folding and has been removed. Flat contact remains a scenario adaptation; estimated-marker semantics do not prove that the complete shoe lies inside the lip.

Between the two measured h/L values, reference positions, full rotations and measured event clocks/durations blend by height. Per-limb liftoff clocks remain independent. The fast high body clock retains a larger fraction for pull-before-foot than the low clock; absolute capture durations are superseded by the fast schedule above. Outside this measured height interval, height/proportion scaling remains a hypothesis under the physical/joint checks. Actual accepted visual/physical results are still pending.

Source/extraction contact sheets use MP4 timestamps `BVH frame * .008342 s`, quantized to the authors'30fps render. Normalizing by total GIF length is invalid because previews may be truncated to10seconds. Corrected scratch artifacts: `I7-source-vs-extracted-exact-20261109.jpg`, `I15-source-vs-extracted-exact-20261109.jpg`; trajectory plots: `I7-curves.png`, `I15-curves.png`.

## Verification status (O2/O draft, not acceptance)

Focused Unity EditMode: **28/29 pass**. The high free lead hip remains132.179° against the profile120°+3° limit. Both walking-roll regressions, the actual-Fill arm-radius regression, rotation continuity, contact clocks, native/Burst and origin invariance checks pass. Full suites remain pending; the latest full EditMode snapshot was an earlier draft, not final validation.

All nine body/climbable-box combinations complete structurally and retain fourth-box rejection. O nevertheless fails physical acceptance: mannequin leg envelopes clear, but other bodies retain leg/arm collisions; whole-hand skin penetration reaches.448L; hand steps reach.351L; joint turns57.9°; actual hip/ankle angles exceed profiles. These are defects being corrected, not accepted tolerances.

The permanent actual-bone oracle now enforces fixed palm/sole anchors and contact order, whole hand-owned skinned vertices/incident edges on both sides, digit/palm and all six limb-envelope categories, calibrated heel/toe/inner/outer sole landmarks (not rectangle corners), both-leg posed hip/ankle limits, all21 joint rotations and hand/knee/foot/hip continuity through approach and exit. Hip-step QA is3×the larger recorded60Hz pelvis step:3×.053390533=.160171598L (explicit retarget-margin hypothesis). Independent CPU skinning reproduces baked worst-hand vertices to<=.000033L, ruling out a renderer-scale measurement error.

O evidence is in task scratch `film-o-20261109/`: six verified640×48015fps videos, six side/rear all-box contact sheets, six exact-timestamp source comparison sheets, `actual-joint-peaks-20261109.json` and per-body CSVs. Coordinator inspected all six body/view sheets. `metrics-o-cpu-skin-audit-20261109/` contains independent skin checks. `ZZ_ENFORCE=0` films collect all defects and cannot establish acceptance. The next draft corrects the measured premature contact blend, pelvis/torso hinge coupling and compressed entry endpoint warp; new results remain pending.

## Superseded test assumptions

The reference-driven cycle replaces the previous solver's timing/style assertions: the configured first-contact→standing duration and retained follow-through replace the old whole-plan0.5–1.6s limits; minimum hips speed during support transfer is removed because the recording slows there; approach continuity and unintended stopping are measured separately; forced press elbow lockout, mandatory trailing-knee tuck and a fixed sideways-knee cap are removed because they are not the requested/source technique. Supporting-arm checks use actual `PalmPlanted`, since released hands remain pose-driven. Bend-plane angle checks exclude near-straight knees below15° (the pole is ill-defined there), while joint positions, reach and continuity remain checked. Diagnostics use the actual full torso chain and each body's settings. High right-hand release before foot touchdown is allowed, while initial two-hand contact and at least one fixed palm through right touchdown remain mandatory.

These changes do not loosen penetration, contact-anchor, foot/hand displacement, joint rotation or profile hip limits. Actual full-palm material clearance and hand/all-joint continuity must be enforced by the permanent oracle before acceptance; diagnostic logging alone is insufficient.

The O/P draft source interpolator accidentally omitted both palm-position fields, collocating hand anchors and erasing the high released-hand trajectory. Those physical measurements remain valid for the faulty plans; they cannot establish source-layout fidelity. Q corrects interpolation with exact source-anchor endpoint/height/time regressions before further body-retarget conclusions.

## Latest measured milestones — incomplete physical retarget

The corrected first-right ankle mapping passes all three low/mid/high numerical regressions and native parity. Actual top-supported shoe-depth fractions are Watcher .655/.634/.555, mannequin .503/.474/.378 and Zombie .598/.564/.521; cache consistency error is≤4.6e−6L, with positive finite-top patches in all nine cases. This validates the coordinate interpretation, not the resulting motion: current Watcher knee jumps, Zombie support loss/penetration and mannequin free-leg reach remain unacceptable. The latest diagnostic film is scratch `fast-film-roll-20261109-212456/` with24 verified640×480/15fps streams/clips, source comparisons and all metrics.

Native optional shoulder targets now pass29/29 packet/solver/graph checks, including11 new shoulder cases. A tag uses existing byte padding and reuses the mutually exclusive middle-contact payload; the pose remains508bytes with full float precision. Role-based shoulder swing preserves clavicle length, optional-bone fallback and legacy knee contact; its mantle wiring is in progress. Source clavicle motion is material: it displaces the recorded upper-arm origin by roughly .12L. Keeping that origin rigidly attached to the chest omitted part of the captured shoulder pose.

The old `sourcePitch + spineHinge` cap was also a metadata approximation: the hinge pivots at the spine, while the physical trunk line begins at the hips. With captured clavicle motion and measured limb proportions, the required Watcher low/mid/high poses have actual target neck-to-hips pitches54.05°/65.01°/85.41°, all below the unchanged86.6789° limit. This independent analytic feasibility result justifies the next source-driven retarget; it is not collision or continuity acceptance. Source/FK body fitting must select the measured reference leg’s height branch: on Zombie at I7f645 the proportioned hip-to-ankle vector points upward by .10996L, so an unconditional hips-above-ankle guard contradicts the captured joint directions.

The walking regression is verified fixed without changing acceptance limits: targeted roll/slope8/8 pass; actual Terrain ankles are≤45.1° against46°, and the course now fails only the permitted mannequin station5 hips38.5246g against35g. The pose-packet budget is verified508≤512bytes after a lossless flag reorder. Final full suites must still be repeated after mantle geometry and entry are accepted.
