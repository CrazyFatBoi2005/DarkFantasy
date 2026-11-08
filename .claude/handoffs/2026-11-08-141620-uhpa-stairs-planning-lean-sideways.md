# Handoff: UHPA stair footstep planning, trunk lean, sideways stairs (Watcher)

## Session Metadata
- Created: 2026-11-08 14:16:20
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/codex-uhpa-foundation
- Branch: feature/uhpa-foundation (pushed to origin at 3539a5ba on user request)
- Session duration: about 3.5 hours (11:00–14:15), after the overnight terrain session

## Recent Commits (for context)
  - 3539a5ba feat(uhpa): sideways stair walking, sole side probes
  - 52c4b856 fix(uhpa): heel-rise catch-up only while the ankle bound is the target
  - b5956abf feat(uhpa): trunk lean and head pitch on slopes and stairs
  - 3dc7ce08 feat(uhpa): stair footstep planning, one tread per step
  - 04bd84ad fix(uhpa): feet no longer skip stair treads

## Handoff Chain

- **Continues from**: [2026-11-08-033953-uhpa-terrain-slopes-stairs.md](./2026-11-08-033953-uhpa-terrain-slopes-stairs.md)
  - Previous title: UHPA terrain phase B — slopes and stairs (Watcher), terrain showcase
- **Supersedes**: None (the previous one still holds the slope/stair basics and showcase details).

> Review the previous handoff for full context before filling this one.

## Current State Summary

The user reviewed the terrain showcase and reported feet skipping treads and sometimes two feet on one tread (stations 4 and 5). Both are fixed for forward and backward walking by stair footstep planning. The terrain showcase measures 0 skips at 30/60/120 Hz and landings on the other foot's tread went from 22 to about 1 of 339. The user then asked for biomechanical trunk lean, for backward, sideways and crawl walking on terrain to be tested, and for jumps. Trunk lean and the stair-descent head pitch are done. Sideways on stairs is partly fixed. Crawl on terrain is not measured: the harness only probes feet. Jump design has not started. Everything is committed and pushed; the user's Unity project (feature-uhpa-healthy-lab) is fast-forwarded to 3539a5ba. The user had not visually checked the trunk lean yet: their editor was in Play mode on an older build.

## Codebase Understanding

## Architecture Overview

- **Stair model in `UHPAGaitState`.**
  - `StairTread` with set-membership bounds `StairTreadMin/Max`.
  - A world riser-edge grid: `StairEdge` (re-centred), `StairAnchor` (fixed, long-baseline tread bound), `StairUphill`, `StairRise`.
  - `StairLast*` holds the single-riser pairing for short steps.
  - `FreshProbes` is 1 only on the first 240 Hz sub-step: profiles were probed along the previous update's chords.
- **`GaitFootPlanning.OnTread`** (called in `Retarget` before the landing shift):
  - **Forward or backward:** the tread after the other foot's, sole centred. Going up, the heel may overhang the nosing by up to half a foot if reach pulls back; otherwise it falls back to the nearest tread. It stores `foot.StairLead`.
  - **Sideways:** step-to. The lead foot goes +1 tread; the trailing foot joins it half a hip width apart if the tread holds spacing plus foot width.
- **`GaitCycle` stride:**
  - capped at two treads, or one tread sideways;
  - plus the deadbeat `StairLead` catch-up: the stride is longer by the lead for one cycle.
- **Landing shift is 2D** (`LandingShift` along root z, `LandingShiftSide` along root x). It moves away from any raised probe among heel, toe, inner and outer (`UHPAGaitInput.*InnerHit/*OuterHit`). `UHPATerrainProbes.MaximumProbes` is 26.
- **Posture (`GaitPose.TerrainPosture`):**
  - lean = `TerrainLeanFraction` × pitch going up;
  - down slopes, back to at most `DownhillLeanMaxDegrees`;
  - down stairs, 0;
  - head pitch toward `StairGazeTreads` ahead, by the extra angle over level ground; eye height 0.936 H;
  - fades with walking-versus-facing alignment.
  - Output `HeadRotation` includes `HeadPitchRadians`.

## Critical Files

| File | Purpose | Relevance |
|------|---------|-----------|
| Packages/com.uhpa.animation/Runtime/Gait/GaitCycle.cs | DetectStairs (fresh probes, intervals, anchor, single-riser pairing, slope rejection), stride caps + StairLead, UpdateRoll | Core |
| Packages/com.uhpa.animation/Runtime/Gait/GaitFootPlanning.cs | OnTread, MidSole, 2D UpdateLandingShift | Core |
| Packages/com.uhpa.animation/Runtime/Gait/GaitPose.cs | TerrainPosture, head pitch in output | Posture |
| Packages/com.uhpa.animation/Runtime/Gait/UHPATerrainProbes.cs | Host probes incl. sole side probes | Host API |
| Packages/com.uhpa.animation/Tests/EditMode/TerrainGaitTests.cs | Harness: facing and crawl options, TreadSkips, posture test | Regression |
| Assets/UHPAPlayground/Tests/PlayMode/Showcase/TerrainShowcaseTests.cs | Real rigs, tread-skip assertion | Regression |
| docs/uhpa/ROADMAP.md | Phase C slice on Watcher (decision 2026-11-08) | Plan |

## Key Patterns Discovered

- Bounded-error (set-membership) estimation beats max or min of quantised samples. Long baselines (anchor edge to risers several treads away) take the tread from ±2–5 cm to under 1 cm.
- Profile-derived quantities must be measured only on the first sub-step of a host update.
- Choosing a tread by index guarantees one tread per step. Nearest-tread rounding flips when the entry offset is near half a tread.
- Bisect regressions by checking out both `Packages/com.uhpa.animation` and `Assets/UHPAPlayground/Tests` per commit. zsh does not word-split `$P`: pass the paths literally.

## Work Completed

## Tasks Finished

- [x] Tread skipping fixed (landing sample, interval estimate, fresh probes, anchor baseline, footstep planning, deadbeat catch-up).
- [x] Trunk lean and stair-descent head pitch per research; posture test.
- [x] Heel-rise catch-up reverted to bound-only (it had broken `HealthyGaitPipelineTests` antiphase); the feed-forward is kept.
- [x] Sideways on stairs: no crossing, step-to, sole side probes, single-riser detection; slopes rejected.
- [x] Leaked `PlayModeReloadLock` (lock count 3) in the user's editor released through MCP; compile restored.

## Files Modified

| File | Changes | Rationale |
|------|---------|-----------|
| Runtime Gait (GaitCycle, GaitFootPlanning, GaitPose, UHPAGaitData, UHPAGaitSettings, UHPAGaitProfile, UHPATerrainProbes) | See the architecture overview | User reports and requests |
| Tests (TerrainGaitTests, TerrainShowcaseTests) | Tread skips, posture, facing and crawl options | Regression |
| docs/uhpa/ROADMAP.md | Watcher slice decision | User decision |

## Decisions Made

| Decision | Options Considered | Rationale |
|----------|-------------------|-----------|
| Trunk posture as in research (user chose 2026-11-08) | Forward lean also downhill; upright downhill | Leroux, Fung & Barbeau 2002: back downhill. Stairs down upright with head down (Zietz & Hollands 2009: gaze about 3 steps ahead) |
| Jump = animation of the controller's jump (user chose) | Auto-vault obstacles; drop-down only | Controller owns gravity (design doc) |
| Phase C vertical slice on Watcher (user said yes) | GloomSprout copy (roadmap) | Watcher is the main hero |
| Catch-up only while the bound is the target | Always when the roll breaks the bound | The latter broke flat arm/leg antiphase |
| Sideways stairs = step-to | Alternate treads | Feet cannot cross; this is the common side-stepping pattern |

## Pending Work

## Immediate Next Steps

1. **Sideways stairs before detection.** Harness, test rig: 0.25 L down 0.115 L penetration and 1 skip; 0.40 L up 2 skips (a regression versus before side probes); 0.40 L down 0.26 L and 2 skips. Most of the descent happens before the flight is known; detect earlier, e.g. from liftoff/landing heights.
2. Add showcase stations for backward and sideways on stairs and slopes; assert no skips in all directions in tests.
3. Backward walking: ankle 49–52 deg (limit 46); 0.40 L down backward swing penetration 0.007 L.
4. Mannequin 0.4 L descent hips 35.9 g (threshold 35), the only showcase-test failure besides the zombie.
5. Crawl on terrain: needs knee/hand probes in the harness; measure, then fix.
6. Jump: write the design first (phases, host inputs, landing absorption); brainstorm with the user before code.

## Blockers/Open Questions

- [ ] The user has not yet seen the trunk lean in Unity (their editor was playing the 12:51 build). Ask them to stop Play so it compiles.
- [ ] Engineering numbers (TerrainLeanFraction 0.5 from the spec, slack 1 mm, 3 x foot-length pairing window) are hypotheses.

## Deferred Items

- Everything after the jump: the rest of phase B (landings, obstacles, uneven ground, walls, mantle, feedback), then phase C on Watcher.

## Context for Resuming Agent

## Important Context

- **Rules:**
  - Reply only in Russian; explain jargon in parentheses.
  - No videos; verify by measurements, then give the user exact steps.
  - Push only when asked; the user asked once today.
- **Deploying to the user's project:** fast-forward with `git merge --ff-only feature/uhpa-foundation` inside `/Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-healthy-lab`. Leave its local `ProjectSettings` change alone.
- **If the user's editor will not recompile:** check `CanReloadAssemblies` through MCP (scratchpad `mcpcall.py`, `execute_code` with `action: execute`) and call `UnlockReloadAssemblies` while not playing.
- **Measurement scripts** live in the scratchpad: `steps.sh` (showcase touchdown log) and `tdstat.py` (skips, same-tread).

## Assumptions Made

- Stairs are perpendicular to the walking direction (the edge grid is 1D along `StairUphill`).
- Walking backward follows the forward rules (feet alternate past each other).

## Potential Gotchas

- `tdstat.py` caps the level at 6: the top step merges with the plateau.
- PlayMode runs create untracked `ArmClearance-*-Play.asset` and `HealthyRunnerContext N` files; do not commit them.
- Running the whole project's EditMode suite shows 16 unrelated non-UHPA failures (no GPU in batch mode); use `-assemblyNames UHPA.Tests.EditMode`.

## Environment State

## Tools/Services Used

- Unity 6000.5.10f1 batch mode, Herdr worktrees, MCP for Unity on HTTP 127.0.0.1:8080 (connected to the user's editor).

## Active Processes

- MCP for Unity server and Herdr server (background shells from the session).

## Environment Variables

- UHPA_MCP_URL (name only).

## Related Resources

- docs/uhpa/notes/phase-b-terrain.md (needs an update with today's work)
- docs/uhpa/specs/terrain-phase-b.md
- docs/uhpa/ROADMAP.md
