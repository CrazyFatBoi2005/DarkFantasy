# Handoff: UHPA obstacle performance complete

## Session Metadata
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-obstacle-perf
- Branch: feature/uhpa-obstacle-perf; task base c55ee685
- Started: 9 November 2026; final verification: 10 November 2026
- This handoff accompanies the implementation commit. No push is authorized or performed.

## Current State Summary
The curb hitch fix and verification are complete. Default graphical Editor PlayMode runs all 14 Watchers. Final foundation tick mean/p99/max is 4.129/11.636/20.096 ms; with the exact supplied mantle WIP it is 4.460/10.852/27.458 ms. Curb collection+gait+graph costs .313/.400 ms mean/max base and .364/.498 ms WIP, close to clear walking. Strict EditMode passed 617/617; all four PlayMode assemblies passed 308/309, only the user-known zombie crawl-support failure. The known mannequin hips test passed. No task Unity jobs remain. Temporary WIP, film tools, bootstrap and station markers are removed. No scenes or profile initializers changed.

## Architecture Overview
Shared batched surface queries feed the Mono gait host, which integrates at 240 Hz and feeds Animation Jobs/Burst. The default terrain showcase ticks every station: obstacle station is zero-based 13; vault is 11. Repeated obstacle sweep/curve/IK work was expensive, while another actor's native vault planning also stalled frames near the apparent curb crossing. Keep host ownership of root movement and the vault's intentional host-math candidate recapture.

## Critical Files
- `Packages/com.uhpa.animation/Runtime/Gait/UHPAObstaclePlanner.cs`: warmed native landing/sweep/ankle callbacks, dispatch wrappers separated from cores to avoid managed-fallback recursion.
- `Packages/com.uhpa.animation/Runtime/Gait/UHPAObstacleSwingCurve.cs`: cached verified arc-length curve, original sample count retained.
- `Packages/com.uhpa.animation/Runtime/Gait/UHPAObstacleSweepCache.cs`: flat-contact horizontal envelope key; nonflat bypass.
- `Packages/com.uhpa.animation/Runtime/Gait/GaitObstaclePlanning.cs`: native cores; skip far-candidate work when preparation is already proved.
- `Packages/com.uhpa.animation/Runtime/Gait/GaitFootPlanning.cs`: mutable left/right root curve sampling through swing/settling paths.
- `Packages/com.uhpa.animation/Runtime/Gait/UHPAGaitData.cs`: two leg curve tables outside generic contact state; small sweep key in foot.
- `Packages/com.uhpa.animation/Runtime/Gait/UHPAGaitMotionSource.cs`: readonly-reference State/Output, warmup and settings invalidation.
- `Packages/com.uhpa.animation/Runtime/Gait/GaitVault.cs`: compact rollback and borrowed flight state; identity-angle/fixed-point/dedup optimizations.
- `Packages/com.uhpa.animation/Runtime/Gait/UHPATraversalPlanner.cs`: coarse native fallback flight validation.
- `Assets/UHPAPlayground/Runtime/Showcase/GaitShowcaseObstacles.cs`: borrow the live gait state in the controller.
- `docs/uhpa/specs/terrain-phase-b.md`: canonical sources, technique, deviations, exact measurements and artifacts.
- `docs/uhpa/notes/phase-b-terrain.md`: short done/verified/limits summary.

## Work Completed
- Read specs, team instructions and relevant skills; independently verified actual ALS/Final IK paths and human references.
- Captured before/after graphical editor timelines on foundation and exact mantle WIP. Exported/opened 60 fps side/rear frames and 15 fps sheets after iterations.
- Added cache equivalence/invalidation tests, native/managed accepted and rejected flight checks, a compact-foot budget guard, and a permanent default-showcase curb continuity test.
- Full strict tests: `/private/tmp/obstacle-final-edit.xml` (617/617), `/private/tmp/obstacle-final-play.xml` (308/309), matching logs with same stems. No assertions or thresholds loosened. Film tools were absent during final suites.
- Three obstacle rigs preserve clearance, ankle bounds and knee hinges. Vault retains 18/18 crossings, no misses/resets, zero printed wall penetration, original approach ratios and hips acceleration.
- Restored ProjectSettings/ProjectSettings.asset and output/uhpa/latest-matrix.txt after runs. Removed only task-generated untracked suite outputs, archived in scratch.

## Files Modified
Production and docs are listed above. New tests: `ObstacleSwingCurveTests.cs`, `ObstacleSweepCacheTests.cs`, `VaultFlightDispatchTests.cs`, and `ObstacleContinuityShowcaseTests.cs`. New scripts include their imported meta files. No forbidden mantle files, shared scene setup or GaitShowcaseLoop changes remain.

## Decisions Made
Preserve profile values, trajectory grid, candidate ordering, physical limits, root ownership and late contact guards. Cache geometry and move complete math loops to Burst rather than invent a new parabola or compile the full gait step. Preparatory support projection remains online: freezing its target caused mannequin ankle/sole regressions, so that experiment was reverted. Skip zero quaternion correction to prevent ULP drift from defeating fixed-point termination; other repeated passes stop only on bit-identical output. Skip only bit-identical boosted candidates. Forward batch scans remain at their established budget; ALS downward grounding traces do not prove both faces of an isolated obstacle.

## Important Context
Unity Mono ARM64 outgoing by-value copies assert at 10,000 bytes. Duplicating a large curve in six generic contact states exceeded that limit during an early integration run. Curves now live only in two gait-root fields. Final foundation gait state is 9,248 bytes, exact mantle WIP 12,776 bytes; generic foot is 624 bytes with a 640-byte test budget. Do not impose a whole-gait cap on legitimate mantle growth. Borrow full state by in/ref; vault validation needs only compact vault state. Native callbacks call non-dispatching cores, so disabled/fallback pointers cannot recurse.

## Immediate Next Steps
No implementation or verification work remains for this task. For later integration, inspect the latest implementation commit on this branch and preserve separate mantle work. User visual review can open the final contact sheets below. Before resuming any new work, verify actual branch/workspace/editor state; do not reapply the historical mantle patch automatically.

## Blockers/Open Questions
No blocker. User visual acceptance is pending. One WIP tick reached 27.458 ms, so a strict 25 ms cap is not demonstrated. Its 95.796 ms editor interval had 13.836 ms inside UHPA; global editor/UI/render stalls are not claimed eliminated. No standalone build or exact mocap fit was attempted. Existing support-bound root waiting and cautious tall-box abduction remain.

## Assumptions Made
Baked rig geometry is immutable per source; settings updates invalidate envelope state. Exact flat normals permit horizontal-only sweep reuse; slopes bypass it. Curve keys contain every actual geometric input. Consecutive editor benchmarks share machine load and are indicative, not controlled independent statistical trials.

## Potential Gotchas
Temporary diagnostic captures permit unrelated Vivox403 log errors, which were inspected separately. Strict acceptance suites ran fresh with no log-ignore flags. The relay bootstrap only suppressed unrelated editor service autostart and was removed afterward. No host fallback was observed from the GUI plan-count telemetry; the bridge is verified by direct native/managed tests rather than claimed as the measured primary cause. Other editors belonged to other worktrees and were not stopped.

## Environment State
No live task jobs or worker owners remain. Research/review agents completed. Only authorized task changes belong in the accompanying commit; no push, merge or deployment. The user's editor in another worktree was left untouched. Generated captures, downloaded reference, recording scripts and test outputs are outside the commit.

## Related Resources
Scratch root: /private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/obstacle-perf/

Final curb sheets: final-opt-foundation/curb-{side,rear}-15fps.png and final-opt-mantle/curb-{side,rear}-15fps.png under scratch. Their film subfolders hold raw 60 fps PNGs and metrics. All four low-obstacle sheets, with identical obstacle code before only the later vault arithmetic optimization, are under final-foundation-editor. Baseline film is under baseline-detail. Human reference is research/hofmann-durr-2022-figure2.png. Exact aggregate definitions/results: performance-summary.json and summarize_perf.py. Timelines: baseline-{foundation,mantle}-editor/perf.txt.csv and final-opt-{foundation,mantle}/perf.txt.csv. Recording tools are archived under recording-tools-final-20261110-0010. Untracked suite outputs are archived under suite-output-final-20261110-0033. The exact supplied healthy-lab-mantle-wip.patch remains in scratch for analysis, not in the repository.
