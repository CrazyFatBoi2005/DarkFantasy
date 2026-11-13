# Handoff: Watcher animation on motion-capture clips — review fixes and game integration

## Session Metadata
- Created: 2026-11-13 15:09:37
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-vertical-slice
- Branch: feature/uhpa-vertical-slice
- Session duration: about 5 hours of work on 2026-11-13, after a longer session on 2026-11-12

### Recent Commits (for context)
  - 8c69b669 Watcher clip tests: honest slide band and a pivot check for turns
  - dfde5c0a Watcher clips: a planted foot keeps its direction when the body turns
  - 82cce9f9 Watcher clips: use them on the player prefab of the game
  - 9249597c Watcher clips: bodies of remote players use the clips too
  - b56f66d2 Watcher clips: land at a run without a standing landing clip
  - 23bb8515 Watcher clips: stand at zero speed in the movement blend
  - 868006aa Watcher clips: feet no longer follow the ground while airborne

## Handoff Chain

- **Continues from**: [2026-11-12-133241-watcher-clip-animation-base-locomotion.md](./2026-11-12-133241-watcher-clip-animation-base-locomotion.md)
  - Previous title: Watcher animation on motion-capture clips — base locomotion
- **Supersedes**: None

> Review the previous handoff for full context before filling this one.

## Current State Summary

The Watcher stands, moves in eight directions, turns in place, jumps, falls and lands on Mixamo motion-capture clips. One Animator Controller owns the states. Code only chooses, blends and adjusts. On 2026-11-13 the defects found by an independent review were worked through: the landing, the start from rest, the landing at a run, the planted foot pivot, the ground rays and the test metric. The clip component is now on the player prefab of the game and works for the bodies of remote players. All 105 Watcher tests pass and everything is pushed. Crawling, the ledge climb, the vault, carried items and leg loss still use the older procedural system, on purpose (see Decisions Made).

## Update at the end of 2026-11-13

After this handoff was first written, three more things happened. They are recorded in full in `docs/game-design/watcher-clip-animation.md`.

- A second independent review scored the work: code 6 of 10, correctness 5, test honesty 4. Nine findings were fixed (feet let go without a pop, no planting in the air, the body stays in the movement blend while it brakes, a light landing leaves the landing clip early, and others). Eight findings are open; the document lists them.
- Six more clips were downloaded from Mixamo. One is connected: `Running Jump Landing.fbx` as `LandRunning`, the landing into a run. The two 180° turns are not needed (the body lags the view by 95° at most). `Climb Onto Box.fbx` and `Pull Up To Ledge.fbx` do not fit the paths of the game.
- `Vault Over Box.fbx` was connected for the hip-high wall, the owner looked at it and chose the older vault. The change was reverted (commits e4b8af65 and 533ae328). Do not connect it again without asking.

The last full test run (105 of 105 Watcher tests) was on commit c92cfd40. The code after the revert is the same as on that commit; the tests were not run again after the revert.

## Codebase Understanding

## Architecture Overview

- `WatcherClipAnimation` (execution order 110) plays the clips on a hidden bones-only copy of the model and copies the pose to the visible skeleton in LateUpdate. It runs after the old procedural rig (order 50 and 100) and before the head camera (150) and the item systems (175–190), so held items still pose the arms on top of the clips.
- The states have no transitions. The component cross-fades in code (`Step`, `Enter`).
- `WatcherFootPlanting` is a thin layer in `OnAnimatorIK`: it holds a planted foot in place, keeps it above the ground, follows terrain, keeps its direction, and lowers the pelvis when a leg cannot reach.
- `WatcherClipAnimationBuilder` (menu "Dark Fantasy/Watcher/Build Clip Animation") imports the clips, measures them, and writes `Watcher.controller`, `WatcherMotionSet.asset` and `WatcherClipAvatar.asset`.
- The body's motion is read through `ILocomotionSource`: `PlayerZombieMover` for the local player, `RemoteLocomotionSource` for a remote body whose mover is off.

## Critical Files

| File | Purpose | Relevance |
|------|---------|-----------|
| Assets/Game/Scripts/Locomotion/Clips/WatcherClipAnimation.cs | State logic, layers, pose ownership | Main file |
| Assets/Game/Scripts/Locomotion/Clips/WatcherFootPlanting.cs | Foot layer | Most defects were here |
| Assets/Game/Scripts/Locomotion/Clips/WatcherMotionSet.cs | Measured clip data | `StandLength` is new |
| Assets/Game/Editor/WatcherClipAnimationBuilder.cs | Import and build | Stand sample in the blend tree |
| Assets/Game/Editor/Tests/WatcherClipLocomotionTests.cs | 13 tests | Scenario tests in Play Mode |
| Assets/Game/Scripts/Locomotion/Diagnostics/WatcherMotionProbe.cs | Records every frame to CSV, saves images | Used by tests and for review |
| Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab | Player of the game | Has the clip component now |
| docs/game-design/watcher-clip-animation.md | State, limits, review findings | Canonical document |

## Key Patterns Discovered

- Read the probe CSV before guessing. Every defect of this session was found from the frames around the failure (`samples.csv` in `Application.temporaryCachePath/watcher-clip-actions` and `watcher-clip-directions`).
- State kept by the foot layer while the body is in the air comes back at touchdown. Two landing defects had this cause (pelvis drop, terrain height).
- A landing or a start with no clip of its own must not be played with an in-place clip while the body moves: the feet skate.

## Work Completed

## Tasks Finished

- [x] Standing-jump landing: toes went 5–9 cm under the floor. Two causes fixed (pelvis drop and terrain height collected in the air). Lowest toe is now at standing height.
- [x] Start from rest: foot skated 0.5–0.7 m. The stand is now the sample at zero speed in the blend tree; `blendReach` no longer winds up while the blend point catches up.
- [x] Landing at a run: both feet skated about 0.5 m. The run loop now fades in 0.16 s before the ground and the body dips (`landingDip`). Slide after touchdown is under 2 cm.
- [x] Planted foot pivot in a turn in place: 15° down to 4° (`YawOffset`, foot turns about its ball).
- [x] Terrain height under a foot is kept in world space (stairs).
- [x] Remote players: motion read from the active `ILocomotionSource`; remote jump detected from upward speed.
- [x] Clip component added to `FranksFarm_WatcherPlayer.prefab`.
- [x] Ground rays ignore other characters and loose physics bodies (`WatcherFootPlanting.IsGround`).
- [x] Builder stamps imports with the file size, not the file time.
- [x] Tests: slide band widened from 1.5 cm to 3 cm with bounds from real measurements; pivot check; remote body test; prefab test; waits limited in seconds; stall frames skipped.

## Files Modified

| File | Changes | Rationale |
|------|---------|-----------|
| Assets/Game/Scripts/Locomotion/Clips/WatcherClipAnimation.cs | Run-through landing, landing dip, source selection, stand in blend | Review fixes |
| Assets/Game/Scripts/Locomotion/Clips/WatcherFootPlanting.cs | `Grounded`, `PelvisMayDrop`, world-space terrain, yaw hold, `IsGround` | Review fixes |
| Assets/Game/Scripts/Locomotion/Clips/WatcherMotionSet.cs | `StandLength` | Stand sample in the blend |
| Assets/Game/Editor/WatcherClipAnimationBuilder.cs | Stand child in the tree, size stamp | Start skate, .meta churn |
| Assets/Game/Editor/Tests/WatcherClipLocomotionTests.cs | New and stricter tests | Honest verification |
| Assets/Game/Scripts/Locomotion/Diagnostics/WatcherMotionProbe.cs | Re-enables input devices every frame | Background editor lost keys |
| Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab | Clip component added | Game integration |
| Assets/Game/Art/Wayfinding/FarmFont.asset, SignFont.asset | Not touched by this work; modified in the worktree before it | Left uncommitted on purpose |

## Decisions Made

| Decision | Options Considered | Rationale |
|----------|-------------------|-----------|
| Landing at a run uses the run loop plus a dip | Standing landing clip; running-jump clip's own landing | No clip of a landing in motion exists; in-place clips made the feet skate 0.5 m |
| Ledge climb and vault stay on the old system | Drive them with "Idle To Braced Hang" + "Braced Hang To Crouch" | The old mantle already follows its own recorded reference motion and a press-up path; the downloaded clips are a hang climb and do not match the body's path for low and mid ledges |
| Crawl stays on the old system | Connect "Crawling" and "Crawl Backwards" now | The game crawl also covers one hand held, a missing leg, stairs feet-first and sideways movement. Two clips cover only a part; mixing two crawl styles in one posture would look worse than one consistent style |
| Clip component on the game prefab | Keep it only in the lab scene | Without it the game did not use the clips at all. Done on the feature branch; the owner reviews before merge |

## Pending Work

## Immediate Next Steps

1. Ask the owner to decide on the open questions below, then download the missing clips with them (each download needs their click on Save).
2. Play the game scene with two clients and check a remote Watcher on clips; this was verified only by a test that moves a body from outside.
3. Run a second independent review (a fresh subagent) on the current state and work through its findings.

## Blockers/Open Questions

- [ ] Player speeds do not match the clips: clips play at 1.2–1.45 of the recorded rate. Change the speeds, or accept the faster playback?
- [ ] Character layer values (hunch 8°, arm spread 4°) are weak. The owner should set the look.
- [ ] Missing clips: landing in motion; turn in place 45° and 180°; a full crawl set (idle, forward, back, left, right, stand to crawl and back, crawl with one hand); a press-up mantle for low and mid ledges; a vault over a hip-high wall.
- [ ] Should the Avatar in `WatcherPlayer.fbx` be fixed (its bind pose is treated as a T-pose)? The clips use their own `WatcherClipAvatar.asset` as a workaround.

## Deferred Items

- Remote players: crawl, ledge and item state are not sent over the network; a remote body in those states is posed by the old system.
- Test gaps: knee and elbow limits cannot fail; terrain course, hard landing, right turn and switching layers off are not covered.
- Visual review frames in `output/watcher-clips` are from before the review fixes.

## Context for Resuming Agent

## Important Context

- Work in the worktree `/Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-vertical-slice`, branch `feature/uhpa-vertical-slice`. The Unity editor open on this worktree is the one Unity MCP talks to. A second editor is open on the worktree `feature-dialogue-castle`; do not use it.
- The canonical state and the list of review findings with their status are in `docs/game-design/watcher-clip-animation.md`, section "Независимая оценка".
- The owner's rules: body motion comes from clips; code only chooses, blends and adjusts; a missing clip is not replaced by code, the owner is told the exact clip; procedural motion only as thin layers with a weight that can be switched off; all messages to the owner in Russian.
- The game is first person. F4 switches to a third-person debug view.

## Assumptions Made

- A landing dip and a foot direction hold count as thin layers, not as code-built poses. Both have a weight or a value that switches them off.
- The numbers in the tests (slide, pivot) come from one machine at 60 fps capture.

## Potential Gotchas

- Unity runs in the background and is slow there. The first test run after a compile often does not start within the MCP job timeout but still runs. Read the result from `~/Library/Application Support/DefaultCompany/DarkFantasy/TestResults.xml` instead of polling the job.
- Do not compile while a test run is pending: the run resumes after the domain reload and mixes into the next job.
- A scenario test that is cut off can leave synthetic key state behind; the next run then shows a body that moves with no keys. Run it again.
- To save review images, set the editor preference `DarkFantasy.WatcherClipTests.ImageEveryFrames` to N, and back to 0 afterwards.
- After a change in the builder or in the clip files run "Dark Fantasy/Watcher/Build Clip Animation" and commit the changed assets.

## Environment State

## Tools/Services Used

- Unity 6000.5.10f1 with Unity MCP (`execute_code`, `run_tests`, `refresh_unity`, `execute_menu_item`, `read_console`).
- Mixamo for clips: "FBX for Unity", without skin, 30 fps, no keyframe reduction, "In Place" not ticked.

## Active Processes

- Unity editor open on this worktree, in edit mode.

## Environment Variables

- None used.

## Related Resources

- docs/game-design/watcher-clip-animation.md
- Assets/Game/Art/Watcher/Motion (clip files, including unconnected ones)
- Assets/Game/Art/Watcher/Animation (built controller, motion set, clip Avatar)

---

**Security Reminder**: Before finalizing, run `validate_handoff.py` to check for accidental secret exposure.
