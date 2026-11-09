# Reference-driven box climb

Status: implementation and visual validation in progress. Supersedes the left-lead, one-palm/press/knee-first mantle pose design; query height classes remain availability categories.

## Accepted motion and source

Both palms reach the real top edge, the **right sole** lands outside the current right-hand position, then the left sole lands, followed by standing and walking out. At least one palm supports the body until the right sole lands. The high reference releases/repositions the right hand before that touchdown; both palms are not required to remain planted throughout. No knee support. The UE5 sample is quality guidance only.

Primary reference: **HOLD I7, original 100% scale**, RAI Institute and Boston Dynamics, *HOLD: Humanoid Omniskill Loco-manipulation Dataset* (2026); performer Jonathan Foster. The dataset is real Vicon optical human mocap. We mirror left/right, shorten the approach, delay lead swing until the hands plant, flatten the lead edge/toe contact onto the whole sole, and retarget measured positions to body dimensions and box geometry. These are adaptations, not claims that the recording exactly matches the requested motion.

- [Repository/attribution](https://github.com/rai-opensource/hold)
- [Pinned original I7 BVH](https://media.githubusercontent.com/media/rai-opensource/hold/f80b04d384d4ec8922c88deada878c88597a3cf9/data/bvh/100_percent_scale/I7.bvh)
- [Pinned license](https://github.com/rai-opensource/hold/blob/f80b04d384d4ec8922c88deada878c88597a3cf9/LICENSE): **Creative Commons Attribution 4.0 International**; redistribution/adaptation permitted with attribution, license notice and modification disclosure. [License terms](https://creativecommons.org/licenses/by/4.0/).
- [Processing/coordinate documentation](https://github.com/rai-opensource/hold/blob/f80b04d384d4ec8922c88deada878c88597a3cf9/docs/process.md): sole contacts are estimated, prop dimensions inferred from captured transforms; these are measurement limitations.
- [Authors' previews](https://github.com/rai-opensource/hold/blob/f80b04d384d4ec8922c88deada878c88597a3cf9/docs/preview.md): rendered skeletons and props, **not RGB camera footage**.

Only derived normalized numerical poses are committed; source BVHs remain in task scratch/downloads. I9, I11, I13, I15 were screened. I9 has a near-simultaneous feet-up technique; I13 uses knee support on the high box and is rejected. A later exact joint/prop reconstruction corrected the initial visual classification of I15: it is sole-first (the low knee is still in front of the face, then rises above the top before the foot contacts), with earlier body pull and a lead-side hand that releases/moves inward before sole contact. I15 supplies the measured high-reference body curve and timing; it is not treated as an exact held-two-hands/full-sole match. CMU was also searched, but its indexed stepstool/playground clips were less directly matched than I7.

Silhouette/technique supplements (viewing links, no video redistribution): [London Parkour: Two Foot Crane](https://londonparkour.com/tutorials/how-to-climbup-two-foot-crane/) and [Stepping Up](https://londonparkour.com/tutorials/how-to-climbup-stepping-up/). These show foot-to-side and weight transfer; their different wall starts are not the requested entry.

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

Observed events are inferred from stable wrist/sole trajectories, not force plates. Both wrists stabilize near frame585–600 (t≈0.107–0.143); source lead lift begins around570 (t≈0.071), edge/toe contact around645 (t=0.250), lead-side hand release around660 (t≈0.286), opposite hand release around750 (t=0.500), trail top contact around825 (t≈0.679), lead recenter around870–900 (t≈0.786–0.857), upright by960. Frame570 is also retained as an exact contact-boundary sample: its measured forward/up hand apex is important because interpolation directly from540 to600 passes too close to the shoulder. The runtime keeps ten main artistic poses plus this measured boundary and necessary contact knots. The raw record overlaps reach and lead lift; the adapted cycle explicitly puts hand plant before lead lift. Trail liftoff may overlap lead swing; **touchdown** order is right then left. The source briefly holds a crouched top-out; removing that hold would erase its weight transfer.

## Retarget and verification

The runtime retargets the same measured keys once per query into a compact blittable table. Monotone cubic Hermite curves interpolate pelvis and foot positions; measured knee/elbow bend planes are transported from recorded reach to actual reach before existing two-bone IK. Contact state is separate from source-pose drive: releasing a palm does not immediately blend that hand into walking through the box. Existing entry capture and exit inertialization remain.

Body geometry is measured through UHPA limb data and anatomy roles; runtime has no bone-name lookup. Neutral hip height is measured above the calibrated sole plane, not above the imported skeleton origin. Static source wrist trajectories drive reaching/recovery; planted targets stay on the real top. Fingers face into the box using calibrated palm/thumb axes. The complete calibrated sole is placed inside the real edge, with the right sole outside the right hand. Walking feet prepare at floor launch anchors before the source swing.

Entry arm retarget uses the actual blended pelvis/spine/chest shoulder chain. Captured and source reaches blend direction and radius through the measured hand apex, then converge on the fixed surface contact. A Cartesian wrist offset could pass inside the limb's minimum reachable radius even though both endpoint poses were valid; the mannequin draft demonstrated that failure. The reference's raw high780 hand/elbow channel is retained coherently even though its body bounce is omitted.

Exit testing exposed an existing walking-roll defect on the zombie's long-thigh/short-shin/long-toe proportions: raising the heel increased ankle dorsiflexion, and an uncapped feed-forward correction amplified it into a35.2° frame. Walking now retains a valid phase/flat support before applying the heel correction, and the entire correction obeys the existing slew/catch-up rate. This preserves mantle-to-walk continuity without changing the mocap poses or widening acceptance bounds. Focused regressions use the measured asymmetric limb/foot dimensions and test ankle limits, reach, sole clearance and angular rate together.

The following are explicit **retarget hypotheses**, not mocap measurements:

| Adaptation | Value/rule | Grounding and limitation |
|---|---|---|
| Duration/body scale | `lerp(3.50364, 3.870688, heightBlend) * sqrt(L / .89921)` seconds | Both durations are measured; dynamic-similarity body scaling is a hypothesis. |
| Contact/numerical guard | .005 L | Existing v4 collision-envelope tolerance, reused as a geometric guard. |
| Flat-sole edge lift | .05 L, including a .10 L swing contribution | Source estimated heel lies roughly .05 m below the lip during toe/edge contact; added whole-sole clearance is an adaptation. |
| Whole-sole crossing | 80% of swing | Adapted waypoint timing; source forefoot and heel cross separately. |
| Lower-box height delta | Blend from low-reference weight transfer705 to trail touchdown825, mapped through the blended event clock | Preserves floor support; extrapolation outside the two measured heights. |
| Higher-box height delta | Blend from the interpolated trail liftoff to lead touchdown | Extra rise after floor push; extrapolation outside the two measured heights. |
| Hand pose → walking | Fade over855–960 | Recovery adaptation, separate from measured contact releases660/750. |
| Preparation step arc | .106573371 L applied to either foot | Height measured for the source trailing sole at540; applying it to both preparations is a hypothesis. |
| Motion/collision acceptance | .005 L penetration, .01 L contact; existing continuity limits | Numerical QA hypotheses inherited from the earlier oracle, not scientific anatomical limits. |

Additional retarget assumptions are explicit: the measured floor anchors translate with the delayed low-reference hip position; preparation uses staggered halves of the hand-reach interval; source I7 toe-off angles15.0784°/16.243° are reused for high preparation. Captured hand offsets fade horizontally by hand plant and vertically by the measured hand apex (570/780); the fade shape is an adaptation. I15's preparatory body bounce is omitted while its hand apex remains. Pole transport follows the shortest arc, and the reference-only lower-bone-frame follow weight is1; these preserve source bend orientation without claiming a measured new style parameter.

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

Floor departures use sole-minimum height above medianfloor+.01L for10 consecutive source frames after795; this is a contact-estimation hypothesis, not force measurement. Lead-side hand release originally begins around850–855, before the lead sole settles. The high runtime follows that recorded release around855 and retains the opposite planted hand through930. Both hands plant first; at right-foot touchdown the right hand has recovered inward, so the sole is outside its current position. The planted hand layout blends the measured I7/I15 layouts by height. Holding both palms at the low reference's narrow locations until high touchdown was an earlier draft assumption, not a user requirement or source measurement; it caused retarget over-folding and has been removed. Whole-sole flattening remains necessary because the source heel lies outside the lip.

Between the two measured h/L values, reference positions, full rotations and measured event clocks/durations blend by height. Per-limb liftoff clocks remain independent. The high body clock preserves its longer pull-before-foot interval; it is not compressed into the old low-box phase duration. Outside this measured height interval, height/proportion scaling remains a hypothesis under the physical/joint checks. Actual accepted visual/physical results are still pending.

Source/extraction contact sheets use MP4 timestamps `BVH frame * .008342 s`, quantized to the authors'30fps render. Normalizing by total GIF length is invalid because previews may be truncated to10seconds. Corrected scratch artifacts: `I7-source-vs-extracted-exact-20261109.jpg`, `I15-source-vs-extracted-exact-20261109.jpg`; trajectory plots: `I7-curves.png`, `I15-curves.png`.

## Verification status (O2/O draft, not acceptance)

Focused Unity EditMode: **28/29 pass**. The high free lead hip remains132.179° against the profile120°+3° limit. Both walking-roll regressions, the actual-Fill arm-radius regression, rotation continuity, contact clocks, native/Burst and origin invariance checks pass. Full suites remain pending; the latest full EditMode snapshot was an earlier draft, not final validation.

All nine body/climbable-box combinations complete structurally and retain fourth-box rejection. O nevertheless fails physical acceptance: mannequin leg envelopes clear, but other bodies retain leg/arm collisions; whole-hand skin penetration reaches.448L; hand steps reach.351L; joint turns57.9°; actual hip/ankle angles exceed profiles. These are defects being corrected, not accepted tolerances.

The permanent actual-bone oracle now enforces fixed palm/sole anchors and contact order, whole hand-owned skinned vertices/incident edges on both sides, digit/palm and all six limb-envelope categories, calibrated four-corner sole contacts, both-leg posed hip/ankle limits, all21 joint rotations and hand/knee/foot/hip continuity through approach and exit. Hip-step QA is3×the larger recorded60Hz pelvis step:3×.053390533=.160171598L (explicit retarget-margin hypothesis). Independent CPU skinning reproduces baked worst-hand vertices to<=.000033L, ruling out a renderer-scale measurement error.

O evidence is in task scratch `film-o-20261109/`: six verified640×48015fps videos, six side/rear all-box contact sheets, six exact-timestamp source comparison sheets, `actual-joint-peaks-20261109.json` and per-body CSVs. Coordinator inspected all six body/view sheets. `metrics-o-cpu-skin-audit-20261109/` contains independent skin checks. `ZZ_ENFORCE=0` films collect all defects and cannot establish acceptance. The next draft corrects the measured premature contact blend, pelvis/torso hinge coupling and compressed entry endpoint warp; new results remain pending.

## Superseded test assumptions

The reference-driven cycle replaces the previous solver's timing/style assertions: measured dual-reference duration replaces height-monotone0.5–1.6s limits; minimum hips speed is removed because recorded weight transfer slows; forced press elbow lockout, mandatory trailing-knee tuck and a fixed sideways-knee cap are removed because they are not the requested/source technique. Supporting-arm checks use actual `PalmPlanted`, since released hands remain pose-driven. Bend-plane angle checks exclude near-straight knees below15° (the pole is ill-defined there), while joint positions, reach and continuity remain checked. Diagnostics use the actual full torso chain and each body's settings. High right-hand release before foot touchdown is allowed, while initial two-hand contact and at least one fixed palm through right touchdown remain mandatory.

These changes do not loosen penetration, contact-anchor, foot/hand displacement, joint rotation or profile hip limits. Actual full-palm material clearance and hand/all-joint continuity must be enforced by the permanent oracle before acceptance; diagnostic logging alone is insufficient.

The O/P draft source interpolator accidentally omitted both palm-position fields, collocating hand anchors and erasing the high released-hand trajectory. Those physical measurements remain valid for the faulty plans; they cannot establish source-layout fidelity. Q corrects interpolation with exact source-anchor endpoint/height/time regressions before further body-retarget conclusions.
