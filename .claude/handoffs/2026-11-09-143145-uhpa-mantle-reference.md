# Handoff: UHPA reference-driven mantle — extraction complete, retarget iteration active

## Session Metadata
- Created: 2026-11-09 14:31:45
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-mantle-ref
- Branch: feature/uhpa-mantle-ref
- Session duration: active long task; checkpoint updated through Q (corrected anchors + complete high approach); physical failures remain; work continuing.

## Handoff Chain
- Continues from: None. New task with explicit user brief; old mantle solver is superseded.
- Supersedes: None.

## Current State Summary
User requests autonomous reference-driven box climb: two palms, right sole outside hands, left sole, stand/walk. No constraint search. Clean initial HEAD b91b11c9; all changes uncommitted. Real sources selected/extracted: HOLD I7 and I15, CC BY4.0, mirrored. Iterations through N compile/measure all three rigs. Source full pelvis/aggregate spine/chest rotations are now implemented; physical/visual acceptance still FAILS and fixes are underway. Do not report completion from host route progress.

## Codebase Understanding
## Architecture Overview
MantleCycle.TryPlan delegates to new MantleReference table retarget. Plan must remain blittable/Burst-compatible through UHPATraversalPlanner. Gait capture/reseed/inertia retained. New motion source fields carry recorded knee hints. Actual final IK bones, not targets alone, define acceptance.
## Critical Files
| File | Purpose | Relevance |
|---|---|---|
| Packages/com.uhpa.animation/Runtime/Gait/MantleReference.cs | Measured keys and retarget | Active implementation |
| Packages/com.uhpa.animation/Runtime/Gait/MantleCycle.cs | Plan/state and runtime integration | Active implementation |
| Packages/com.uhpa.animation/Runtime/Gait/UHPAGaitMotionSource.cs | Reference knee poles into IK | Active implementation |
| docs/uhpa/specs/climb.md | Attribution/extraction/adaptation/status | Canonical spec draft |
| docs/uhpa/specs/climb-keyposes.json | Derived10 key positions/angles | Canonical numbers |
| Assets/UHPAPlayground/Tests/PlayMode/Showcase/MantleReferenceCollisionTests.cs | Actual-body oracle all3 rigs | New unrun acceptance test |
## Key Patterns Discovered
Station10 is internal9. Three climbable rises plus fourth intentional TooHigh case. Normal lanes Watcher/mannequin/slowWatcher; temporary test swaps third lane fixture index1 to zombie. Unity batch here; leave healthy-lab editor untouched. Clone Library from foundation was performed.

## Work Completed
## Tasks Finished
- Source search + independent license verification; HOLD I7 original pinned f80b04d384d4ec8922c88deada878c88597a3cf9. Source GIF is rendered mocap, not camera footage.
- BVH parser/FK,10 key poses, source sheets/curves and numeric JSON. L=.89921m; source frames540–960, dt=.008342s, duration3.50364s; estimated envelope h/L1.04247.
- Pre-change UHPA EditMode526/526 pass.
- Runtime draft compiled; first full film produced. Physical acceptance failed.
## Files Modified
Runtime3 files above; existing MantleTests and MantleShowcaseTests; new collision test; spec/data; docs/game-design/README index and historical mantle note link. No shared scene edits intended.
## Decisions Made
| Decision | Options Considered | Rationale |
|---|---|---|
| Mirror I7 | Other CMU/HOLD clips | Best outside-foot hands-led ascent |
| Adapt edge/toe to full flat sole | Reproduce toe contact | User explicitly requests sole-down |
| Compact32-capacity1540-byte table (actual max28 keys) | FixedList4096 | Large nested state crashed Mono memcpy inline cap |
| Preserve intentional cap rejection | Climb fourth cube | Existing availability limit remains outside task |

## Pending Work
## Immediate Next Steps
1. reference_runtime owns P: preserve RAW source pelvis, apply extra shoulder-reach hinge only to spine/chest at SpineReference; high lead contact blend begins measured near-top855, NOT body-pull825; full-sole forward depth correction delayed smoothly until existing80% crossing; carry SAME measured floor launch retime ΔXZ*(1−Smooth(u)) through swing. All explicitly authorized, no root search/full-delta warp. Quantified O counterfactuals below.
2. mantle_tests owns UHPAGaitMotionSource.cs entry correction. O two-stage sourceapex→contact attraction caused new fast sweep: .46→.72 blend in one frame yields74.8° arc and.165L Watcher wrist jump; Zombie93.8°/.351L. Authorized source-wave endpoint warp distributed through WHOLE approach with direction/radius representation, preserving captured start/real contact and avoiding prior minspan collapse. Quantify before edit; coordinate exact shoulder with runtime P. Also investigate current-rotation wrist/palm offset coherence (preplant rotation still walking→palmdown, but old wrist assumes full palmdown).
3. pipeline_discovery owns ALL Unity and permanent oracle/scratch films. No live jobs at update (O78394, audit98830, CPUaudit80416 all exited). Source edit window released. Wait BOTH P owners stable, then focused29 and new full >=15fps side/rear film. Never start competing jobs. CPU hand geometry validated.
4. verify_sources owns verified GaitCycle rollfix+2 regressions; no further edits unless full gait suites show a real regression. Both tests actualUnity PASS.
5. Physical acceptance still FAILS. Iterate confirmed source mappings, then strict permanent collision test, full UHPA Edit/Play suites, final matched sheets/self-inspection/docs/handoff and commit (Codex coauthor), no push/merge.
## Blockers/Open Questions
- O2 focused29=28pass1fail: PullPress free lead hip132.179°>123 at t.2683, sourceI7f631.2/I15f857.4. New roll2 + actualFill entryradius + all clocks/native/rotation cases PASS. Old unit hip oracle verified consistent with actual job fullpelvis/pole; no stale scalar/double-rotation bug found.
- O structural all9 complete and cap reject/reset0; physical FAILS. Mlegs all0, Wlowleg.0542L, Zlegs.1138/.0507/.0896L. Higharms W.0502/M.1026/Z~.106L. HandSKIN maxW.0908/M.217/Z.448L. HighhandstepsW.165/M.190/Z.351L; jointturn34.3/56.3/57.9°. ActualhipsW174.3/M125.1/Z109.6; actualanklesW51.3/M57.1/Z172.6.
- Permanent oracle holes FOUND+FIXED: now actually asserts handstep/jointturn and hipstep3*maxsource=.160171598L; bothhandowned skin vertices+all incidentedges finitebox depth; actualbothleg hip/ankle profiles. Existing tolerances unchanged. Old diagnostic successes were never acceptance.
- Hand CPU skinning independently matches BakeMesh(true).TransformPoint <=3.3e−5L; worstZedge517→518 .448024L hand-dominant, no torso escape/scale error. Most handskin failures PREPLANT while rotation not palmdown. Existing PalmDepth IS skin-calibrated; avoid blindcalibration/raisedfakeproxy. Plantedhand mismatch vs calibration not confirmed.
- Full Edit latestG534=531pass3mantlefail; full Play NOT RUN. Do not stop before required suites. Existing approved exceptions only named Crawl/Terrain tests from user.
## Deferred Items
None authorized to omit; full suites and final clean commit remain required.

## Context for Resuming Agent
## Important Context
Scratch root: /private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/mantle-ref. Downloads only downloads/. Python venv dependencies ready. Scripts bvh.py/extract.py/compare.py/source_sheet.py plus pelvis_rotation.py/full_hip_angles.py/torso_rotation.py/aggregate_torso_rotation.py. IMPORTANT old extract.py alone overwrites scratch derived JSON without newer quaternion fields; preserve canonical JSON. Full measured pelvis quats and aggregate spine/chest global bind-relative quats now in canonical JSON. Latest full films iteration-l-film-20261109 (stale vs N; O next); summary.txt contains failures; per-body side/rear-reference-vs-uhpa.jpg compare source and all three box heights. Main compare.py also generates allbody comparison-cube1..3-side/rear.jpg when invoked. Temporary Zz film script lives scratch/tools; never commit temporary Zz or Generated assets. User forbids questions, push, merge. Keep current explicit worktree/branch.
## Assumptions Made
Numerical retarget extrapolations outside two source heights are labeled hypotheses. Source props/sole markers estimated by dataset authors. Existing tolerance hypotheses .005L penetration/.01L contacts retained.
## Potential Gotchas
GaitState stores plan twice; original4096 table inflated15392B and Mono crashed in by-value VaultFlightClears JIT. Current compact Plan1924B, GaitState10408B passed film; tiny GaitVault VaultFlightClears now takes in state (dead per-copy Seconds mutation removed), avoids nested by-value Mono outarg_vt crash. Full dense source max hip projection139.286deg at frame637 exceeds tenkey peak136.253; old scalar reconstruction is superseded; current profile hip120+3 remains. Do not label diagnostic ZZ_ENFORCE=0 test success physical acceptance.

## Environment State
## Tools/Services Used
Unity6000.5.10f1 batch executable at user path. No MCP writes to other checkout. Test XML/log files in scratch/runs. Restore ProjectSettings/ProjectSettings.asset and output/uhpa/latest-matrix.txt after runs, preserve source changes.
## Active Processes
No live Unity jobs at update. O78394/audit98830/CPUaudit80416 exited; source edit window released. reference_runtime owns P MantleReference/MantleCycle/related helpers, mantle_tests owns MotionSource entry plus testfiles, pipeline_discovery owns ALL next Unity runs/oracle/films. verify_sources rollfix verified/frozen; reference_research source-foot and handarchitecture diagnostics completed. /root docs/visualreview/coordinator. Verify live jobs before resuming and keep one owner.
## Environment Variables
ZZ_OUT, ZZ_FILM, ZZ_ENFORCE used only by scratch film harness.

## Related Resources
- https://github.com/rai-opensource/hold
- https://github.com/rai-opensource/hold/blob/main/LICENSE
- docs/uhpa/specs/climb.md

## Verified changes through H
- Compact table state size9368B passed Mono/Burst; no further plan growth. Source static quaternion tables avoid extra state memory.
- Shared exact recorded torso helper matches actual rig shoulders to1.7e-5L. Destination Spine→Chest uses aggregate SourceSpine→Spine3 direction preserving Spine2 twist; chest uses SourceSpine3 global delta. Source frame0 bind-relative quaternion convention embedded in JSON.
- Plan palms now source asymmetric lateral (+.06585/−.30136 L), source depth(+.03453/−.03075 clamped to+.005 L on real top), not old symmetric ±.13H. Query top-hand ray layout updated consistently by runtime worker if needed; inspect actual current code.
- Whole calibrated neutral-sole envelope raises StandDepth consistently in query and plan. This fixed Zombie heel hanging behind edge (ankle reached target yet sole error.082 L). Root origin correction already fixed .926m Zombie collapse.
- Whole hip forward warp from lead contact adaptation was tried G and reverted H after it worsened collisions. Do not restore that isolated axis warp.
- New actual-time metrics in MantleTests ready next run. Supporting-hand checks gate PalmPlanted, not poseweight: released source hands remain fully driven through recovery; explicit missing-scheduled-contact assertion prevents hiding early release.
- Floor toe-off raw samples saved I7-floor-toeoff.json: original lead570≈15.0784deg, trail615≈16.243deg. Main warned retimed LeadOff570→600 keeps stale launch pose unless horizontal hip travel is accounted. Do not change floor behavior without measured failure times.

## Source and measurement corrections through N
- Added high I15 frames750–1140, h/L1.472836939,3.25338s; I7 frames540–960 h/L1.042471674,3.50364s. Both dt.008342, L.89921. Canonical high table docs/uhpa/specs/climb-high-keyposes.json. Full actual source event clocks/duration blend by height; independent foot lift clocks.
- Do NOT normalize GIFindex by rawframecount. Official preview script truncates to10sec; exact source MP4 at rawframe*.008342 nearest30fps is correct. Main created+visuallychecked I7/I15-source-vs-extracted-exact-20261109.jpg. Pipeline has source-mp4-comparison-matches.csv and six body-{side,rear}-source-mp4-exact-comparison.jpg on L; rebuild O/final.
- Reference-only LowerBaseFollowWeight fixes lower-bone bind-frame twist (default0 preserves other motion, regression pass). Plan hips applied full pelvis/spine/chest helper; entry helper must use ACTUAL blendedtorso (O fix).
- Existing test assertion changes documented by mantle_tests: measured dual-source duration replaces olddurationbounds; remove minhips speed, forcedpresslockout, trailtuck, static knee sideways cap; use PalmPlanted vs poseweight; nearstraight<15° kneeplane metric excluded; actualfulltorso/perbody settings. No physical/contact/continuity threshold relaxation.

## Latest O2/O evidence and source-mapping corrections
- Actual O all6 body side/rear sheets visually inspected by root; severe Watcher folded hip/Zombie free-foot fold real; Zombie head also intersects NEXTcube during high transfer/leftclear. Keepheadclearance backlog after pelvis/entry fixes; do not silently accept obvious visual clipping.
- Runtime counterfactual scripts hip_hinge_counterfactual.py/free_contact_counterfactual.py reproduce actualWatcher knee to3.52e−6L. Whole-pelvis extraXhinge38.67° causes174.264→130.323° hip; high sourcecontact blend starts825 and is.864 atf857 despitefootnotnear-top until855; using855 gives.0264, restores radius.3911 vs.2683 and hip170.74→132.97 (rawpelvis126.27). P fixes quantified causes.
- Entry velocity diagnostic entry_velocity_diagnostic.py reconstructs wrist <=3.3e−5L; source dirs vary only2.51° and shoulder.011L while short15source-frame apex→plant warp creates74.8–93.8° fast correction. No antipodal branchcut.
- Source foot rotations scratch-only foot-rotations-20261109.py/json: bothclips10keys+boundaries, same M/sourceframe0/mirroredlabels. Neutral-up ankle max~51° includes frame0 shin9–17°; bind-shin-subtracted true source maximaI7right41.675/I15right39.075. Do NOT loosen target40° profile from wrong51° baseline. Canonical JSON unchanged by this extraction.
- O artifacts film-o-20261109: six body{0,1,2}-{side,rear}-15fps.mp4 (640x480 verified15fps); all-boxes-contactsheet + source-mp4-exact-comparison sheets12; actual-joint-peaks-20261109.json; CPU evidence metrics-o-cpu-skin-audit-20261109/bodyN-skin-audit.txt. Scratch tools/film-harness-notes.md current pipeline checkpoint. Source comparisons exact timestamp BVHframe*.008342 at nearest30fps.

## Latest authoritative checkpoint Q — overrides older pending steps
- CRITICAL BUG fixed: SourceKey.Interpolate omitted RightPalm/LeftPalm. O/P claimed source layouts but actually BOTH anchors0 and high recovery0. All19fields now assigned; four exact endpoint/midheight/midtime/recovery regressions pass. Old O/P numerical incompatibilities apply to BAD plans, not actual source anchors; do not base new design on them.
- High canonical source NOW676–1140,3.870688s,10mainkeys first676,10boundaries including750. Spatialorigin remains750. Independentroot validation alloldspatial/quats/angles1e−9 unchanged. Runtime hightimes(frame−676)/464, explicit raw780 body skip (nowboundaryindex1),750 retainedbody. SourceApose approach750 alreadyarms70–78°; restored74frames=.617308s sourcewalkingreach. New60HzmaxhandR.0548805644,L.0523339225. Permanent QA thresholds unchanged.
- Q focused33=32pass1fail PullPresship131.159>123; four new exactsource regressions/native/Burst/newtiming PASS. Q film completed diagnosticNOTacceptance; source released/noUnity atlastmessage, but runtimeREQUESTEDpipeline short unchanged-Q telemetry probe next (verifyjobbeforeactions).
- Q all9 complete+cap, all order/anchoredsupport/outside pass. Wleglow.0431L, Mlegsall0,Zlegs0/.0363/.1368L. ForearmsWhigh.077,Mmid/high.065/.114,Z.009/.032/.197. ActualhipsW139/139/152,M99/113/120,Z96/99/102; anklesW56.9/M63.3/Z171.6. Mhighfreelegoverreach1.124/1.191 nearfloorliftofft.279/.283. W highBIGbodyHIPjump.2564L/HAND.2566L/57.65° att.552 justafterlastpalmrelease930=.5474; runtimequantifyingrawkeycurvevsperframeFitContactHeight toconfirmhardconstraintgatingcausespop. DO NOTchangeuntilmeasuredprobe.
- Q directhand audit: W/M PLANTEDskin+proxy<=~4.5e−6L actualpalmdown dot>=.999999. Zombie PLANTEDSKIN left.147/.173/.197L,right.151/.156/.150L whileproxy<=5.8e−6 andactualpalmdown>=.9999996. ThusZactualskin/calibration/deformationissue real, notorientation/proxy/scalebug. FreehandworstW.177,M.226,Z.540L. New676entryslowsbutdoesnotyetclearallfreehands.
- Correct ACTUAL highh/L W1.514955,M1.535162,Z1.735419 (rootearlier2.37inferenceWRONG). Initialbothplant actualshoulder−wrist highW+.012/+.007,M−.176/−.177,Z+.232/.224L. Positive-abovewristbranch thusinvalidatleastM; rawpreRetargetbranchnotyetmeasured. No rootwarp/branch changes applied.
- Sourceyaw measuredsoleheel→toe: I7lead8–12°,I15early85564.57° then885–91523–26°. DoesNOTresolveWplantrootdelta (heelclearanceworsens+.0079L) so notacceptedfix; footrotationdata remainsavailableforsourceanklesifneeded.
- Latestowners: reference_runtime ownsruntime/read-onlypopcounterfactual; mantle_tests ownsMotionSource/testfiles currentlystable; pipeline_discovery ALLUnity/currentprobe+Qartifacts; contact_retarget_audit newfreshreadonlymathworker (Pcounterfacts invalidsource-anchorclaim, warned); reference_research scratch676source/artifactscompleted; verify_sources verifiedrollfix. Noonepushing/merging/committingyet.
- Q artifacts film-q-20261109, hand-audit-summary-20261109.json; updatedsource I15-source-vs-extracted-prelude676-20261109.jpg +I15-curves-prelude676-20261109.png/.csv, rootvisuallyinspectedsourcefirst676armsdown+all10matched. No rawmocapcommits. FullEdit/Play FINAL STILLNOTRUN; allphysicalacceptance/finalsuites/cleancommit remainmandatory.
