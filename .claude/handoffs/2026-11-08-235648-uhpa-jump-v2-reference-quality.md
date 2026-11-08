# Handoff: UHPA jump reference quality continuation

## Session Metadata
- Created: 2026-11-08 23:56 local; finalized 2026-11-09 00:17 after full validation.
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-jump-v2
- Branch: feature/uhpa-jump-v2
- Research commit: 2e2cd3f2. Final runtime, tests, results and this handoff are included in the accompanying implementation commit. No push.

## Handoff Chain
- Continues from: [research-blocked handoff](./2026-11-08-231005-uhpa-jump-v2-research-blocked.md).
- Supersedes that handoff's environment blockers: Unity, downloads and Git now work.

## Current State Summary
Research, implementation, final films and full validation are complete. All 424 UHPA EditMode tests pass after the final runtime change. Final full PlayMode passed 297/299 with exactly the two user-permitted known failures and no new failures. The user requested local commits without push; no approval question or external publication is needed.

## Important Context
- Keep the accepted 0.12s controller delay and .45L/.5L showcase heights. Human preparation is longer; report the compromise honestly.
- Only jump files plus small additive shared edits. Do not touch mantle/vault branches or the user's other Unity editor.
- Scratch root is `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/jump-v2/`. No downloaded media, frames, film tools or generated assets may be committed.
- Film tool lives in scratch; copy into Assets/UHPAPlayground/Tests/PlayMode/Showcase only for filtered films, then remove script and meta before full suites. Keep a real `yield return null` after every director tick.
- Restore ProjectSettings/ProjectSettings.asset and output/uhpa/latest-matrix.txt after every Unity run. Generated test assets/output were preserved under scratch/validation-generated-pre-final-v3 and validation-generated-final-v3, each with manifest.txt. They are excluded from the commit.

## Work Completed
- Found and inspected complete MoCap Online standing reference and official Epic GASP running reference, with measured frame times, source URLs, and independently verified biomechanics. Canonical findings are in docs/uhpa/specs/jump.md.
- Preserved the incoming Land-vs-apex fix and broadened it into a continuous phase layer.
- Compression target reverses before launch, using source-derived standing/running phase ratios.
- Feet retain launch velocity, a .98 reach reserve, stronger rig-relative tuck/split, smooth precontact extension, forefoot/heel roll and bounded ankle range.
- Running arms are contralateral; standing arms sweep down after propulsion; spring angle/velocity and recovery blending remove phase snaps.
- Landing absorption temporarily owns pelvis height instead of adding a second full compression to running stance.
- Unknown ETA, cancelled requests, instant takeoff, uneven foot surfaces, support translation/rotation and root-yaw anchoring have passing regression cases.
- Final flight trunk follows the tuck envelope, gated to upward-launched jumps so walk-off detection cannot snap into an apex pose. A regression covers first-Air lean continuity. Read-only reviewer found this corner case; it is fixed. The spec distinguishes evidence from artistic choices.

## Critical Files
- Packages/com.uhpa.animation/Runtime/Gait/GaitJump.cs — phase layer and geometric constraints.
- Packages/com.uhpa.animation/Runtime/Gait/GaitCycle.cs — one final-output foot-velocity capture call.
- Packages/com.uhpa.animation/Runtime/Gait/UHPAGaitMotionSource.cs — jump hinge knee path.
- Packages/com.uhpa.animation/Runtime/Gait/UHPAGaitSettings.cs — defaults/validation.
- Packages/com.uhpa.animation/Runtime/Gait/UHPAGaitProfile.cs — showcase profile initializers.
- Packages/com.uhpa.animation/Tests/EditMode/JumpGaitTests.cs — 23 cases, including 30/60/120Hz behavior.
- docs/uhpa/specs/jump.md — research, design and verification record.

## Validation and Artifacts
- `edit-final-v3.xml`: 424/424 passed; full UHPA EditMode after all runtime changes, including all 23 JumpGaitTests.
- `play-final-v3.xml`: 297/299 passed; full UHPA PlayMode, 453.25s. Exactly the known zombie crawl knee and station-5 mannequin hips failures (38.52456g against 35g). All 30 damage-matrix scenarios passed.
- `final-film-v3/`: final 20fps side/rear PNGs and contact sheets; 60Hz metrics, actual-bone ankle/hip/sole checks. Both phase boards and full 20fps standing/running side/rear sequences inspected next to reference frames. `film-v3.xml` passed.
- Before (a7f54ef5) → current Watcher at60Hz: standing feet42.0→35.8g, hips14.9→10.2g; running feet92.3→17.3g, hips23.1→19.2g. These are kinematic finite differences, not force measurements.
- Actual rendered ankle max40.02°, hip flexion max101.10°, sole penetration below0.000002L; zero resets. Absorption peaks around0.196s, depths .245L/.250L.
- `baseline-clean/`, `candidate-01` through `candidate-04` preserve iteration evidence.
- `reference-findings-20261109.md` is the verbose research worker report. Folder date suffixes are artifact names, not proof of analysis date.

## Decisions Made
Preserve input responsiveness; use reference-supported sequencing and conservative proportion estimates rather than importing mocap. Fix position and velocity continuity at launch, not just longer blend durations. Apply anatomical ankle correction about the ankle in flight and about the toe only while supported. Keep the source-informed sole pitch distinct from anatomical plantarflexion.

## Immediate Next Steps
No implementation or validation remains for this pass. Inspect the final comparison sheets when reviewing the result. Do not push or merge without a separate request. A further move toward mocap parity would require a separate design decision about the accepted 0.12s preparation/host trajectory and running landing style; those changes are not approved here.

## Blockers and Limitations
No infrastructure blocker. Only the two user-listed crawl knee and mannequin terrain hips failures remain. Reference-quality parity is not claimed: the compressed standing preparation differs materially from the .68s standing reference, flight is shorter with the unchanged host trajectory, and the running landing remains more crouched than Epic. See the canonical spec for measured differences and limitations.

## Environment State
- Unity6000.5.10f1 CLI, graphics enabled for PlayMode.
- All task-owned Unity CLI sessions completed, including final PlayMode session94648. No live task-owned Unity or download job remains. Final reports/logs are in scratch; no temporary film script remains in Assets.
- Reviewer /root/jump_audit finished read-only work and owns no Unity process. Its diagnostic sample of the earlier completed suite is scratch/play-sample-2356.txt.
- Research worker /root/references finished; no live download jobs.
- User editor PID64642 belongs to feature-uhpa-healthy-lab; do not touch it.
- Environment variable name: UHPA_JUMP_FILM, used only for scratch output routing.
