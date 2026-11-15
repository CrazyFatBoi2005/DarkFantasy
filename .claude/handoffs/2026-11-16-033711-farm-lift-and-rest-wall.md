# Handoff: Ферма Фрэнка — лифт и вход в комнату отдыха

## Session Metadata
- Created: 2026-11-16 03:37:11
- Lift: PR #20, merged to main at 78c4a553. Room: codex/farm-rest-room-passage, based on that merge.
- The main local checkout contains unrelated procedural locomotion work; use the Herdr feature worktree.

## Handoff Chain
- Continues from [previous farm review](./2026-11-16-021353-farm-rest-cliff-and-interaction.md).

## Current State Summary
Two player reports: the visible skeleton stays behind on elevator descent, and a wall appears at the lower-floor rest room. Reproduced and corrected the lift on the stock player prefab. The player clarified that the lower-floor rest room blocked actual movement. A diagonal approach reproduced the collision with the old oversized quoit stand hitbox; the direct approach had bypassed it. The stand is now beside the west wall with its throw point and a hitbox that fits the visual.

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
- [x] Follow-up: seven Play Mode walking routes at the rest room. The diagonal previously stopped with 1.60 m remaining; with the relocated stand it reached the endpoint within the test's 8 cm tolerance. Verified that the new stand can be targeted and used, and the token launches toward the original board.
- [x] Matched native Unity screenshots of the [rest room entrance](../../docs/game-design/references/farm-lift-regression/rest-entry-before-after.jpg) and the [lift](../../docs/game-design/references/farm-lift-regression/lift-before-after.jpg).

## Files Modified
- Lift transport, Watcher pose source and ground probe, camera-height filter, and two regression fixtures.
- FranksConveyor.unity: moved the quoit stand and launch point, and fitted its collider. All architecture and the shelf mesh are unchanged. The existing lower bunker traversal proof now includes the diagonal.

## Decisions Made
- Keep player control and ride motion unchanged. Pass cabin displacement into the pose and camera filters.
- Keep the room layout and minigame; move the one obsolete collision shape out of the path.

## Pending Work
## Immediate Next Steps
1. Review the rest room PR against main. PR #20 already merged the lift fix.
2. If a different block remains during the player’s next pass, capture its approach and identify the collider before editing.
3. Two-client remote projection and passenger visibility were not tested. The lift fix was validated for the owner camera and skeleton.

### Blockers/Open Questions
- [ ] The team reviews the branch before merging.

## Context for Resuming Agent
## Important Context
The previous check only recorded capsule delivery; don't use that as evidence the visible rig travelled. The stock model is generic: select the rendered `mixamorig:Hips` bone rather than calling humanoid Animator.GetBoneTransform, and exclude the separate physics bone. Rest room doorway is at world x≈31.5, z≈108.33 with floor y≈−26. The visible stone through the exit when looking out from the beds is the opposite side of the corridor, not a filled doorway. Main and Herdr changes are separate.

## Validation
- Unity Edit Mode: 55 passed, zero failures across Watcher gait, camera height, lift/cargo, ground contact and relevant farm tests.
- Ride check did not exercise the sheep gate or multiplayer RPC. It used the same cabin translation path as network travel.

## Environment State
- Unity 6000.5.10f1. Temporary editor capture script and logs are review artifacts, not production scene or prefab changes.
- No service credentials needed.
