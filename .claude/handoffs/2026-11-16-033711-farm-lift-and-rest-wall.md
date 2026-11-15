# Handoff: Ферма Фрэнка — лифт и вход в комнату отдыха

## Session Metadata
- Created: 2026-11-16 03:37:11
- Branch: codex/farm-lift-rest-regressions, based on main at 3c00921a.
- The main local checkout contains unrelated procedural locomotion work; use the Herdr feature worktree.

## Handoff Chain
- Continues from [previous farm review](./2026-11-16-021353-farm-rest-cliff-and-interaction.md).

## Current State Summary
Two player reports: the visible skeleton stays behind on elevator descent, and a wall appears at the lower-floor rest room. Reproduced and corrected the lift on the stock player prefab. Tested the marked rest room in Play Mode before and after; no extra wall was observed, so its scene geometry was left alone.

## Codebase Understanding

## Architecture Overview
`RuneFreightLift.MoveCabin` moves the capsule as-is, leaving normal player input enabled. Both local and network lift drivers call this path. UHPA gait needs a nonzero support identity and absolute support position to update planted world points; merely passing the motion delta is insufficient. Watcher pelvis/foot filters and first-person camera each keep world-space height state and also need to carry it.

## Critical Files
| File | Relevance |
|---|---|
| Assets/Game/Scripts/FranksConveyor/RuneFreightLift.cs | Shared cabin and local rider transport path |
| Assets/Game/Scripts/Locomotion/WatcherUhpaLocomotion.cs | Publishes support translation and camera height delta |
| Assets/Game/Scripts/Locomotion/WatcherStyleMotionSource.cs | Moves pelvis and foot probe caches with the support |
| Assets/Game/Scripts/Locomotion/PlayerHeadCamera.cs | Applies support displacement immediately while preserving stairs smoothing |
| Assets/Game/Editor/Tests/WatcherGaitStyleTests.cs | Motion regression under support translation |
| Assets/Game/Editor/Tests/GroundedCameraHeightTests.cs | Same-frame camera carry without double carry during a jump |

## Work Completed
- [x] Live solo Play Mode, actual FarmCoop Watcher and moving RuneFreightLift. Measured capsule, rendered skeleton hips and actual camera across each 20 m trip.
- [x] Baseline: hip error 20.00 m and camera lag 0.89 m. Fixed: about 0.01 m hip offset drift and camera error rounded to 0.00 m in each direction.
- [x] Rest room traversal: ten positions at the marked door, in the corridor, between beds and back out. No sideways collision on this route; regular ground collision confirmed. Visual sweep from additional angles and terrain mesh inspection found no intersection in the checked room and doorway.
- [x] Matched native Unity screenshots in [lift-before-after.jpg](../../docs/game-design/references/farm-lift-regression/lift-before-after.jpg).

## Files Modified
- Lift transport, Watcher pose source and ground probe, camera-height filter, and two regression fixtures.
- No changes to the scene, shelf mesh, or room colliders.

## Decisions Made
- Keep player control and ride motion unchanged. Pass cabin displacement into the pose and camera filters.
- Leave the marked rest room intact pending a reproducible report.

## Pending Work
## Immediate Next Steps
1. Use the user's viewpoint to reproduce the wall when it appears, including which door, approach direction, lifecycle/time, and whether it blocks movement or just the image.
2. If needed, capture the actual gameplay camera continuously on that path, then isolate only the responsible mesh or render pass. Avoid rebuilding the checked room on speculation.
3. Two-client remote projection and passenger visibility were not tested. This fix was validated for the owner camera and skeleton.

### Blockers/Open Questions
- [ ] Exact viewpoint or trigger for the alleged wall.
- [ ] The team reviews the lift branch before merging.

## Context for Resuming Agent
## Important Context
The previous check only recorded capsule delivery; don't use that as evidence the visible rig travelled. The stock model is generic: select the rendered `mixamorig:Hips` bone rather than calling humanoid Animator.GetBoneTransform, and exclude the separate physics bone. Rest room doorway is at world x≈31.5, z≈108.33 with floor y≈−26. The visible stone through the exit when looking out from the beds is the opposite side of the corridor, not a filled doorway. Main and Herdr changes are separate.

## Validation
- Unity Edit Mode: 55 passed, zero failures across Watcher gait, camera height, lift/cargo, ground contact and relevant farm tests.
- Ride check did not exercise the sheep gate or multiplayer RPC. It used the same cabin translation path as network travel.

## Environment State
- Unity 6000.5.10f1. Temporary editor capture script and logs are review artifacts, not production scene or prefab changes.
- No service credentials needed.
