# Handoff: UHPA jump, mantle, backward walking, parallel subagent branches

## Session Metadata
- Created: 2026-11-08 16:06:03
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/codex-uhpa-foundation
- Branch: feature/uhpa-foundation (last pushed at 3539a5ba; later commits are local only)
- Session duration: about 2 hours since the previous handoff (14:16–16:06)

## Recent Commits (for context)
  - 1eb973dc merge: backward walking on slopes and stairs (feature/uhpa-backward-walk)
  - aa3388c2 merge: mantle onto ledges (feature/uhpa-mantle) with the jump layer
  - 4767ae5f feat(uhpa): showcase [ ] keys step through all stations
  - 8ae96576 feat(uhpa): jump showcase station and smoother takeoff and landing
  - e7fdef57 feat(uhpa): jump layer over the gait
  - 88e1557d docs(uhpa): jump spec and mantle decisions
  - 0056d8ba feat(uhpa): terrain showcase stations for backward and sideways walking

## Handoff Chain

- **Continues from**: [2026-11-08-141620-uhpa-stairs-planning-lean-sideways.md](./2026-11-08-141620-uhpa-stairs-planning-lean-sideways.md)
- **Supersedes**: None. Read the previous handoff for stair planning, trunk lean and sole side probes.

## Current State Summary

The user asked for jump and mantle, and for work to run in parallel through subagents.

- **Done and merged into `feature/uhpa-foundation`, then deployed** (fast-forwarded) to the user's Unity project `feature-uhpa-healthy-lab`:
  - **Jump layer:** I wrote it (spec `docs/uhpa/specs/jump.md`).
  - **Mantle:** a subagent wrote it on `feature/uhpa-mantle` (spec `terrain-phase-b.md` §6б; note `docs/uhpa/notes/mantle.md`).
  - **Backward walking fix:** a subagent wrote it on `feature/uhpa-backward-walk`.
- **Terrain showcase now has 11 stations:**
  - 7: backward on stairs;
  - 8: sideways on stairs;
  - 9: sideways on slope;
  - 10: mantle (key `-`);
  - 11: jumps (key `=`).
  - `[` and `]` step through all stations.
- **Suites:** UHPA EditMode 375/375; PlayMode 297/299. The two failures are known: the zombie crawl knee test, and the mannequin hips peak of 35.9–37.2 g against a 35 g limit on station 5.
- **Still running in the background** (subagents, their own worktrees, not merged):
  - crawl on slopes and stairs: `feature/uhpa-crawl-terrain`;
  - sideways stairs: `feature/uhpa-sideways-stairs`.
  Merge each when its report arrives: `git merge --no-ff`, run both full suites, then deploy.

## Codebase Understanding

## Architecture Overview

- **Jump layer:** `Runtime/Gait/GaitJump.cs`, `partial class GaitCycle`, plus `UHPAJumpState` / `UHPAJumpPhase`.
  - Phases: None → Crouch → Air → Land.
  - Inputs: `JumpRequested`, `VerticalVelocity`, `LandingSeconds`. `Grounded` is read only when `HasGroundedSample` is set.
  - One critically damped pelvis spring covers the crouch, the takeoff extension and the landing absorption, using omega = v / (e·d).
  - In flight the cycle waits and the root-jump reset is off.
  - Takeoff inertialization; after landing, translation inertialization of the feet and a blend of the gait pelvis.
  - Ungrounded flicker filter: a flight starts only after an airborne time of t = sqrt(2·0.05L/g).
- **Mantle:** `UHPAMantleQuery` (two probe passes on button press) and `MantleCycle` (root path, palms fixed, knee-first highest class, abort blend). The host API is in `docs/uhpa/notes/mantle.md`.
- **Backward walking:**
  - `GaitMath.Roll` with a backward weight: toe contact, heel off. `BackwardWeight` fades in between 120° and 180° of the walk-to-facing angle.
  - `TouchdownRoll` / `RollPivot` are shared by the ankle bound and the anticipation.
  - `SoleAlongChord` gives the leading and trailing sole ends.

## Critical Files

| File | Purpose | Relevance |
|------|---------|-----------|
| Packages/com.uhpa.animation/Runtime/Gait/GaitJump.cs | Jump layer | New |
| Packages/com.uhpa.animation/Runtime/Gait/MantleCycle.cs | Mantle cycle | New (subagent) |
| Packages/com.uhpa.animation/Runtime/Gait/UHPAMantleQuery.cs | Ledge query | New (subagent) |
| Packages/com.uhpa.animation/Tests/EditMode/JumpGaitTests.cs | Jump harness | Regression |
| Assets/UHPAPlayground/Runtime/Showcase/GaitShowcaseLoop.cs | Jump route (240 Hz table), mantle host | Showcase |
| Assets/UHPAPlayground/Runtime/Showcase/GaitShowcaseDirector.cs | 11 stations; mantle right of the grid, jumps left | Showcase |
| docs/uhpa/specs/jump.md | Jump spec and user decisions | Design |

## Key Patterns Discovered

- **Parallel subagents:**
  - Create the worktree from the repo parent: `herdr worktree create --branch feature/uhpa-<x> --base feature/uhpa-foundation --cwd "/Users/mike/Dark Fantasy"`.
  - Clone the Library: `cp -Rc <foundation>/Library <new>/Library`.
  - Brief the subagent with the files, what was already tried and the acceptance; tell it to keep shared-file edits additive.
  - Merge with conflicts resolved by hand.
- **Showcase metrics for jump and mantle:** root motion from the host dominates the hips peaks, so look at the inertialization first.

## Work Completed

## Tasks Finished

- [x] Jump spec with the user's decisions, jump layer, harness, showcase station; heights raised to 0.45 L / 0.5 L at the user's request.
- [x] Mantle spec decisions; the subagent's mantle implementation merged.
- [x] Backward walking meets the forward acceptance (subagent); station 7 is in the strict asserts.
- [x] Showcase stations 7–11 and navigation keys.
- [x] Roadmap: phase C vertical slice on Watcher.

## Files Modified

| File | Changes | Rationale |
|------|---------|-----------|
| Runtime Gait (GaitCycle, GaitPose, GaitMath, GaitFootPlanning, UHPAGaitData/Settings/Profile, PalmOrientation, UHPAGaitMotionSource) | Jump, mantle and backward hooks | Features |
| Showcase (Director, Loop, Camera, SceneSetup, TerrainShowcase.unity, MantleTower) | Stations 7–11 | User testing |
| docs (specs/jump.md, terrain-phase-b.md §6б, notes/mantle.md, gait-showcase.md, ROADMAP.md) | Design and decisions | Durable knowledge |

## Decisions Made

| Decision | Options Considered | Rationale |
|----------|-------------------|-----------|
| Jump takeoff: short delay of 0.12 s (user) | Instant | The crouch shows; feels weightier |
| Running jump: takeoff from one foot (user) | Always two feet | Natural |
| Mantle cap at shoulder height, 0.82 H (user) | 0.9 H | No hop |
| Mantle query on button press only (user) | Per-frame prompt | Cheaper; the prompt can come in phase C |
| Showcase jump heights 0.45 L / 0.5 L (user feedback) | 0.3 / 0.25 L | CMJ of untrained men is about 0.4 m |
| Jump layer as a gait output layer, like crawl | A new gait mode | Fewer conflicts; reuses the settle steps |

## Pending Work

## Immediate Next Steps

1. When the crawl and sideways subagents report, merge their branches (they started from 8ae96576 and 1eb973dc), run the suites, deploy and tell the user what to check.
2. Ask the user to review stations 10 (mantle) and 11 (jumps). The subagent left open questions: walls (the host stops 0.3 L short), timing deviations, lead leg always left.
3. Update `docs/uhpa/notes/phase-b-terrain.md` with the jump; write a jump note if needed.
4. Remaining phase B: landings and height change, step-to for rise above 0.45 L, obstacles, uneven ground, walls (§6a), `UHPATerrainFeedback`. Then phase C on Watcher.

## Blockers/Open Questions

- [ ] The user has not visually checked stations 7–11 yet.
- [ ] The mantle station resets by teleport after the rejected top cube. There is no descent.
- [ ] Mannequin hips peak on station 5: 35.9–37.2 g against a 35 g limit (known).

## Deferred Items

- A jump showcase case for walking off a ledge (only tested in the harness).
- Hard landings handing off to physics (phase C).
- Per-hero landing style.

## Context for Resuming Agent

## Important Context

- **Rules:**
  - Reply in Russian only, jargon explained in parentheses.
  - No videos; give the user exact steps.
  - Push only when asked: the user asked once today, at 3539a5ba.
- **Deploying:** `git merge --ff-only feature/uhpa-foundation` inside `feature-uhpa-healthy-lab`.
- **The user's editor recompiles only after Play stops.** `PlayModeReloadLock` once leaked (lock count 3). Fix it through MCP (`scratchpad/mcpcall.py`, `execute_code` with `action: execute`, `UnlockReloadAssemblies` while not playing).
- **Herdr worktrees exist** for mantle, backward-walk, crawl-terrain and sideways-stairs. Remove them after merge and push when no work remains.

## Assumptions Made

- The ballistic showcase host uses g = 9.81 and reports `LandingSeconds` analytically.
- The flight leg split of a quarter leg each way is a hypothesis.

## Potential Gotchas

- `TerrainShowcaseTests` now expects 33 bodies; stations at index 7 and above are logged only.
- Station 10 logs huge peaks in `TerrainShowcaseTests` because of the loop-restart teleport; `MantleShowcaseTests` holds the real acceptance.
- The scene-setup log message is printed before edits take effect; check the station count in the log after a rebuild.

## Environment State

## Tools/Services Used

- Unity 6000.5.10f1 batch mode, Herdr, MCP for Unity on HTTP 127.0.0.1:8080.

## Active Processes

- Background subagents: crawl-terrain and sideways-stairs. Plus the MCP and Herdr servers.

## Environment Variables

- UHPA_MCP_URL (name only).

## Related Resources

- docs/uhpa/specs/jump.md
- docs/uhpa/notes/mantle.md
- docs/uhpa/specs/terrain-phase-b.md
- docs/uhpa/gait-showcase.md
