# Handoff: UHPA foundation and uneven-ground integration

## Current State Summary
Integration is complete and verified on `feature/uhpa-terrain-merge`. Merge parents are foundation `c55ee6858650` and uneven-ground `28fa550a0420`; all conflicts resolved. Final EditMode **674/674**, full four-assembly PlayMode **310/311**, only the declared zombie crawl support failure. Station-5 mannequin hips passes. Focused obstacle/running/film **3/3**, final six-station film plus uneven showcase **4/4**. Final films inspected; generated artifacts and temporary tools removed. No push. Use the local git log to identify the merge commit accompanying this handoff.

## Important Context
User authorizes autonomous merge, fixes, films, tests and local merge commit ending `Co-Authored-By: Codex <noreply@openai.com>`. Never push or change other branches. Worktree was initially clean. Protected mantle/solver files and `GaitObstaclePlanning.cs` are unchanged. Unity 6000.5.10f1 CLI is authoritative; MCP has no instances. Restore tracked `ProjectSettings/ProjectSettings.asset` and `output/uhpa/latest-matrix.txt` after every run. No film tools, generated scenes, media or output may enter the commit.

## Architecture Overview
One public `UHPATerrainFeedback` adds NoSupport; obstacle blockage has priority and pending foothold searches do not block. Landing order: obstacle protection, measured footholds, wall validation, micro filtering. Isolated obstacle spans retain far-side ownership; wall corrections that leave measured footprints are rejected. Batch maximum 188 = foundation 72 + 80 alternate-footprint casts + 32 side-profile casts + 4 landing-tail casts. Original sixteen obstacle edge positions and resolution remain unchanged. Appended stations 15/16/17 occupy the northern row x=-S/0/+S,z=4S; total 17 Watchers or 51 three-body actors.

## Decisions Made
Retain established UE planted locks/reach/interpolation and inherited bounded footprint selection. Validate the isolated-obstacle representation against measured sole geometry and existing .002L budget. Raised tops retain lateral validation and longitudinal profile handling, preserving curved transverse logs. Reserved FAR-FLOOR samples, including the first return, require absolute height error plus both-axis plane variation to fit the same budget. This fixed a running mannequin landing on a tilted stone after a false flat-floor proof. New height gates reuse foundation inclusive `StepExceedsHeightLimit` on world heights, fixing a 0.3 micrometre half-leg stair boundary error without relaxing limits. Sources and deviations are in the spec.

## Critical Files
- Packages/com.uhpa.animation/Runtime/Gait/GaitFootPlanning.cs: combined order.
- Packages/com.uhpa.animation/Runtime/Gait/GaitTerrainLanding.cs: measured commitment and wall checks.
- Packages/com.uhpa.animation/Runtime/Gait/TerrainFoothold.cs: feedback/inclusive height helper.
- Packages/com.uhpa.animation/Runtime/Gait/UHPATerrainFeedback.cs: public contract and model admission.
- Packages/com.uhpa.animation/Runtime/Gait/UHPATerrainProbes.cs: original edge grid, tails and budget.
- Packages/com.uhpa.animation/Tests/EditMode/TerrainMergeIntegrationTests.cs: integration regressions.
- Assets/UHPAPlayground/Runtime/Showcase/GaitShowcaseDirector.cs: appended layout.
- docs/uhpa/specs/terrain-phase-b.md and docs/uhpa/notes/phase-b-terrain.md: canonical sources/results.

## Work Completed
Integrated feedback, footholds, micro filtering, recovery, gaps and stair continuity while retaining foundation vault 3/walls/obstacles. Fixed confirmed rock ownership, stair rounding and running landing-floor regressions. Original obstacle180second deadline and physical assertions retained. All diagnostic logging removed. Final recorders preserved only in scratch and removed before full suites. Read-only independent code and visual reviews found no remaining confirmed issue.

## Verification and Artifacts
Scratch root: /private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/terrain-merge/.
Final files: `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/terrain-merge/run01/edit-final13.xml`674/674; `focused13.xml` 3/3; `film13.xml` 4/4. Full `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/terrain-merge/run01/play-final13.xml`: 310/311 in 693.05 s, only known zombie crawl knee/shin at frame 90 (−.00259016m vs−.00138985m limit). Main terrain/hips, high stairs, obstacles, walls, vault and all uneven tests pass. No new failures.

`film13/sheets/` holds all six side/rear 20 fps details, summaries, late obstacle windows and metric JSONs. All 32 Watcher sheets and 28,800 non-timing metric rows exactly match the prior good film10. Watcher obstacle knee peak 26.31 degrees, ankle −49.39..43.51 degrees; rendered sole−.00001700L. Rocks matched 30 seconds source→merged render −.00000768→−.00000658L; extended 80 seconds reaches−.00112858L within .003L tolerance. Zero resets/nonfinite. Tick median/p99/max 6.42/16.99/52.68 ms, 0 B; excludes rendering/capture and concurrent load is uncontrolled.

Running mannequin rendered minimum −.05159893→−.000005812786L over 720 frames. Opened `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/terrain-merge/run-trace10/before-side20fps.png` and `run-trace13/after-{side,rear}20fps.png` for frames 570–657; no new knee/cycle artifact. Reusable tools: scratch `verified13-ZzTerrainMergeFilm.cs`, `verified13-ZzRunningMergeFilm.cs`, `verified08-ZzHighStairTrace.cs`.

## Pending Work
No required implementation or verification remains. Known zombie crawl support is explicitly outside this integration; parallel obstacle-perf work remains a separate merge. User visual acceptance and continuous full-mesh collision validation have not been performed.

## Potential Gotchas
Do not reintroduce broad obstacle ownership bypasses or widen the original edge grid. Both were tested and broke source behavior. Both-axis RAISED-top rejection also broke logs and was discarded; the final new longitudinal bound is only for reserved landing floor. Later obstacle-perf caching must preserve model arguments/tail evidence. Sampled supports do not prove continuous full-mesh collision; no exact mocap timing, whole-rendered-frame performance guarantee or user visual acceptance.

## Active Processes / Ownership
None. Root Unity session 12702 completed the final full PlayMode run. Both child agents completed their reviews and own no jobs or writes. Recorders and the temporary Assistant-relay batch bootstrap were removed. Generated outputs were moved to scratch `generated-final13/`; tracked settings/matrix restored. Other Unity projects were not touched.

## Immediate Next Steps
Review the local merge commit and final contact sheets. For a later obstacle-perf merge, preserve the support-plane checks, original edge sample positions and tail evidence described above. Do not push without a new user instruction.
