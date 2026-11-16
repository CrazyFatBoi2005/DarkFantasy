# Handoff: колонка «Миша» — Фрэнк, завершение обучения, списки объектов и звуков

## Session Metadata
- Created: 2026-11-16 18:37:51
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/feature-misha-column-handoff
- Branch: feature/misha-column-handoff
- Session duration: [estimate how long you worked]

## Recent Commits (for context)
  - 80bc6923 Merge pull request #46 from CrazyFatBoi2005/feature/castle-tutorial-lists
  - 3fbc9cdb Add the castle tutorial's object list with a blockout reference sheet and its sound list
  - a016380d Merge pull request #45 from CrazyFatBoi2005/feature/castle-tutorial-finish
  - fd8ea00f Play the castle tutorial through with real keys and fix what blocked it
  - 7f4c4919 Merge pull request #44 from CrazyFatBoi2005/codex/well-collider-prefab

## Handoff Chain

- **Continues from**: [2026-11-16-144911-farm-player-playtest-regressions.md](./2026-11-16-144911-farm-player-playtest-regressions.md)
  - Previous title: player regressions on Frank’s Farm
- **Supersedes**: [list any older handoffs this replaces, or "None"]

> Review the previous handoff for full context before filling this one.


## Current State Summary

Owner left a whiteboard with a "Миша" column and asked to finish all of it autonomously (2026-11-16). All three items are done and merged to `main`: (1) Frank imported into the game on motion-capture clips with a calm walk, a scary hunt walk, a head tilt during dialogue and camera shake per step by distance — PR #43; (2) the castle tutorial finished: an automated playthrough with real keys passes every lesson, and the bugs it found are fixed — PR #45; (3) object list with a blockout reference sheet and a sound list for the tutorial location — PR #46. Earlier the same day: one shared player everywhere and 8 fps poses (PR #37), tutorial UX pass (PR #40). Owner has not yet seen or approved items 1–3 in the editor.

## Codebase Understanding

## Architecture Overview

- Shared player `Assets/Game/Prefabs/Player.prefab` is used in every scene; `PoseCadenceHold` + auto-installer show every character at 8 fps.
- Frank: `Assets/Game/Prefabs/Frank.prefab` (Animator with humanoid `FrankAvatar` built from the 23-bone Meshy rig, `Frank.controller` with Idle/Walk clips from the Watcher motion library). `FrankCharacter` reads the transform speed (farm code moves the proxy), switches to hunt while `ConveyorLevel.Phase == Chase`, detects foot plants and calls `CameraShake.Impulse`. `FrankDialogueHead` tilts the head while `WorkerDialogueNpc.Owner != null` or a nearby `DialogueSource` runs. On the farm Frank is a child of `Frank | silhouette proxy` (name kept; farm scripts find it by name).
- Tutorial playthrough: `Assets/Game/Editor/Tests/CastleWalkthroughTests.cs` drives a virtual keyboard; it needs `InputSettings.editorInputBehaviorInPlayMode = AllDeviceInputAlwaysGoesToGameView` and `GameplayCursor.SimulateLocked = true` (batch mode cannot lock the OS cursor).

## Critical Files

| File | Purpose | Relevance |
|------|---------|-----------|
| Assets/Game/Scripts/Frank/FrankCharacter.cs | Frank clips, hunt layer, steps, shake | item 1 |
| Assets/Game/Editor/Frank/FrankCharacterBuilder.cs | Avatar, controller, prefab, farm install, FrankLab | rebuild Frank |
| Assets/Game/Scripts/Feedback/CameraShake.cs | distance falloff 2.5–24 m | item 1 |
| Assets/Game/Editor/Tests/CastleWalkthroughTests.cs | full tutorial with real keys + design checks | item 2 |
| Assets/Game/Scripts/Castle/CastleDimensions.cs | gap width incl. RunAcross | item 2 |
| Assets/Game/Editor/Castle/CastleHubInstall.cs | Rebuild Tutorial In Hub | item 2 |
| docs/game-design/castle-tutorial/object-list.md | objects + reference-blockout.jpg | item 3 |
| docs/audio/castle-tutorial-sound-list.md | sounds with code hooks | item 3 |

## Key Patterns Discovered

- Visual verification in batch: render with a camera into a RenderTexture; skinned meshes need `forceMatrixRecalculationPerRender = true`; overlay canvases must be switched to ScreenSpaceCamera.
- A humanoid Animator must sit on a clean feet-level object; an offset on the Animator object lifts the body.
- Editor code reading player speeds must call `PlayerBodyMover.MeasureForTools()`; the runtime step height is `PlayerBodyMover.RuntimeStepHeight`, not the controller's stored stepOffset.

## Work Completed

## Tasks Finished

- [x] Frank on clips: walk, hunt, dialogue head tilt, step camera shake; installed on the farm; FrankLab; tests (PR #43)
- [x] Tutorial finished: real-key playthrough passes; fixed aimed put-down (network `RequestPlace`), Esc out of orb opening pause menu, inspection report and distance, gap run-across (real rig speeds and step height), jump lost at the edge during the UHPA wind-up, watcher fill 1.2 s; hub and lab rebuilt (PR #45)
- [x] Object list + blockout reference + sound list (PR #46)

## Files Modified

| File | Changes | Rationale |
|------|---------|-----------|
| see PRs #43, #45, #46 | — | each PR description lists files and checks |

## Decisions Made

| Decision | Options Considered | Rationale |
|----------|-------------------|-----------|
| Frank animated by library clips through a humanoid avatar | procedural walk (old review) | owner rule since 2026-11-12: bodies on mocap clips, thin code layers |
| Hunt walk = Walking clip + thin layer | download a sneak clip | no sneak/zombie walk clip in the library; Mixamo needs an account |
| Reference image rendered from the real blockout | AI concept art | the image tool of the project skill is not available here; real geometry matches sizes |

## Pending Work

## Immediate Next Steps

1. Ask the owner to check FrankLab (H hunt, T talk) and the farm, and the tutorial in CastleTutorialLab; collect feedback.
2. If the owner wants a real stalking clip for Frank, ask for a Mixamo "Sneak Walk"/"Zombie Walk" FBX and wire it as a third state.
3. Play the tutorial with two real clients over the network.

## Blockers/Open Questions

- [ ] Tutorial §9 open product decisions (lesson order, waiting for slower players) still need the owner.
- [ ] Watcher/necromancer figure style and the exit portal look are not chosen (object list, open questions).

## Deferred Items

- Pre-existing test failures on main in batch: ArtifactInputTests (2), SkeletonGripTests (1), SkullCameraTests eye height.

## Context for Resuming Agent

## Important Context

- Owner wants finished, verified features pushed, PR'd and merged to main without asking (memory push-and-merge-when-ready). Reply in Russian.
- Unity batch runs need at most two editors on the machine; the owner keeps one editor open on the main checkout. Work in Herdr worktrees with `cp -cR` of the main Library for speed.
- Rebuilding the tutorial: `Dark Fantasy → Castle → Rebuild Tutorial In Hub` and `Build Tutorial Lab Scene`. Frank: `Dark Fantasy → Frank → Build Frank Character, Install On Farm And Lab`.

## Assumptions Made

- Camera shake strengths, hunt angles, watcher fill time are playtest hypotheses.

## Potential Gotchas

- The walkthrough test is sensitive to timing; holds are measured in game frames (captureFramerate 60).
- After a hub rebuild PortalFloor network ids are regenerated by CastleHubInstall; do not rebuild by hand without it.

## Environment State

## Tools/Services Used

- Unity 6000.5.10f1 batch mode, Herdr worktrees, gh.

## Active Processes

- None started by this session remain.

## Environment Variables

- None.

## Related Resources

- docs/game-design/frank-character.md
- docs/game-design/castle-tutorial-runtime.md (sections "UX pass" and "Played through")
- docs/game-design/castle-tutorial/object-list.md, docs/audio/castle-tutorial-sound-list.md
