# Handoff: UHPA source contact proportions — physical mantle incomplete

## Session Metadata

- Created: 2026-11-10 05:46:10
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-mantle-ref
- Branch: feature/uhpa-mantle-ref
- Session duration: sustained autonomous implementation, reference measurement and actual Unity verification; continue working.

## Handoff Chain

- Continues from [coherent retarget checkpoint](./2026-11-09-221721-uhpa-coherent-reference-retarget.md). Consult it for earlier proofs/implementation details, not its stale live-job state.
- Supersedes all previous next steps and current-status paragraphs. User's original task and fast-timing requirement remain active.

## Current State Summary

**NOT COMPLETE.** Latest committed core is `b0bcea49`; working tree additionally contains measured I1 rise/cross, floor-socket lateral normalization and source-FK grip width/release-fade code. Current **GLOBAL142 SOURCE FREEZE ACTIVE**: sole Unity owner `fast_pipeline` runs focused054559 PID21086/session7281, then all9 film and entry probe serially. No other runtime/test writes or Unity calls until its explicit cleanup RELEASE. Previous136 focused tests pass; previous all9 actual films fail joint/skin/contact/timing acceptance. User requires about1.0–1.5s FIRST ACTUAL hand contact→standing, hands→RIGHTsole outside current hands→LEFTsole→stand; no constraint/posture search, never ask questions, no push/merge. Do not finalize at this checkpoint.

## Codebase Understanding

## Architecture Overview

- Fixed-size reference source tables I7/I15 plus I1 lower-body mask; source clocks preserve walking, then nonuniform fast phases. Profile Low/HighClimbSeconds1/1.5, rational-quadratic C1 FIRST→HP scalar retime, actual standing landmark correction. Source frames500/676 begin walking, nominal FIRST580/775, stableHP600/795.
- Body/limb directions use measured target segment lengths and role data. Native optional shoulder mode preserves SourceClav shoulder origins, pose508B unchanged. Burst TryPlan, max32 cached poses; no pose candidate search.
- Exact source FK plus hand/floor contacts remain incompletely coupled. Actor absolute ankle trajectories and calibrated full target shoes differ substantially for stylized limbs. Do not mistake passing synthetic tests or source-only geometry for actual native/skin acceptance.

## Critical Files

| File | Purpose | Current state |
|---|---|---|
| Packages/com.uhpa.animation/Runtime/Gait/MantleReference.cs | Source tables, clocks, contact geometry/body retarget | Working142 candidate; frozen |
| Packages/com.uhpa.animation/Runtime/Gait/MantleCycle.cs | State/actual output/capture | New target-hips/grip caches; frozen |
| Packages/com.uhpa.animation/Runtime/Gait/UHPAGaitMotionSource.cs | Native body/limb emission | End shoulder fix committed |
| Packages/com.uhpa.animation/Tests/EditMode/MantleTests.cs | Strict numerical/physical tests | Working142; frozen |
| Packages/com.uhpa.animation/Tests/EditMode/MantleMeasuredBodyFixtures.cs | Exact asymmetric Zombie body fixture | Committed b0bcea49 |
| Assets/UHPAPlayground/Tests/PlayMode/Showcase/MantleReferenceCollisionTests.cs | Actual-bone/skin/contact oracle | Committed; still fails motion |
| docs/uhpa/specs/climb.md | Source/license/extraction/status | Dirty, status needs latest136/142 refresh |
| docs/uhpa/specs/climb-lower-keyposes.json | Derived I1 numeric poses | Dirty: exact sockets +824/855 boundaries added |

## Key Patterns Discovered

- Runtime ownership fast_runtime; tests fast_tests; ALL Unity/films fast_pipeline. Completed agents need followup_task to wake.
- SourceI1 left floor support continues AFTER right placement. Unsupported right-free FK must not own its pelvis. Source-target socket/shoulder width must be distinguished from actor absolute world coordinates.
- Mono standalone pure geometry works outside Unity with scratch-copied Runtime and ONLY five ProfilerMarker initializers disabled in that copied assembly. Production remains untouched. This allows exact body stage proofs quickly.

## Work Completed

## Tasks Finished

- Required pre-retiming WIP FIRST preserved `093bf969`; no raw mocap/Zz/Generated files committed.
- Main core checkpoint `9a4a7375`; derived lower reference/docs `97fc65dd`; full-suite baseline/diagnosis docs `f72be344`; verified support-aware lower climb fix `b0bcea49`.
- Actual Zombie source580 hip hump traced exactly: raw1.070L→right-FREE correspondence1.350L→hand-fit1.318L, thenHP6001.093L. LEFT floor correspondence1.088→1.144L is monotone. Correct source floor ownership fixes actual Zlow hip28.31→10.61g, all9<21g.
- I1 support weights committed: lower leftFLOOR primary until RightOn; source-phase Smooth RightOn→WeightTransfer transfers to RightTOP; leftTOP contributes only LeftOn→RecenterOn; blend by actual lower reference weight. Legacy I7/I15 preserved.
- Exact Zombie fixture contains all23 Body fields and30 fields per4limbs, genuine asymmetric R a/b .323540032/.141514555 vs L .324180573/.139101475. Exact endpoint shoulder tests repaired to actually emit active t=1; all128 passed.
- Floor socket lateral correction working: Source bind ±.095L vs targetZombie hips±.33L. Cache target HipsReference12B; add only ledge-X component of SourceP-rotated target-minus-source socket. Floor Y/Z/toe pivot invariant. Source580 left/right inverse-rootX +.317/−.277→+.0835/−.0435L. All131 passed; actual Zknee worsened .297→.420 despite correct calibration, so no acceptance.
- Measured I1 new rise824/cross855 working: peak right-ankle up velocity1.9982294L/s (plateau822–825), estimated toe front crossing854−.008526→855+.012594L.850 is vertical-clear beforeface; ankle crosses870. Full raw824/855 poses added to20LowerKeys, canonical mappings584.634146/612.987805. LowRise/Cross source events height-blend with I7; cached/fallback/exact source clock agree. All136 passed; actual Zknee .420→.2704 but still fails.
- Full suites on older9a4 snapshot: Edit044054651total648PASS3 new endpoint-replay setup failures (subsequently fixed; focused128+ passes). Play044413303total299PASS4FAIL: two permitted pre-existing Crawl/Terrain plus two unfinished mantle. No other broad failures/crash. Final full suites still required after motion repairs.

## Files Modified

| Area | Changes | Rationale |
|---|---|---|
| Reference/Cycle working delta | floor socketX, I1 events/data, source-FK grip width | Measured source/body-proportion corrections |
| MantleTests working delta | independent source824/855, source clock, socket/yaw, grip/recovery/native cases | Preserve original strict bounds |
| Climb docs/lower JSON | raw derived boundary/socket measurements | Attribution, reproducibility; no raw BVH |

## Decisions Made

| Decision | Rationale |
|---|---|
| I1 low legs +I7 loaded hands/upper | Real low sequential step-up, explicitly not captured initiating hands-first I1 |
| Retain source/support clocks and BodyRoles | Skeleton-agnostic, Burst-compatible, source-driven rather than search |
| Reject twist/plane-only native repairs | Geometry cannot satisfy source wrist cones at many current fixed contacts |
| No physical bound relaxation | User explicitly requires fixes, only known old Crawl/Terrain permitted |

## Pending Work

## Immediate Next Steps

1. Monitor142 via pipeline ONLY; focused then all9 film/entry. Obtain current job state/RELEASE, inspect all6 actual side/rear sheets and exact metrics. New grip width is NOT yet actual validated.
2. Working142 grip algorithm: stableHP target wrist span from neutral SOURCE shoulder offsets +actual upper/lower lengths; preserve recorded grip midpoint, adjust Left/Right symmetrically; cache ReferenceGripWidthDelta float2 (8B). Width held through contact; SourceProgress C1 unload to zero by measured lowR705/L780, highR885/L975. Existing right-foot outside-current-hand rule recomputes lateral foot point. No SourceQ/depth/freeFK/branch patch bundled. Tests142 compile, actual focused pending.
3. Address remaining actual collisions/ankles/knee continuity and high duration after142 evidence. The package still has poor released-hand world goals; source freehand rotations are missing. Do not port rejected whole FK experiments blindly.
4. Root noted potential actual math bug for next precise audit: SourceSwingProgress = blended independently clamped per-clip phase may not be0/1 at ACTUAL blended Off/On. Existing endpoint warps assume0/1. Runtime to prove with current plan height blends .25/.5/.75 and both legs/custom profiles before any correction. Normalizing composite progress between its values atActualOff/On is a possible source-invariant correction, not yet approved/implemented.
5. After physical acceptance, full Edit2 and Play4 assemblies, restore settings/matrix, remove Zz/Generated test artifacts, normal commits with Codex coauthor. No push/merge.

## Blockers/Open Questions

- Actual136 Zlow knee .2704L, ankle138.48°/foot penetration.07775L; Wlow knee.16345/Mlow.16621 exceed.160125. Mlow pre-capture walking legIK .008742L atI7527.88 (beforelegcapture540), independent of flight/footcross.
- Actual136 Wlow entry wrist .03699L/far+.04199; all other preplant wrist goals solve and clear, but actualZhigh head/upperarm entersbox. Released Wlow wristerror.42756L/M.19863, same late right handstep .139L fails.
- Actual contact durations high still W1.667/M1.517/Z1.667; lowerW1.15/M1.033/Z1.2, middleW1.283/M1.1/Z1.4. Geometry illegal before stance; no timer-only compensation accepted as repair.

## Deferred Items

- Full native source wrist/hand rotation: raw hand+forearm quaternion tables exist, no packet change needed for freehand orientation. Physics/body contacts must remain explicit, do not claim orientation fixes geometry.
- Walls branch already merged foundation; never merge it. Shared file edits stayed small.

## Context for Resuming Agent

## Important Context

Scratch root P=/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/mantle-ref. Downloads only P/downloads. Unity path /Applications/Unity/Hub/Editor/6000.5.10f1/Unity.app/Contents/MacOS/Unity. Never operate other healthy-lab/background Unity processes. Pipeline owns settings/matrix restoration and exact job artifact cleanup.

Current agents: fast_runtime production owner; fast_tests tests; fast_pipeline sole Unity; hand_reference_audit completed scratch WIDTH fullrebake (available wake); entry_hand_audit completed actual/source geometry audits (available wake); source_fk_retarget_probe completed REJECTED scratch prototype; fast_reference_measurements completed source measurements; clavicle_job completed hand anatomy/sourceQ proofs. No other source writers permitted during freeze.

Strict bounds: hip120+existing3numeric, ankle40+existing6, hips21g;60Hz knee.16012519L/foot.1520361L/hand.09792164L/joint29.74042°. Pen.005L/contact.01L. Never widen. Old known Terrain EXACTmannequin station5hips38.524555>35; CrawlZombieleftknee floor−.00259005 vs−.00138985.

## Assumptions Made

- Fast phase durations are documented retiming hypotheses informed by measured GASP1.350–1.433s (different action), HOLD I9fast2.0–2.25s simultaneous feet; no exact1s same ordered clip found. Every ungrounded adaptation must stay labelled.
- Source contact markers are estimated: heel/toe origins are NOT shoe outlines, hand EndSites NOT physical fingertips. Full material top contact is actual skin vertices/incidentedges or calibrated palm, earliest starts timer.

## Potential Gotchas

- Actor SourceFoot absolute coordinates scaled byL are not target bone FK. Correct normalizations can expose coupled source/body constraints; don't mask with new search/tolerance.
- Rejected: native axial-twist only worsensZskin .158→.200L; exact source wrist cone cannot fit128/184currentplanted states by ANYelbowplane. No new native mode justified.
- Rejected: Mhigh old hinge closest component +58→−18 atsource816; positive island vanishes. Keeping baked branch only delays jump. Prescribed bothfree hand-root pulse and pulse+branch also fail (island vanishes at813.7). No branch patch.
- Scratch WIDTH fullrebake removes catastrophic M173°/Z162° modelturn, but Mhigh still30.5299°>29.7404 atSource811.3926 leftLowerArm PLANTED; Whigh4interpolated far overreach1.01006. All authored key rings and M/Z rings pass; hips≤19.149g. Current142 is this source-proportion patch being ACTUALLY filmed, not accepted.
- Rejected DROP-IN SourceFK TOP DEPTH only: ΔZ W+.0878/−.0537/−.1409, M+.1279/−.0231/−.0146, Z+.3735/+.1893/+.2927L all forefoot-positive/backedgefine, but fullplanner Zknee.270→.391/ankle159.8. No productiondepth patch. TOP-X outward assumption falsified: Zlow desired ankleX.3810 vscurrent.3966.
- Rejected coherent FK prototype: target freeFK + support-only pelvis +FK-derived leading anchors still overridden by live/cross guards: Zlow knee.3304/ankle162; endpointC0.000270/C1 finite difference39.57L/s (mixed clocks not exact0/1). No port. Native skin/segment-box unverified; don't claim blanket impossibility or full FK proven.
- Full bare SourceActor Body/sole/palm bind fixture absent. Algebraic zero-width self proof exists; do not mislabel synthetic target clone as source actor.
- Large GaitState NUnit by-value copies previously MonoJIT-crashed. Use in/ref helpers, boxed scalar assertions. Pose508B budget preserved; plan caches may grow, pose may not.

## Environment State

## Tools/Services Used

- Unity runner P/tools/run_fast_unity.py: focused, film, entry, full-edit, full-play; pipeline exclusive owner.
- Skills already applied: brainstorming, game-design-theory, unity-editor-ops, unity-scripting, session-handoff. No questions despite skill approval prose; user authorized autonomous scope.
- No .codegraph indexing, no CUA, no push/merge.

## Active Processes

- GLOBAL142 focus054559 PID21086/session7281 at last root notification; pipeline serial film9/entry follow. Ask pipeline latest owned state, do not launch/kill independently. All other scratch research stopped/no processes known.

## Environment Variables

- No task-specific secret/environment changes. Never inspect proxy account/credentials.

## Related Resources

- [Climb spec](../../docs/uhpa/specs/climb.md) and derived tables in docs/uhpa/specs/.
- HOLD source/licence links are canonical in climb.md; CC BY4 revision f80b04d384d4ec8922c88deada878c88597a3cf9, actor L=.89921m, dt=.008342s.
- Latest actual136 P/fast-film-20261110-052832; entry P/fast-entry-probe-20261110-052944. Root inspected all6 sheets. Source comparison uses exact frame×dt→nearest authorMP4, separate I7upper/I1lower masks.
- P/offline-z-stage-20261110: exact stage/root/floor socket and TOP measurements.
- P/offline-hand-width-20261110: typed3Bodyfixtures, copied baseline/width runtimes, exact fullplanner results, README/summary.
- P/offline-top-depth-20261110: rejected depth-only fullrebake.
- P/source-fk-retarget-probe: rejected forward-FK prototype, delta.patch/README/summary.
- P/fast-timing/lower-box-source-20261110: exact I1 sockets, flight824/855 supplementary data/audits.
- P/clavicle-native:184-state wrist cone/skin proofs and source hand/forearm quaternion tables.
