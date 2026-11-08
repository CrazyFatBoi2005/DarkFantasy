# Handoff: UHPA terrain phase B — slopes and stairs (Watcher), terrain showcase

## Session Metadata
- Created: 2026-11-08 03:39:53
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/codex-uhpa-foundation
- Branch: feature/uhpa-foundation
- Session duration: about 10 hours overnight (the user said "work until I write 'я тут'")

### Recent Commits (for context)
  - d8cee425 docs(uhpa): terrain phase B implementation note and showcase section
  - 6f4491c7 feat(uhpa): saved terrain showcase scene
  - fc464af0 fix(uhpa): terrain acceptance green on real rigs
  - 3325d532 wip(uhpa): terrain showcase and stair landing fixes from real-rig measurements
  - 8680148a fix(uhpa): slopes no longer read as stairs; ankle dorsiflexion limit
  - 5d5260b1 feat(uhpa): stair descent clearance over nosings

## Handoff Chain

- **Continues from**: [2026-11-07-223832-uhpa-watcher-run-crawl-smoothing.md](./2026-11-07-223832-uhpa-watcher-run-crawl-smoothing.md)
  - Previous title: UHPA — Watcher run/walk pelvis, crawl smoothing, knee front fix
- **Supersedes**: None. The previous handoff still covers run, crawl, turn and the Tab panel.

> Review the previous handoff for full context before filling this one.

## Current State Summary

**Update 05:25.** Added since the first version of this handoff:
- package `UHPATerrainProbes`, so any hero can get terrain;
- cross slopes with foot inversion/eversion limits (35°/15° AAOS), showcase station 6;
- smoother swings — the landing-hit plane is no longer applied to terrain swings, 45° edge windows, lowering rate limit, stale-hit height hold, landing-surface clearance; foot peaks 450 → 113 g;
- the settle-step snap fix when a turn or walk starts (`ContinueOpenSwing`);
- pelvis critically damped spring (`PelvisSmoothingHalfLife` 0.05 s, fades out when running); hips peaks 38 → 27 g on stairs, 2–7 g on flat.

**Update 06:10.** Horizontal inertialization of landing re-plans for flat hosts (offset faded by touchdown; not for terrain hosts). Main gait showcase: hips far smoother on all moving stations; foot peaks forward-back 162 → 96 g, sideways 58 → 33 g. Pre-existing, not tonight's: first-step liftoff on start-stop (≤ 170 g); planted-toe snap on an instantaneous stop (412 g, synthetic).
Suites: EditMode 381/381, PlayMode 297/298 (zombie only). Open: an early-swing vertical jerk of ~110 g on high stairs, when a riser stands right before the toe at liftoff. Two attempts were reverted for no measured gain: a lift-first horizontal delay and a rate-limited anticipation lift. The source is elsewhere; instrument it per stage next time.

Terrain phase B (spec `docs/uhpa/specs/terrain-phase-b.md`) is implemented for slopes up to 30° and stairs (one tread per step, ascent and descent). The new terrain showcase scene puts Watcher, the mannequin and a slower Watcher on each station and feeds batched physics probes.

Measured state:
- **Terrain showcase test:** 15 bodies, no gait reset, every sole point within 0.003 L of the course (worst 0.0006 L), ankles ≤ 45.0°.
- **Headless harness:** 10/10.
- **Full suites:** EditMode 377/377, PlayMode 297/298. The only failure is the known zombie crawl knee showcase test (zombie deprioritised).

All work is committed on `feature/uhpa-foundation` and fast-forwarded into the `feature-uhpa-healthy-lab` worktree (the user's open Unity project). It has **not been visually checked by the user yet**; the user was asleep and asked to be shown things when they write "я тут".

## Codebase Understanding

## Architecture Overview

- The gait core (`Packages/com.uhpa.animation/Runtime/Gait`) is host-agnostic: the host supplies `UHPAGaitInput` with ground hits, swing profiles and landing heel/toe hits.
- `GaitCycle.Step` integrates at 240 Hz sub-steps interpolated between host frames. Per-frame probe data must act once per frame: heel/toe hits are invalidated for sub-steps after the first.
- **Probing currently lives in the playground host** (`GaitShowcaseLoop.CollectTerrain/FeedTerrain`), not in the package. This is the universality gap the user asked about.

## Critical Files

| File | Purpose | Relevance |
|------|---------|-----------|
| Packages/com.uhpa.animation/Runtime/Gait/GaitFootPlanning.cs | ObstacleLift (edge-bounded swing lift), UpdateLandingShift, frozen-target nudge, LiftoffSurfaceEnd | Core stair logic |
| Packages/com.uhpa.animation/Runtime/Gait/GaitCycle.cs | DetectStairs (level tread before riser; max tread estimate), LandingSolePoints (+0.005 L), UpdateRoll ankle limit, sub-step probe invalidation | Core |
| Packages/com.uhpa.animation/Runtime/Gait/GaitPose.cs | Lower-foot pelvis; liftoff-surface clearance in FootOutput | Pose |
| Packages/com.uhpa.animation/Runtime/Gait/GaitMath.cs | AnkleDorsiflexion (anatomical neutral) | Ankle metric |
| Packages/com.uhpa.animation/Tests/EditMode/TerrainGaitTests.cs | Headless harness with shared AssertTerrain | Regression |
| Assets/UHPAPlayground/Runtime/Showcase/TerrainCourse.cs | Analytic course (same as harness) | Showcase geometry |
| Assets/UHPAPlayground/Runtime/Showcase/GaitShowcaseDirector.cs | Terrain mode: stations, colliders, one batch per frame | Showcase |
| Assets/UHPAPlayground/Runtime/Showcase/GaitShowcaseLoop.cs | Kinematic route, CollectTerrain/FeedTerrain probes | Showcase host (to move into the package) |
| Assets/UHPAPlayground/Tests/PlayMode/Showcase/TerrainShowcaseTests.cs | Real-rig acceptance | Regression |
| docs/uhpa/notes/phase-b-terrain.md | Implementation note with measurements and open items | Canonical summary |

## Key Patterns Discovered

- The headless harness (test rig, analytic probes) missed real-rig defects: stride ratchet, sub-step re-application, tread-sized margins, a non-neutral bind ankle. Always measure on the terrain showcase with Watcher and the mannequin too.
- Measurement workflow: a scratchpad script `both.sh` runs the harness plus the showcase test with asserts disabled and prints a per-body summary. Recreate it if needed: run both test filters, temporarily insert `continue;` before the final asserts, then print the `[TerrainShowcase]` log lines.

## Work Completed

## Tasks Finished

- [x] Stair descent: the heel clears the nosings.
- [x] Slopes no longer misread as stairs. This was a gait reset loop on every slope ≥ 10°; the old slope tests passed vacuously.
- [x] Ankle dorsiflexion limit of 40° with a Tab slider; heel rise on steep terrain.
- [x] Terrain showcase scene and real-rig PlayMode acceptance test.
- [x] Real-rig stair fixes: tread estimate, sub-step probes, margins, edge-bounded lift, liftoff-surface clearance, shift tolerance.
- [x] Docs: the implementation note and the showcase section.

## Files Modified

| File | Changes | Rationale |
|------|---------|-----------|
| Gait runtime (5 files) | See the critical files | Terrain spec §1–§5 |
| UHPAGaitSettings/Profile | AnkleDorsiflexionDegrees | Ankle range |
| Showcase runtime and editor | Terrain mode, menu `UHPA/Playground/Open Terrain Showcase` | Spec §8 |
| Assets/UHPAPlayground/Scenes/TerrainShowcase.unity | New saved scene | User testing |

## Decisions Made

| Decision | Options Considered | Rationale |
|----------|-------------------|-----------|
| Ankle limit 40° | Spec hypothesis 20°; 40° | Bennell 1998 lunge norm; Robbins/Grimmitt/Hoogkamer, mean peak on a 30° incline ≈ 40° |
| Ankle neutral = shin perpendicular to the flat sole | Bind pose | Lab bodies stand with bent ankles in bind; skeleton-agnostic |
| Heel rise at 3× the phase roll rate | Hard bound; 1× slew | A hard bound chattered and broke arm/leg antiphase; 1× lagged 8–15° on stairs |
| Kinematic root in the showcase | CharacterController with a ramp | The CC bounces on descents; the kinematic root follows the same course as the harness |
| Courses sized by the Watcher leg | Longest leg | Watcher is the hero; the spec's one-tread-per-step rule holds up to 0.45 of the stepping leg |

## Pending Work

## Immediate Next Steps

1. When the user writes "я тут": ask them to open the terrain showcase (path in Important Context), press Play, keys 1–5, Tab. Collect feedback in Russian, no videos.
2. DONE: `UHPATerrainProbes` (package). Next on smoothness: find the ~110 g early-swing jerk on high stairs; look outside ObstacleLift (FootOutput holds, LimitLandingReach, retarget).
3. Remaining spec items: downhill run → walk (§4), landing/height change (§5), step-to gait for rise > 0.45 L (§5), `UHPATerrainFeedback` (§7). Across-slope is done.

## Blockers/Open Questions

- [ ] Visual acceptance by the user is pending. Smoothness of the near-vertical stair step-down (edge lift released within 0.005 L) is unverified by eye.
- [ ] Engineering thresholds (0.002 L shift, 0.005 L margin and release, quarter-foot shift, 3× catch-up) are ours, not published values. Validate them on other models.

## Deferred Items

- Zombie crawl knee showcase test (zombie likely dropped by the CEO).
- Inertialization layer, justified slide threshold, constants cleanup, GaitCycle Burst job, turn polish (from the previous handoff).

## Context for Resuming Agent

## Important Context

- Reply to the user **only in Russian**, explain jargon in parentheses, never send videos, verify with measurements only, then call them with exact steps.
- The user's open Unity project is `/Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-healthy-lab`. Deploy with `git merge --ff-only feature/uhpa-foundation` there. Leave its local `ProjectSettings.asset` change alone.
- Terrain showcase: menu **UHPA → Playground → Open Terrain Showcase**, or open `Assets/UHPAPlayground/Scenes/TerrainShowcase.unity`. Stations: 1–3 slopes 10/20/30°, 4 low stairs (rise 0.25 L), 5 high stairs (0.4 L). Lanes: Watcher, mannequin, Watcher ×0.6.
- The user challenged the principles (universal engine, easy hero onboarding, best practice). They were told honestly that probing is still in the showcase host and will move into the package next, and that some thresholds are engineering choices.

## Assumptions Made

- World Y is up for swing profile heights.
- The flat foot orientation is `EndRotationInRoot`, as for all foot placement.

## Potential Gotchas

- Batch Unity runs modify `ProjectSettings/ProjectSettings.asset` and `output/uhpa/latest-matrix.txt`; restore them with git checkout.
- PlayMode runs create untracked `Assets/UHPAPlayground/Tests/Generated/HealthyRunnerContext N.unity`. Delete **only untracked** ones (`git status` `??`): numbers 1–33 are tracked, and a glob once deleted them.
- `GaitMath` is ambiguous in test code (`UHPA.Gait` vs `UHPA.Locomotion`); qualify it.
- `GaitShowcaseSceneSetup.BuildScene(bool)` is looked up by reflection in tests; keep that overload.

## Environment State

## Tools/Services Used

- Unity 6000.5.10f1 batch mode (`-runTests`, `-executeMethod`), Herdr worktrees, MCP for Unity (HTTP 127.0.0.1:8080, background process).

## Active Processes

- Background MCP for Unity server and the Herdr server started earlier in the session.

## Environment Variables

- UHPA_MCP_URL (name only).

## Related Resources

- docs/uhpa/notes/phase-b-terrain.md
- docs/uhpa/specs/terrain-phase-b.md
- docs/uhpa/gait-showcase.md
