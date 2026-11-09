# Handoff: UHPA uneven ground, gaps and stair landings — completed

## Session Metadata
- Updated: 2026-11-09, after final verification.
- Workspace: `/Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-uneven-ground`.
- Branch: `feature/uhpa-uneven-ground`, originally clean at `b91b11c9`.
- Local code commits: `2f628c47` package/tests; `98ce2087` showcase/tests. The enclosing docs commit records this handoff. Nothing pushed.

## Handoff Chain
This task started from the supplied foundation branch. Earlier unrelated vault handoffs are not its next-step authority; the current task and current checkout take precedence.

## Current State Summary
Requested implementation is complete and verified. All 580 UHPA EditMode tests passed. Full PlayMode finished 303/305 with exactly the two user-allowed existing failures. New rocks, bumps, short gap, ledge, wide-gap stop, landing and changed risers work on Watcher, mannequin and slow Watcher; running works on Watcher/mannequin. Final side/rear films and GPU-completed frame measurements are in the supplied scratch folder. No runtime change followed final verification. Diagnostic tools were removed from Assets; 1532 untracked generated test artifacts were moved to scratch. No live job remains.

## Codebase Understanding
Controller owns root movement; the package plans and outputs poses and minimal blocked feedback. Perception remains in the existing shared batched surface queries.

## Architecture Overview
`TerrainFoothold` supplies pure candidate/support/filter rules. `UHPATerrainFootholdProbes` reuses the original footprint and owns fixed alternative storage. `GaitTerrainLanding` is a partial GaitCycle implementation for commitment, rejection, recovery and ownership proofs. Existing slope/stair handling retains proven continuous planes and ordinary tall risers. No forbidden mantle/solver/input file was changed.

## Critical Files
- `Packages/com.uhpa.animation/Runtime/Gait/TerrainFoothold.cs` — nine candidates, four-edge safety, fitting and micro filters.
- `Packages/com.uhpa.animation/Runtime/Gait/UHPATerrainFootholdProbes.cs` — fresh batched evidence, conditional alternatives, reach checks.
- `Packages/com.uhpa.animation/Runtime/Gait/GaitTerrainLanding.cs` — smooth recovery, continuity/tall-sole proofs and handoff.
- `Packages/com.uhpa.animation/Runtime/Gait/GaitCycle.cs`, `UHPAGaitData.cs`, `GaitJump.cs` — raw stair perception, entered-flight guard, integrated cycle age and resets.
- `Packages/com.uhpa.animation/Runtime/Gait/GaitPose.cs` — terrain-only pelvis spring/anticipation, fading back to ordinary running.
- `Assets/UHPAPlayground/Runtime/Showcase/{TerrainCourse,GaitShowcaseDirector,GaitShowcaseLoop}.cs` — appended courses and controller braking.
- `Assets/UHPAPlayground/Tests/PlayMode/Showcase/UnevenTerrainShowcaseTests.cs` — evaluated sole, actual shifted/extended steps, running continuity and unmasked sideways-stair support.
- `Packages/com.uhpa.animation/Tests/EditMode/TerrainFoothold{Tests,RegressionTests}.cs` — rules and confirmed regression coverage.

## Key Patterns Discovered
- Use this frame’s completed hits/raw profile and physical endpoint height; logical clearance offsets are not terrain discontinuities.
- Widened swing-clearance samples must not become stair observations. `PerceptionHeight` reads separate centre heights.
- Original footprint is validated every frame. Only a rejected/pending footprint queues eight alternatives; pending rejection holds the foot and has Blocked=0 until full search.
- One observed gait cycle expires via integrated `dt*max(f,f_min)`. Multiplying all elapsed time by a newly increased frequency prematurely erased valid stairs.
- A flat landing may clear a flight only after a planted foot actually entered it; approach floor must retain the newly observed grid.

## Work Completed
The feature, compatibility repairs, physical/continuity tests, research notes, visual QA and profiling are complete. Canonical details are in `docs/uhpa/specs/terrain-phase-b.md` and `docs/uhpa/notes/phase-b-terrain.md`.

## Tasks Finished
- Appended indices12/13/14: «Неровная земля (камни)», «Щели и края», «Лестница с площадкой»; original stations/layouts preserved.
- All new gait tunables have profile initializers/capture/validation; showcase uses the profile.
- Strict edge evidence, capped normals, lower-support pelvis, micro filtering and nominal-time support recovery without gait reset.
- Existing slope, ordinary/backward/sideways stairs, jumps/drops and vault compatibility verified; actor-count assertions now use TerrainStationCount.

## Decisions Made
Geometry/profile ratios remain hypotheses. Watcher L≈.7502m, mannequin L≈.9049m. Stones span .02–.2L with narrow ridges and gentle bumps. Short gap=.35WatcherL, wide gap=2L, ledge width=.9L (fits measured mannequin sole span). New stairs: three .2L risers,2L landing,three .3L risers. Existing stairs unchanged. Feedback is only TerrainBlocked/NoSupport; controller owns braking/latching.

## Pending Work
No requested implementation remains. Known failures and verification limits below are deliberately retained within the user’s stated scope.

## Immediate Next Steps
Lead can review/cherry-pick the local commits and resolve appended station ordering with parallel branches. Preserve fresh/raw perception, flight-entry/cycle-age semantics and all reset sites during merge. Do not push or merge on the user’s behalf. No tests need repeating for unchanged content alone.

## Blockers/Open Questions
No blocker. The two allowed failures remain: `CrawlShowcaseTests.ThreeBodiesAndHeldVariantsKeepEvaluatedSupportsForFiveSeconds` (zombie knee/shin−.002590m versus−.001390m budget), and `TerrainShowcaseTests.EveryBodyClimbsAndDescendsItsCourseCleanly` (5·mannequin hips37.1085g versus35g).

## Deferred Items
No whole-area contact guarantee between four probes, exact mocap timing, user playtest or historical phase-A branch benchmark. This branch’s frame timing is an offscreen1280×720 rendered/GPU-completed benchmark, not display-presentation latency. Zombie asset work and other parallel features remain outside this task.

## Context for Resuming Agent
Use session-handoff RESUME workflow, reconcile actual branch/dirty state first, and read canonical notes/spec before new work. Current task is completed; do not resume obsolete debugging next steps from historical scratch logs.

## Important Context
Final tests: `edit-full-22.xml`580/580 (555 package+25 playground), `play-full-22.xml`303/305 with zero skipped. Targeted `after22.xml`12/13 passed; only the known hips case failed. All three new PlayMode tests passed in the final full suite, including ≤150g existing foot continuity budget and the dedicated sideways support regression.

## Potential Gotchas
Scratch mutation scripts are not idempotent; never rerun blindly. Minimal feedback is intentionally additive for lead’s merge with other terrain feedback. New stations are selected by exact owned constants in tests. No temporary Zz code, Generated scenes, media or output/uhpa was committed.

## Environment State
No Unity CLI job or download remains active. Other editors/worktrees belong to parallel tasks and were never stopped. The supplied scripts restore ProjectSettings.asset and latest-matrix.txt after every run.

## Tools/Services Used
Unity6000.5.10f1 CLI, ffmpeg, local image inspection, primary web research plus independent verification. No paid generation, login, external messages, push or deployment.

## Active Processes
None owned by this task. All test/film/profiling processes completed and results were parsed.

## Environment Variables
Only per-command scratch/boolean variables: UHPA_UNEVEN_FILM, RUN, BASELINE, EXTRA, NO_IMAGES, WATCHER_ONLY and UHPA_UNEVEN_FRAME_OUTPUT. No credentials or persistent configuration changed.

## Related Resources
Scratch root: `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/uneven-ground/`.
- `after22/` and `after22/run/`:20fps PNGs/metrics; contact sheets at `after22-s12/13/14-{side,rear}-full.png` and `after22/run-s12b0/1-{side,rear}-full.png`.
- `after22-s2..7-{side,rear}-full.png`: legacy compatibility; final relevant sheets opened.
- `frame-budget22/*/{frames.csv,summary.json}`:600 measured GPU-completed frames after120 warmup; all54(or15)actors verified in frustum.
- `verified22-ZzUnevenFilm.cs`, `verified22-ZzUnevenFrameBudget.cs`: tested diagnostics, scratch only.
- `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/uneven-ground/research/sources.md`, `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/uneven-ground/research/running-sources.md`, human rocky-mocap sheet and running figure: primary references, opened and compared.
- `untracked-suite-artifacts-22/`: generated scenes/outputs moved from checkout after verification.

## Files Modified
25 code/test/meta files are in the two code commits. The enclosing docs commit contains terrain spec/notes and this handoff. No authored scene, prefab, rig, material, project setting, forbidden mantle file or private config changed.

## Assumptions Made
User authorized autonomous implementation and local commits on the supplied branch. All ratios are project hypotheses unless explicitly sourced. Final Watcher/mannequin rock soles≈−.00001L, compared with perception-disabled−.10150/−.06247L on the same final geometry. Watcher accepted shifted foothold.361L; slow Watcher extended a gap step.313L. Zero gait resets/nonfinite inputs in new courses. Tick54 median10.85→12.05ms(+11.1%),max49.77ms,0B measured allocation. GPU-completed frame54 median14.70→16.32ms,p9929.76,max54.54ms (MainThread max54.69); default15 max21.41ms. Whole Editor/render/test frame does allocate (median1297B,control1152B); do not claim zero allocations for the entire frame. No exact mocap parity claimed.
