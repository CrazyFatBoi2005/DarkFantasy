# Handoff: UHPA known terrain defects and spec leftovers

## Session Metadata
- Created: 2026-11-09 18:54 Asia/Almaty
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-terrain-fixes
- Branch: feature/uhpa-terrain-fixes; base b91b11c9
- Started clean; all current changes belong to this task. Commit requested, push prohibited.

## Current State Summary
All five functional goals are implemented and verified. The task commit contains source/tests/docs on feature/uhpa-terrain-fixes (identify with git log -1); no push or merge is authorized. Original station geometry and forbidden mantle files are unchanged. Full EditMode539/539 and PlayMode304/305 pass; only the explicitly excluded zombie crawl knee/shin failure remains. The 36-actor maximum-frame budget remains unmet in the concurrent timing run and is reported honestly.

## Codebase Understanding
## Architecture Overview
The controller owns the root. GaitCycle integrates at 240 Hz; surface inputs are batched by the host. Profile initializers feed Capture; Settings.Default alone does not configure showcase actors. Runtime additions remain pure math and allocation-free. New station geometry exists only in an unsaved test scene.

## Critical Files
- `Packages/com.uhpa.animation/Runtime/Gait/GaitCycle.cs`: mode gate, narrow sideways stride response, confirmed-riser observation.
- `Packages/com.uhpa.animation/Runtime/Gait/GaitFootPlanning.cs`: pair centre, plateau progress, step-height roundoff, supported descent distinction.
- `Packages/com.uhpa.animation/Runtime/Gait/GaitHighStairs.cs`: high step-to and local confirmed-riser memory.
- `Packages/com.uhpa.animation/Runtime/Gait/GaitPose.cs`: anticipation constrains final spring state during active stairs.
- `Assets/UHPAPlayground/Tests/PlayMode/Showcase/HighStairShowcaseTests.cs`: actual contact/continuity validation, including <=35 g hips.
- `docs/uhpa/specs/terrain-phase-b.md`: sources and design; final measured verification still needs notes update.

## Key Patterns Discovered
- Applying a held StairLead every substep drives alternating cadence to its floor; narrow treads need a filtered desired stride.
- Plateau height aliases distinct tread indices: each narrow-tread foot must progress from its own liftoff.
- Exactly 0.5 L float comparisons could reject an entire riser. Budget only roundoff, not extra physical clearance.
- Root route completion and zero penetration do not prove walking: both unsupported feet can hover above descending stairs.

## Work Completed
## Tasks Finished
- Station 5: 38.52 g -> 27.01 g, with original 35 g guard unchanged.
- Station 8: peak cadence 8.142 Hz -> 5.606 Hz; max / physical one-tread rate 2.06 -> 1.42; foot peak 76 g; zero penetration and resets on final09 candidate.
- Downhill: profile 15-degree entry / 3-degree hysteresis, along support-relative travel. Real 20/30-degree station actors and explicit running replays passed.
- High stairs: lead advances/trail joins, profile threshold .45 L; 0.5 L numeric boundary fixed. Strong Play test records 14 descending plants / 7 pairs on all 7 interior treads for each body.
- JumpDrop: repeatedly passed focused runs; historical failures match earlier fixed causes. No speculative jump rewrite.
- Full EditMode package + playground: final-edit15.xml539/539. Full four-assembly PlayMode final-play18.xml304/305, only the known zombie crawl failure. High hips10.91/14.23/11.05g; final camera-only film final16 and timing19 also completed.

## Files Modified
Runtime edits are limited to the gait kernel/planning/pelvis, additive gait data/settings/profile, and new DownhillGait/GaitHighStairs helpers. Test additions cover policy, boundary arithmetic, actual high-stair supports and sideways cadence. Terrain spec/notes and this handoff record the evidence. No scene/prefab/mantle assets changed.

## Decisions Made
- 15/3 degrees and .45 L remain project hypotheses, not universal biomechanics thresholds.
- Retain a local actually observed riser of a confirmed flight across a plateau pause; never extrapolate an infinite grid over later ledges.
- Descending grounded controller ramp may authorize one reachable step; flat walk-offs remain rejected.
- Keep existing original stations and acceptance limits.

## Pending Work
## Immediate Next Steps
1. No live job or unfinished functional implementation remains. Review the final task commit and scratch report if integration is requested.
2. Do not push/merge without the lead's authorization. Keep generated scenes, output and Zz tools out of commits.
3. If requested, profile the 36-actor comparison mode in an isolated environment against b91b11c9; current concurrent timings cannot establish a clean regression or a universal frame-time guarantee.

## Blockers/Open Questions
- Default12 actor timing: mean3.720/p99 10.227/max57.160ms. Comparison36: mean13.274/p99 34.143/max76.434ms; no GC during measured ticks. The comparison maximum exceeds60ms. Earlier no-capture75.091ms and PNG-capture139.603ms outliers are retained in the report.
- Human visual acceptance and moving high stairs remain unverified; the static riser memory is disabled with support transport.

## Deferred Items
Crawl zombie knee failure remains out of scope. Other phase-B branches, mantle, obstacles and walls are untouched. Controller root-speed limiting is external to the downhill animation-mode policy.

## Context for Resuming Agent
## Important Context
Scratch root is `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/terrain-fixes/`. Write only there or this worktree. Final report must be English, concise, with research links, measurements, contact sheets, commits and honest limitations. No questions/approval pauses. Other Unity processes belong to parallel work; never stop them. If cancelling own test runner, verify exact project AND exact testResults argument before signalling.

## Final Artifacts
Task scratch: `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/terrain-fixes/`.
- report-20261109-terrain-fixes.md: English report, sources, measurements, verification and limitations.
- final09/contacts: station5/8 normal final sheets; final16/contacts: final high side/rear sheets for all rigs.
- final-edit15.xml; final-play18.xml; timing19/actors-12.txt and actors-36.txt.
- test-artifacts-before18 and test-artifacts-full18 preserve untracked generated/output files, with manifests. None are committed.

## Assumptions Made
A measured local confirmed riser is valid memory for reversing on the same static staircase. The cached allowance is disabled with support transport; moving high stairs have not been visually tested.

## Potential Gotchas
- Full run17 stopped in prebuild because the earlier cancelled run left ArmClearance Play assets. Its764 untracked generated/output files were archived to scratch/test-artifacts-before18; no functional test result was produced for17. Full18 starts with fresh artifacts.
- First high test passed while feet hovered: new support assertions and high hips guard are mandatory.
- Film tools need yield return null after Tick; PNGs are 20 fps. All Zz tools and downloads stay out of commits.
- Old stair handoff is very stale (50 commits); current task/spec and actual state supersede it.

## Environment State
## Tools/Services Used
Unity6000.5.10f1 batch mode in this worktree. Other Unity instances are active; timing is noisy. No live user editor or MCP instance was mutated.

## Active Processes
None owned by this task. All Unity runs and subagents have completed; temporary scripts are removed from Assets. Other people's Unity processes were not stopped or reconfigured.

## Environment Variables
UHPA_TERRAIN_FILM; UHPA_NO_PNG (names only).

## Related Resources
- `docs/uhpa/ROADMAP.md`
- `docs/uhpa/notes/phase-b-terrain.md`
- Scratch research/README.md, CMU83_02/83_27 AVI and contact sheets (primary references, downloaded only for analysis).
- Scratch final09/contacts: inspected normal station5 and8 final captures.
- Scratch final16/contacts: final high stair ascent/first-descent/descent, side/rear for all three bodies.
