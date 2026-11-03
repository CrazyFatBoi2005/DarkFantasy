# Handoff: patrol and fixed-canvas gameplay camera

## Current State Summary

User requested a zombie walking back and forth along a platform, rotating body 90 degrees after every pass; also reported throws broken and cannon saying player not ready. Implemented in Herdr codex/patrol-and-projectile-controls. No gameplay tests run per user preference.

## Important Context

Root cause of both interaction failures is the new AsciiFixedCanvas setting a targetTexture on the real world camera. ItemHands, StoneCannon and HeadImpactFeedback previously rejected all such cameras. Keep portrait/offscreen exclusion; do not solve this by disabling ASCII. Main checkout contains unrelated dirty HeldItem, PortalFloor, settings/packages and design files. Preserve all. Current Gloom base, wardrobe and teeth integration are already in main.

## Work Completed

AsciiFixedCanvas owns a registry of its world-camera render targets and exposes IsGameplayView. Three gameplay consumers now use this policy. Cannon readiness messages distinguish missing camera, still-recovering player and missing head/ragdoll configuration. Added PlatformPatrol ILocomotionSource; it owns controller travel and 90-degree facing turns independently. Added Patrol_Zombie_90deg to DarkFantasy_Test by cloning the existing ProceduralBench/native Gloom hierarchy with fresh IDs. Cloned DebugMover disabled; source changed to patrol. Route on Sprint_Runway: (-13,1.02,-10) to (-13,1.02,2). Existing procedural support/IK and authored forward gait remain. Other pass directions intentionally exercise procedural side/back gait.

## Decisions Made

Patrol follows one fixed world-space line, not its new facing direction; otherwise 90-degree turns would walk off the platform. It rotates smoothly at endpoints, then reverses travel. Speed derives from rig size and cadence. No AI combat, navigation mesh or new network actor. Fixed-canvas world view remains local gameplay view only when its exact render target is owned by AsciiFixedCanvas. Arbitrary portraits remain rejected.

## Validation Performed

Ascii renderer runtime, game runtime and Editor sources compile using Unity 6000.5.10f1 bundled Roslyn with current project references; existing deprecation warnings only. The main-only untracked HeldItemPickupTests was excluded from the worktree compiler input. Scene validation: 65 new documents with unique IDs and all local references resolved. Read-only review found no confirmed P1/P2 issue. GameplayCanvasViewTests added and compiled, not executed. No live throws, cannon shots, visual path completion or multiplayer session. Unity UI screenshot was read only and showed Gloom loaded; no Play action.

## Immediate Next Steps

1. User opens saved DarkFantasy_Test and enters Play.
2. Check Patrol_Zombie_90deg on Sprint_Runway and its 90-degree turns after each pass.
3. Check E pickup/hold/release, cannon button and local head effect with fixed canvas enabled.
4. If projectile controls still fail, read the new precise cannon status. User answered old message player not ready; second throw symptom question was pending, but shared camera bug is verified from source.

## Blockers And Open Questions

No implementation blocker. Manual gameplay acceptance remains. Patrol is a local movement lab, not production enemy AI. Changing model/proportions may require route/speed tuning. Preserve uncommitted HeldItem changes from the separate pickup-fix chat.
