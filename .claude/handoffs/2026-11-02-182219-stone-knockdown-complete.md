# Handoff: Stone knockdown and trajectory collisions

## Current State Summary
Implemented throwable stone and practice target in DarkFantasy_Test. Head impact knocks down for 3 gameplay seconds then existing rise animation restores control. Body impact pushes. Trajectory synchronises collider positions before tracing dynamic objects and CharacterControllers.

## Important Context
Use Herdr for branch work. Feature developed in codex/stone-knockdown worktree. Preserve unrelated main checkout scene, package, settings and game-design edits. Stone target is an offline practice NPC. Multiplayer impact RPC exists but two-client validation and authoritative projectile replication remain untested.

## Work Completed
Stone prefab, mesh, material, idempotent editor setup, head hit zone, bounded body push, timed ragdoll recovery, cursor ownership gating and tests implemented. Prior 56 focused checks and 2 GPU checks passed (one duplicate scene case). Current added trajectory regression tests cover moved dynamic bodies and CharacterControllers without a physics step.

## Decisions Made
Head hit uses dedicated sphere aligned to visible skull. Only thrown stones arm impacts; placement and pickup disarm. First solid collision consumes impact. Camera-relative throw origin and 12 m/s maximum are preserved. Prediction shows current obstacle positions, not future movement.

## Critical Files
- Assets/Game/Scripts/Items/ThrownStone.cs
- Assets/Game/Scripts/Items/ThrowTrajectory.cs
- Assets/Game/Scripts/Locomotion/ZombieImpactReceiver.cs
- Assets/Game/Scripts/Locomotion/ZombieRagdoll.cs
- Assets/Game/Editor/StoneItemSetup.cs
- Assets/Game/Scenes/DarkFantasy_Test.unity
- docs/stone-knockdown.md

## Immediate Next Steps
1. Focused trajectory tests passed; feature integrated into main checkout. Open the practice scene.
2. Open DarkFantasy_Test, restart Play, place torch with E and pick up a nearby stone.
3. Playtest head/body impacts; validate multiplayer with two clients separately if needed.

## Validation
Prior tests: /tmp/stone-suite.xml and /tmp/stone-gpu.xml. GPU capture in Library/StoneValidation/head-knockdown-ascii.png. Real scene confirmed two recovery cycles, body push, local controls restored and NPC cursor unaffected. No multiplayer end-to-end claim.
