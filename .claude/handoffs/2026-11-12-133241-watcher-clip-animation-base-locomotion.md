# Handoff: Watcher animation on motion-capture clips — base locomotion

## Session Metadata
- Created: 2026-11-12 13:32:41
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-vertical-slice
- Branch: feature/uhpa-vertical-slice
- Session duration: [estimate how long you worked]

### Recent Commits (for context)
  - 4ee24c94 feat(game): WatcherTerrainLab scene with every UHPA mechanic as a station
  - f4e181f1 feat(game): mantle, vault and UHPA jump on the context key (Space)
  - bae7d08d fix(game): keep the Watcher armature and gaze sane after a ragdoll hand-over
  - f4ca09ea feat(game): debug third-person view on F4 for judging poses
  - 22d2213e merge: bring the gait state shrink into the vertical slice

## Handoff Chain

- **Continues from**: [2026-11-10-054610-uhpa-contact-proportion-retarget.md](./2026-11-10-054610-uhpa-contact-proportion-retarget.md)
  - Previous title: UHPA source contact proportions — physical mantle incomplete
- **Supersedes**: [list any older handoffs this replaces, or "None"]

> Review the previous handoff for full context before filling this one.

## Current State Summary

On 2026-11-12 the owner asked to move the Watcher's body animation from the procedural systems (UHPA package and `ProceduralRig`) to motion-capture clips driven by one Animator Controller, with procedural motion only as thin layers. The first step is done and verified in `Assets/Game/Scenes/Tests/WatcherTerrainLab.unity`: stand, run (W) and sprint (W + Shift) play from clips, with starts and stops between them. Every other action still runs on the old systems. Nothing is committed; all changes are in the working tree of the worktree `/Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-vertical-slice` (branch `feature/uhpa-vertical-slice`), which is the project the owner has open in Unity. The owner was shown the action and clip table and asked to download clips and to answer three questions (see Blockers).

## Codebase Understanding

## Architecture Overview

- The Watcher model `Assets/Game/Art/Watcher/WatcherPlayer.fbx` is Humanoid with a valid Avatar. UHPA removes that Avatar from the visible Animator while it owns the pose (`UHPACharacter.OnEnable`), so clips cannot play on the visible Animator while UHPA runs.
- `WatcherClipAnimation` (on Player, execution order 110) therefore plays `Watcher.controller` on a hidden bones-only copy of the skeleton and copies local rotations and the hips position to the visible skeleton in LateUpdate with a weight. Order: UHPA bridge 50, ProceduralRig 100, clip blend 110, head look 120, camera 150, item layers 175+.
- Ownership rule: `WatcherClipAnimation.ClipsOwnPose`. Weight 1 only for a healthy grounded body, no crawl, no traversal, no leg loss, no pose fade, movement direction within 35 degrees of a clip direction, not turning in place. Otherwise the weight fades to 0 and the old system shows.
- `WatcherClipAnimationBuilder` (menu Dark Fantasy → Watcher → Build Clip Animation) sets clip import options, measures each loop's ground speed, and writes `Watcher.controller` and `WatcherMotionSet.asset`. Slots and accepted file names are in `Slots`.
- `WatcherFootPlanting` runs in `OnAnimatorIK` on the hidden skeleton: holds a planted ball of the foot in the world, presses it to the ground, lifts a foot that travels, steps when out of reach, drops the pelvis when a leg is too stretched.
- The playback rate of the movement loop is real speed divided by the blended clips' natural speed (`MatchedCycleRate`).

## Critical Files

| File | Purpose | Relevance |
|---|---|---|
| Assets/Game/Scripts/Locomotion/Clips/WatcherClipAnimation.cs | Clip skeleton, parameters, pose blend, ownership rule, knee limit | Core of the new system |
| Assets/Game/Scripts/Locomotion/Clips/WatcherFootPlanting.cs | Foot planting layer (humanoid IK pass) | Removes foot slide |
| Assets/Game/Scripts/Locomotion/Clips/WatcherMotionSet.cs | Clips and measured speeds | Written by the builder |
| Assets/Game/Editor/WatcherClipAnimationBuilder.cs | Builds controller and motion set, slot list | Run after adding clips |
| Assets/Game/Scripts/Locomotion/Diagnostics/WatcherMotionProbe.cs | Presses real keys, records bones and frames | Measuring tool and test driver |
| Assets/Game/Editor/Tests/WatcherClipLocomotionTests.cs | Rules, assets and the Play Mode check | Acceptance of base locomotion |
| docs/game-design/watcher-clip-animation.md | Status, action and clip table, measurements, open questions | Canonical document |

## Key Patterns Discovered

- Measure, then look: run `WatcherMotionProbe.Begin(dir, scenario, imageEvery, size, flatArena)` in Play Mode through Unity MCP `execute_code`, then build contact sheets from the PNG files and read them. Numbers alone missed bad poses before.
- Without image capture a probe run finishes in about a second because the frame time is fixed at 1/60 s.
- The lab's straight lane is only about 11 m; use `flatArena: true` for long runs.
- Saving the scene from Unity adds unrelated noise (URP light data, TextMeshPro hashes). The scene change was reduced by hand to the one added component.

## Work Completed

## Tasks Finished

- [x] Inventory of every Watcher action and its pose source (in the canonical document).
- [x] Exact Mixamo clip names researched from public catalogue dumps.
- [x] Controller, motion set, clip component, foot planting, knee limit.
- [x] Component added to Player in WatcherTerrainLab; `WatcherTerrainLabSetup` keeps it on rebuild.
- [x] `PlayerZombieMover.MoveInput` added so the stop blend starts when the keys are released.
- [x] Tests: `WatcherClipLocomotionTests` 5/5; all eleven Watcher test classes together 93/93 (EditMode assembly, run through Unity MCP in the open editor).
- [x] "Communicating clearly" section added to CLAUDE.md in the main checkout and in this worktree.

## Files Modified

| File | Changes | Rationale |
|------|---------|-----------|
| Assets/Game/Art/Wayfinding/SignFont.asset | [describe changes] | [why changed] |
| Assets/Game/Art/Watcher/Motion/Running.fbx.meta | [describe changes] | [why changed] |
| docs/game-design/decisions.md | [describe changes] | [why changed] |
| docs/game-design/README.md | [describe changes] | [why changed] |
| Assets/Game/Scenes/Tests/WatcherTerrainLab.unity | [describe changes] | [why changed] |
| Assets/Game/Art/Wayfinding/FarmFont.asset | [describe changes] | [why changed] |
| Assets/Game/Art/Watcher/Motion/FastRun.fbx.meta | [describe changes] | [why changed] |
| Assets/Game/Art/Watcher/Motion/Walking.fbx.meta | [describe changes] | [why changed] |
| CLAUDE.md | [describe changes] | [why changed] |
| Assets/Game/Scripts/Locomotion/PlayerZombieMover.cs | [describe changes] | [why changed] |
| ... and 1 more files | | |

## Decisions Made

| Decision | Options Considered | Rationale |
|---|---|---|
| Clips run on a hidden copy of the skeleton, blended by weight | Controller on the visible Animator with ownership switching | UHPA detaches the Avatar; the copy lets migrated and not yet migrated actions coexist and cross-fade |
| Foot planting uses the Animator IK pass, not Animation Rigging | Stock TwoBoneIK constraint; custom constraint job | Stock constraints read targets before the clip pose of the frame exists: one frame late, about 11 cm at a sprint. Disclosed to the owner as a deviation from the requested package |
| Blend tree parameter is real speed in m/s; clip speeds are measured | Normalised gait parameter | The owner asked for speed-driven blending; matches feet to ground |
| Player speeds unchanged | Lower walk to human pace | A gameplay number; asked the owner instead |
| Uncovered directions and standing turns stay procedural for now | Play forward clips sideways | No strafe, backward or turn clips yet; code must not replace clips |

## Pending Work

## Immediate Next Steps

1. When the owner has put new clips into `Assets/Game/Art/Watcher/Motion/`, run Dark Fantasy → Watcher → Build Clip Animation, then verify the 2D blend tree path (strafe and backward) with the probe and contact sheets. That path has not run yet.
2. Add turn-in-place states to the controller when the turn clips arrive, then remove the standing-turn hand-off in `OwnsPoseNow`.
3. Migrate the next actions in the order of the table in the canonical document: jump and fall, then mantle and vault with `Animator.MatchTarget`, then crawl, items, leg loss.

## Blockers/Open Questions

- [ ] Clips to download (owner): Breathing Idle, Walking Backwards, Running Backward, Left/Right Strafe Walking, Left/Right Strafe, Standing Turn 90 Left/Right.
- [ ] Speeds: W gives 4.1 m/s, which is a run for this body; the Walking clip (1.3 m/s) shows only in transitions. Proposal, not accepted: walk about 1.6 m/s.
- [ ] Keep the borrowed "Zombie Idle" as the character's style or replace it.
- [ ] Keep the built-in IK pass for feet or port to an Animation Rigging custom constraint.
- [ ] Commit and branch: not requested yet.

## Deferred Items

- Slopes and stairs under the clip pose: the foot layer has one ground height under the body; per-foot ground probes are not written yet.
- Start and stop clips; a stop from sprint still slides up to 4.5 cm.
- Removing UHPA and `ProceduralRig` from the Watcher: only after every action has clips.

## Context for Resuming Agent

## Important Context

- Work in the worktree `/Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-vertical-slice`; the main checkout `/Users/mike/Dark Fantasy` is stale. Unity MCP is connected to this worktree. If Unity MCP is not connected, stop and tell the owner.
- The owner's rules for this task: scope is the Watcher only; no rendering changes; missing clips are never replaced by code; verify by frames and by tests; write to the owner in Russian, in short plain sentences, with terms explained.
- The old systems must keep working until their action is migrated: Space (jump, mantle, vault), Ctrl crawl, K/L/F9 leg loss, items on E.
- Do not call `AssetDatabase.SaveAssets()` from tools: it wrote an unrelated dirty torch prefab once; the builder now saves only its two assets.

## Assumptions Made

- Clip ground speed for in-place clips is estimated from planted ankles (within 3 % on the one clip that has root travel).
- Knee limit 32 degrees and all foot planting numbers are engineering defaults, not tuned by the owner.

## Potential Gotchas

- Editing a script while a test job runs triggers a domain reload that kills the job; the MCP then reports `tests_running` forever. Clear it with `MCPForUnity.Editor.Services.TestJobManager.ClearStuckJob()` through `execute_code`.
- `WatcherFootPlanting` calibrates on the first evaluated frame and needs the hidden skeleton to start in the rest pose.
- A teleport must release the held feet; `WatcherClipAnimation` does this for moves over 1.5 m per frame.
- The first-person camera does not follow the head bone in this scene (eye position is constant relative to the root), in the old and the new system alike.

## Environment State

## Tools/Services Used

- Unity 6000.5.10f1 open on the worktree; Unity MCP (`execute_code`, `run_tests`, `manage_editor`); Python 3 with Pillow for contact sheets.

## Active Processes

- None owned by this session.

## Environment Variables

- None used.

## Related Resources

- docs/game-design/watcher-clip-animation.md
- docs/game-design/decisions.md (entry of 2026-11-12)
- docs/uhpa/notes/phase-c-vertical-slice.md
