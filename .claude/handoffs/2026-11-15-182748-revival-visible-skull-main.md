# Handoff: First-person resurrection skull pose correction in main

## Session Metadata
- Created: 2026-11-15 18:27:48 +05:00
- Project: C:/Users/zakor/.codex/worktrees/e767/Dark fantasy
- Branch: main; HEAD 76fe9c48757d124cfb735963e848d84664e03c7b.
- Session duration: correction and native pose fitting on 15 November.

## Handoff Chain
Continues from [2026-11-15-171403-revival-vfx-native-main.md](./2026-11-15-171403-revival-vfx-native-main.md). Supersedes its 60-degree outward pose and artistic-completion assumptions. The user rejected the skull being almost outside the first-person view. Earlier broad implementation and startup diagnosis remain relevant.

## Current State Summary
The user requested a visible skull beside the reticle, clear central view and head-level presentation. The new pose is implemented, native EditMode passed 34/34. A final Farm assertion caught excessive height when the living stance rose; height is now clamped to the eye line inside the actual own-skull mesh bounds. Final native Farm and Lab verification/recording is running sequentially; do not claim those final proofs or videos until fresh results exist. Work stays uncommitted in main; no push authorized. Task card is doing until verification finishes. User artistic acceptance is pending.

## Architecture Overview
SkeletonRevivePose drives the same physical bones and carried skull for both camera views. It now presents an upright skull, protracts/raises the clavicle without scaling bones, keeps the arm extended and follows limited horizontal gaze. A ray/sphere intersection places the skull beside the gaze within the actual arm reach while maintaining height; missing intersections retain the anatomical fallback. The ordinary calibrated camera is unchanged by this correction. Five-second timing is restored and verified in source.

## Critical Files
- `Assets/Game/Scripts/Skeleton/SkeletonRevivePose.cs`: physical pose and pure TryResolvePresentationTarget geometry.
- `Assets/Game/Editor/Tests/HoldActionTests.cs`: 15 tests including three ray/reach/height cases.
- `Assets/Game/Editor/RevivalTaskReview.cs`: native real-camera capture, mesh centre/head-height check and reticle exclusion at raised/gathered/free-look states.
- `output/revival-vfx/run-final-native-review.ps1`: optional Modes parameter, default Tests/Lab/Farm.
- `output/revival-vfx/encode-review.py` and `verify-review.py`: output revision v2 filenames; full MP4 decode/hash verification.
- `docs/team/tasks/nxvermind/revival-vfx-and-hold-ui.md`: canonical task and media links.

## Key Patterns Discovered
An origin at skull-socket height does not ensure a useful camera composition. The old lowered-hand wrist profile tilts the raised skull down. Rotating the arm only around its shoulder still lets the skull cross the reticle during independent look. Native mesh projection and a real reachable bearing resolve these issues without a separate visual-only hand.

## Work Completed
- Upright wrist rotation with saved contact preserved; full arm reach through the gesture.
- Clavicle forward/up pose, head-height trim and bounded smooth yaw following.
- Reach-constrained gaze bearing, with three meaningful EditMode geometry cases.
- Native EditMode 34/34 passed: HoldAction 15, SkeletonAssembly 6, FranksConveyor 10, FarmPartyCheckpoint 3.
- Earlier normal-time prototype passed the broad Farm interaction sequence but still crossed the reticle on look; the final solver fixes that confirmed issue and requires fresh native evidence.

## Files Modified
The broad task files remain as documented in the predecessor. This correction changes SkeletonRevivePose, the native review harness, three geometry tests, evidence scripts, task/design/media documentation and this handoff. Unrelated task cards player-map-polish.md and necromancer-hints-art.md remain untouched. Native import side effects in fonts/material/settings must be backed up/restored after the task-owned editor exits.

## Decisions Made
- Main checkout retained by explicit user instruction.
- Skull visibility and free centre are the user's approved direction; numeric pose settings are visual-fit choices awaiting artistic acceptance.
- Use actual bones and shared grip contact; no camera displacement, skull scaling or fake screenshots.
- Diagnostics must not alter time scale or action duration in final playback. Earlier .01 time-scale and 40-second fitting attempts were discarded; ReviveSeconds is five. Synchronous same-frame native snapshots were used for physical pose comparisons, then removed from the final harness.

## Immediate Next Steps
1. Poll tool session 13784 and inspect fresh unity-farm-final.log / unity-lab-final.log and result files. The previous session 77920 ended on the confirmed height assertion. Native 34/34 geometry tests already passed and that pure function is unchanged; current run repeats Farm/Lab after the height-only adjustment.
2. If assertions fail, inspect the failure and the exact raw frames before changing the pose. Keep both scenes required.
3. On PASS, inspect neutral, gathered and free-look native frames, encode all four v2 MP4s, run verify-review.py, update documents and this handoff, restore only confirmed automatic import noise after editor exits, and show the updated Farm first-person and side videos inline.

## Blockers/Open Questions
No external blocker. Final geometric/visual acceptance remains to be confirmed by native runs and user review. The user has not approved the finished feature, so automatic feature-review-and-fix is not triggered yet.

## Deferred Items
Farm multiplayer and the whole-project suite remain outside this task. Existing Unity Search/AI-service log errors are documented in the predecessor and are not claimed fixed. No commit/push requested.

## Important Context
Always run commands in C:/Users/zakor/.codex/worktrees/e767/Dark fantasy. The chat cwd C:/Users/zakor/Documents/ChatGPT/Dark fantasy is another dirty checkout, not this main task. Do not switch/reset/clean it. A separate editor for that checkout appeared during final testing; preserve it. Never delete Library or stop shared licensing clients. Current permission policy forbids supplying sandbox_permissions. No proactive subagents authorized.

## Assumptions Made
Native controlled local Play Mode with the real farm prefab is the verification method. The user makes the artistic judgment after seeing video. The hold UI and VFX behavior from the predecessor remain in scope and must survive the pose correction.

## Potential Gotchas
The raw farm directories get overwritten by each native run; frames.csv defines the valid frame range, and old extra PNG files can remain. The encoder reads CSV, not a glob. Earlier valid pose-60 raw frames are preserved under farm-before-visible-fit-20261115-173923 and its side directory. Fit attempts are ignored and unsuitable as final proofs. v2 media names prevent cached old clips from being shown. Videos capture the actual Canvas but omit legacy IMGUI text and plus reticle, and are silent.

## Tools/Services Used
Unity 6000.5.10f1 CLI with graphics, D3D11 and two job workers; bundled Python and local pinned FFmpeg. Native APIs perform scene changes; scene/prefab files are not saved. The temporary Farm floor is inside FranksConveyor and rollback copies are outside Assets.

## Active Processes
Task runner tool session 13784, Farm/Lab, currently Farm PID 18796 at 18:39. Prior Farm PID 8368 exited on the height assertion. Its owned importer PID 11344 was stopped after several idle minutes; the parent resumed and entered Play Mode. No other checkout process was stopped. Verify actual command lines before using PIDs. Another checkout editor is unrelated. No permanent bridge service is installed.

## Environment Variables
No task-specific persistent environment variables were created.

## Related Resources
- `docs/game-design/hold-action-ui.md`
- `docs/game-design/player-death.md`
- `docs/team/tasks/nxvermind/media/revival-vfx-and-hold-ui/README.md`
- `output/revival-vfx/startup-diagnostics.md`
- `output/revival-vfx/editmode-tests.xml`
