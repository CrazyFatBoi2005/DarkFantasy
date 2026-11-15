# Handoff: Исправления по плейтесту Конвейера Фрэнка

## Session Metadata

- Created: 2026-11-15 18:20 local
- Project: DarkFantasy, dedicated Herdr worktree
- Branch: codex/franks-farm-playtest-fixes
- Base: d143475a, remote main after PR #3

## Handoff Chain

- Continues from [контекста осмотра стада](2026-11-14-043945-frank-sheep-unity.md).

## Current State Summary

Collected the 15 farm playtest issues, isolated confirmed changes from unpublished castle work, and opened PR #4. The 15 November review restored the approved privy leaf, made the front entrance swing on hinges while staying on scene, and gave the lift visible rising wisps and soft motes. The PR body contains screenshots; see the playtest index for exact coverage.

## Codebase Understanding

## Architecture Overview

FarmSheepPlaytest owns host/client startup. Solo is a loopback host allowing only its own client and enabling Frank's existing dialogue fallback. FarmSheepRound owns the progression gate. DoorInteract uses the existing scene interaction dispatch, with authority on the server. Wagon timing is shared; the existing impact system handles knockdown. The lift's gameplay timing remains in FarmLiftNetwork and its ambience in LiftFloorGlow.

## Critical Files

- Assets/Game/Scenes/FranksConveyor.unity — authored farm scene, edited through Unity APIs.
- Assets/Game/Editor/FranksConveyor/FarmPlaytestRepairs.cs — scene repair and verification of required references.
- Assets/Game/Scripts/FranksConveyor/FarmSheepNetworkProof.cs — build validation, with a solo scenario and legacy co-op scenario.

## Key Patterns Discovered

Use matching geometry and physics checks on scene repairs. A visual-only collider change can mask an unrelated route issue. Keep scene and prefab serialization isolated from other worktrees.

## Work Completed

## Tasks Finished

- [x] Restored the approved outdoor privy door asset from codex/integrate-2026-11-08. The original meshes, materials and metadata are in the PR; the network hinge opens the restored leaf to 84 degrees.
- [x] Added opt-in solo playtest, pre-briefing front lock and dynamic help text for the configured keys.
- [x] Added a moving road wagon, stepped player poses, architectural cleanup and lift VFX. A later Play Mode capture confirmed the difference between the lift at rest and travelling, with the post stack disabled for batch capture. Added locked wooden door and opening sounds to the production list.
- [x] Ran macOS build, 12 targeted Edit Mode checks, solo briefing and two-process co-op through pen deliveries and the common lift landing.

## Files Modified

The source is limited to the farm scene, its player prefab, the farm scripts and item help. Review material is in docs/team and the house proposal in docs/game-design/farm.

## Decisions Made

- Keep the co-op roster requirement. Enable the solo fallback only in the explicit test lobby mode.
- Reuse process-safe server time for wagon and lift. Keep special test ports in development only.
- Use the approved cold palette and existing architecture materials. Publish the proposed stealth layout separately from changes to the live house geometry.

## Pending Work

## Immediate Next Steps

1. Reproduce the player rig at the precise slope and identify the item and view where held visuals disappear.
2. Record a normal Play Mode pass with the production post stack for wagon, lift VFX and 8 fps animation; handle drift or clipping.
3. Review the plan with the owner before redesigning the house. Identify any yellow squares beyond the one known prototype.

## Blockers/Open Questions

- Exact FC-005 item/view, FC-013 slope and remaining FC-007 marker positions are unknown.
- Sol 6.1 was rejected by the default runner; the configured alternative did not respond. No edits came from those agents and no fallback to Astra was used.

## Deferred Items

- New vehicle/driver assets and final animation polish; the PR uses existing art.
- House redesign is a proposal, with no layout change committed.

## Context for Resuming Agent

## Important Context

Never push the unpublished local main or castle changes. Start from remote main and preserve the editor the owner is using. The prior branch's tested parent tree exactly matches the GitHub squash merge. Keep new work in Herdr and stage only intended changes; Unity serialized unrelated local fonts and project settings during capture.

## Assumptions Made

Confirmed console output is gameplay evidence only for the automated scenario; visual comparison frames were from editor cameras without postprocessing. Treat untested effects and animation as separate visual checks.

## Potential Gotchas

The user was hosting in Unity with the default game port. Probes used a separate port; do not terminate that editor. Networked objects must be registered when the Unity scene is saved.

## Environment State

## Tools/Services Used

Unity 6000.5.10f1, GitHub CLI, Git LFS and Herdr. The latest review outputs are in output/farm-door-lift-review of the PR worktree. The archived approved privy capture is in output/privy-door of codex/integrate-2026-11-08.

## Active Processes

No playback or test process needs to remain running. The user's Unity remains untouched.

## Environment Variables

No task variables or credentials need to be restored.

## Related Resources

- docs/team/franks-conveyor-playtest-2026-11-15.md
- docs/game-design/farm/house-stealth-proposal.md
