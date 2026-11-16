# Handoff: UHPA phases B and C — completion pass

## Session Metadata

- Created: 2026-11-10 17:18
- Project: /Users/mike/Dark Fantasy (main checkout on stale `procedural-locomotion`; all UHPA work lives in Herdr worktrees under `/Users/mike/.herdr/worktrees/Dark Fantasy/`)
- Branch: procedural-locomotion (main checkout untouched)
- Session duration: one day, orchestrated by Fable 5.2 with Sonnet subagents

## Handoff Chain

- Continues from the worktree handoffs `feature-uhpa-stepover-v2/.claude/handoffs/2026-11-10-024727-uhpa-stepover-v2.md` and `feature-uhpa-mantle-ref/.claude/handoffs/2026-11-10-054610-uhpa-contact-proportion-retarget.md` (both superseded for status).
- Supersedes: their "next steps" sections.

## Current State Summary

Updated 2026-11-11. The user viewed and accepted step-over v2, the mantle and the phase C slice ("all accepted"), then asked for merges, a push and the other developers' work pulled locally. Post-acceptance review ran on all three branches. Step-over v2 and the mantle are merged into `feature/uhpa-foundation` (c719702c); the foundation is merged into `feature/uhpa-vertical-slice` (681d6216), which also contains origin/main and is the integrated branch. All four feature branches are pushed. Local `main` and the main checkout (`procedural-locomotion`) are fast-forwarded to their remotes. Nothing is merged into `main`.

Follow-up on 2026-11-11 (user: do not merge into `main` yet, fix what surfaced): `UHPAGaitState` shrunk from 14,056 to 9,472 bytes (foundation 08502571) — the mantle plan is held once by the host (`UHPAGaitMotionSource.MantlePlan`) and passed into `GaitCycle.Step`, and the previous input is stored as `UHPAGaitPreviousInput` without the plan. Leg-loss review items fixed on the slice (055e3c76): debug keys only in editor/development builds, pose fade survives early loss, `OnDisable` cleanup, F9 stands a dead ragdoll up in any stage. Both pushed.

Validation on the integrated slice branch after the follow-up: EditMode 1755/1757 (two `ArtifactInputTests` that also fail on pure origin/main), PlayMode 320/322 (known zombie crawl test and the known Watcher `MantleReferenceCollisionTests`).

Review outcome: slice — fixed a stuck ragdoll when K is pressed again after a leg loss (1a05c303, regression test added); step-over — dead code removed (4bc14aac); mantle — pose-cache sweep test added (ee029066).

## Codebase Understanding

## Architecture Overview

- New runtime: `Packages/com.uhpa.animation` (Playables + Burst; `Runtime/Gait/*`). Hosts feed `UHPAGaitInput` through `UHPATerrainProbes` + one shared `UHPASurfaceQueryBatch` (Clear → Collect → Schedule/Complete → Fill → SetInput).
- Game bridge for the Watcher hero: `Assets/Game/Scripts/Locomotion/WatcherUhpaLocomotion.cs`; leg loss entry `WatcherLegLoss.cs` (`LoseLeg(side)` / `RestoreLegs()`); fall uses the game `ZombieRagdoll` at the normal physics rate, then `HandOverToLocomotion` straight into UHPA crawl.
- Damage code in `Runtime/Locomotion`, `Transitions`, `Physics`, `Recovery` is the OLD first-cycle pipeline (1 ms physics); not used by the slice.

## Critical Files

| File | Purpose | Relevance |
|---|---|---|
| docs/uhpa/ROADMAP.md | Phase table A–I | Integration paragraph is stale: the snapshot merge happened 2026-11-07 |
| docs/uhpa/notes/phase-c-vertical-slice.md (vertical-slice worktree) | Slice status, manual test | Current for phase C |
| docs/uhpa/specs/climb.md (mantle-ref worktree) | Mantle sources, rejected attempts | Current for mantle |
| docs/uhpa/specs/terrain-phase-b.md (stepover-v2 worktree) | Step-over v2 spec and results | Current for step-over |

## Key Patterns Discovered

- Film-and-look loop: temporary `Zz*` PlayMode film test + contact sheets, never committed. Numeric tests alone repeatedly passed motion that looked wrong.
- Subagents converge on timing/retiming changes and stall on changes needing new structure (knee pole schedule, arm-reach limit in `FitContactHeight`).

## Work Completed

## Tasks Finished

- Step-over v2 (`feature/uhpa-stepover-v2`, commits aefd2e45, 174cd7aa, 143d14b3): zero foot/shin/thigh penetration for 3 rigs × 3 modes; crossing of a 0.5 L box 2.9 s → 1.7 s; UHPA EditMode 794/794; PlayMode 320/321 (known zombie crawl test).
- Mantle (`feature/uhpa-mantle-ref`, commits 32861f42, cec14638, f23f9865): low ledge accepted by lead from sheets; Watcher passes `MantleShowcaseTests`; mantle EditMode 144/144, UHPA EditMode 674/674.
- Phase C slice (`feature/uhpa-vertical-slice`, created via Herdr from `feature/uhpa-foundation`; commits 8a4c69a8 merge of origin/main, 4a5e0fc4 stealth crawl, 10c314b5 leg loss chain): EditMode 1503/1505 (two `ArtifactInputTests` also fail on pure origin/main), PlayMode 311/312.

## Files Modified

| File | Changes | Rationale |
|---|---|---|
| (stepover-v2) Runtime/Gait/GaitObstacle*.cs | Lookahead 2.25 L, linear paired root progress, roll minimum time from summed costs | Remove mid-swing jumps and the 1 s root stall |
| (mantle-ref) Runtime/Gait/MantleReference.cs | Trunk opening, low-ledge trunk from HOLD I1, timetable, palm clearance, earlier hand flattening | Human posture, no hand/leg clipping on low/mid |
| (vertical-slice) Assets/Game/Scripts/Locomotion/* , Runtime/Gait/CrawlCycle.cs | UHPA crawl in game, missing-leg crawl, ragdoll hand-over | Phase C deliverables |

## Decisions Made

| Decision | Options Considered | Rationale |
|---|---|---|
| Watcher is the acceptance body; zombie failures logged, not asserted | Keep three-body strictness | User direction 2026-11-07: zombie likely dropped |
| Fall via game `ZombieRagdoll` at 0.02 s | Port old 1 ms / 96-iteration rig | Only fall proven at the normal physics rate |
| Item drops in the frame of leg loss, two-handed too | Drop after the fall | Order is written in the roadmap row |
| Stop mantle polish after three passes | Fourth pass | Passes 2–3 did not move the high ledge; needs structural change |

## Pending Work

## Immediate Next Steps

1. Ask the user whether to merge `feature/uhpa-vertical-slice` into `main` (not authorized yet; `main` is the team branch).
2. Ask whether the legacy `ZombieRagdoll` K key (ragdoll toggle, R to rise) should also be hidden in release builds.
3. Start phase D (damage combinations) or the deferred phase B polish, per the user's choice.

## Blockers/Open Questions

- [x] High ledge mantle: accepted by the user as is on 2026-11-11; remains a known limitation.
- [x] Step-over: looser roll-rate test bound (2× of 240°/s) was disclosed to the user and accepted with the feature on 2026-11-11.
- [ ] `MantleReferenceCollisionTests` fails for Watcher: cube0 right ankle 49.4° vs 40°, cube1 left shin 0.0097 L, cube2 hand 0.030 L.

## Deferred Items

- Step-over: tempo target 1.0–1.3 s, trail-leg shape, apex hold, run-style crossing, stop-step retarget.
- Slice: leg-aware ragdoll, get-up animation from prone/supine, knee depth calibration bias (~0.017 m), both legs lost, networking.

## Context for Resuming Agent

## Important Context

- Subagents: Sonnet for implementation, Haiku for cheap read-only work, via the Agent tool; never Opus/Fable subagents; Codex is out until the user says otherwise.
- The user's Unity editor is open on `feature-uhpa-healthy-lab` with uncommitted mantle edits — do not touch that worktree. Batch-mode tests are blocked on any worktree the user has open in the editor.
- Never push or merge into `main` without the user's word. Branch names are `feature/<name>`, created through `herdr worktree create` (start `herdr server` first if it is not running).
- All user-facing text in Russian; call the user as soon as something is testable by hand, with exact open-and-check steps.

## Assumptions Made

- Balance numbers (crawl speed factors 0.7, settle thresholds, 0.7 s pose fade, obstacle toe clearance 0.14 L) are hypotheses until playtested.

## Potential Gotchas

- `UHPAGaitState` is 9,472 bytes; Mono aborts the editor when a struct of 10,000 bytes or more is copied by value. `GaitStateCopyBudgetTests` guards the size and by-value sites. Any new field in `UHPAGaitInput` must also be added to `UHPAGaitPreviousInput` (`From`/`ToInput`); `UHPAGaitInputLayoutTests` fails otherwise.
- Slice review left unfixed (need a product call): debug keys K/L/F9 work in release builds; no pose fade if the leg is lost before UHPA is acquired; `WatcherLegLoss` has no `OnDisable` cleanup.
- `Assets/Game` has no asmdef, so game scene tests live in the EditMode assembly and use `EnterPlayMode`.
- Contact-sheet scratch folders are session-temporary and will disappear.

## Environment State

## Tools/Services Used

- Unity 6000.5.10f1 in batch mode per worktree; ffmpeg and Pillow for contact sheets; Herdr for worktrees.

## Active Processes

- None owned by this session. Herdr server was started for worktree creation.

## Environment Variables

- UHPA_OBSTACLE_FILM, UHPA_MANTLE_FILM (names only; used by temporary film tests).

## Related Resources

- docs/uhpa/ROADMAP.md
- docs/game-design/stealth.md

## Update 2026-11-12: slice terrain lab

- `feature/uhpa-vertical-slice` = `feature/uhpa-slice-terrain` = 4ee24c94, both pushed. Not merged into `main` (user said not yet).
- Added: F4 debug third-person view (own second camera); fix for camera/armature after ragdoll hand-over + F9 (bae7d08d); Space as context action (`WatcherTraversal.Choose`: mantle → vault → jump); scene `Assets/Game/Scenes/Tests/WatcherTerrainLab.unity` (menu Dark Fantasy → Watcher → Build Terrain Lab), F1 help.
- Validation (subagent, same commit): EditMode 1789/1791 (two known `ArtifactInputTests`), PlayMode 320/322 (two known showcase tests). I reviewed the diff and contact sheets; nobody has played it by hand yet.
- Open questions for the user: Space mapping (proposal only); game jump ≈1.35 L vs showcase 0.45–0.5 L; UHPA pose when walking off an edge; legacy K key in release.
- Known limits: vault needs the press 3–5 m before the wall, approach speed capped at 4.2 m/s; game walk 4.1 m/s vs showcase 3.03.
