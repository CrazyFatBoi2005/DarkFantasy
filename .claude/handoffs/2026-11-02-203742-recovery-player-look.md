# Handoff: Player-controlled look during recovery

## Current State Summary
Implemented local gaze input during get-up while preserving disabled movement/items and the locked-input down phase. Investigated user's question about occasional head-hit misses; documented capsule/head overlap as a plausible failure path without silently changing hit rules. Final combined GPU verification87/87 passed; changes are ready for original-checkout integration.

## Important Context
Work is in Herdr branch codex/recovery-player-look. Preserve unrelated main checkout edits. User wants gaze enabled at start of animated rise, never during down phase. Local camera direction must survive body alignment and final live-control handoff. NPC/remote views must not read local input. Existing stone/audio/idle improvements remain accepted.

## Decisions Made
PlayerZombieMover exposes recovery-only input state and shares the normal look integrator/sensitivity/easing. Ragdoll ticks gaze while mover remains disabled, starts gaze only when recovery playback starts and ends before restoring components. Begin seeds yaw/pitch from current world camera orientation relative to the newly aligned root. Recovery camera uses chosen world gaze instead of clip head rotation; visible head follows bounded player gaze through HeadYawLook. Tail re-evaluates standing-eye target as input changes. Locomotion, jump and hands remain off throughout rising.

## Work Completed
Modified PlayerZombieMover, ZombieRecovery, ZombieRagdoll and HeadYawLook. Also switched launched stones to ContinuousDynamic sweep CCD; HeldItem pickup and cannon reuse restore compatible mode before kinematic parking. Added first-contact diagnostics to ThrownStone. Rationale: reproduced ghost contact with cannon stand consumed the throw before true character hit. Anatomical head classification was not expanded. Added RecoveryLookTests checking no down-phase input, virtual mouse delta while rising, stationary body, continued movement/item block, restored controls and preserved final gaze. Test seam uses the exact shared look integrator because batch Editor OS cursor capture cannot remain locked.

## Critical Files
- Assets/Game/Scripts/Locomotion/PlayerZombieMover.cs
- Assets/Game/Scripts/Locomotion/ZombieRecovery.cs
- Assets/Game/Scripts/Locomotion/ZombieRagdoll.cs
- Assets/Game/Scripts/Locomotion/HeadYawLook.cs
- Assets/Game/Editor/Tests/RecoveryLookTests.cs
- Assets/Game/Scripts/Items/ThrownStone.cs
- docs/game-design/head-impact-gameplay.md

## Validation
Focused look test passed: recovery active, virtual mouse accepted, world gaze changes and final camera error0. Earlier broad run16/17 passed; sole failure was virtual-device/cursor fixture, corrected using shared input seam and explicit60Hz step. Final combined GPU result /tmp/recovery-and-impact-final.xml87/87 passed. Scene tests now choose clear shot AND push space and park between fixture teleports. Added CCD pickup regression. Diagnostics reproduced first contact=Stone base, impact not reported, followed by visible body collision; sweep CCD fixes that case. User's exact top-down head miss remains unverified. No subjective live mouse audition or two-client multiplayer test performed.

## Immediate Next Steps
1. Restart Play in DarkFantasy_Test and use mouse during animated get-up; compare before/after heading.
2. Address head-hit-zone design/geometry separately if user requests the fix; do not claim it resolved.
3. Use current recovery/cannon diagnostics for repeatable impacts.

## Potential Gotchas
Head hit currently means direct head collider or contact within skull sphere plus.1m. Ghost-contact failure is fixed; capsule-overlap limitation remains open. First solid contact consumes throw, minimum speed1m/s, down hits ignored. Movement capsule extends above/around skull and can intercept a top-down shot. This is code/geometry diagnosis, not reproduction of the user's exact miss. Main checkpoint comments must retain that uncertainty. Package/settings changes in test worktree are excluded.

## Related Resources
Continues from .claude/handoffs/2026-11-02-201259-stone-audio-recovery-pose.md. Accepted controls and open hit-zone issue documented in docs/game-design/head-impact-gameplay.md.
