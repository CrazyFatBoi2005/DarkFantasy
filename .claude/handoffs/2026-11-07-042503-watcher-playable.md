# Handoff: playable Watcher in ReadablePixelLab

## Session Metadata
2026-11-07, DarkFantasy, branch procedural-locomotion. Continues [UHPA foundation](./2026-11-06-200234-uhpa-phase-a-foundation-merged.md).

## Current State Summary
The real player in ReadablePixelLab uses the new Watcher humanoid. The prior zombie is archived inactive in that scene. Local checkpoint feae99a1, main branch merge 628a4c3a and Misha foundation merge 4c0f3a7f precede the Watcher change. No push requested. Unrelated output and concurrent concept notes remain outside this integration.

## Critical Files
- Assets/Game/Scenes/Tests/ReadablePixelLab.unity: saved playable test scene.
- Assets/Game/Art/Watcher/WatcherPlayer.fbx and WatcherAnatomy.asset: rebuilt skinned body and semantic rig mapping.
- tools/watcher/build_player.py: reproducible Blender assembly from supplied motion and approved art.
- Assets/Game/Scripts/Locomotion/WatcherFloatingSkull.cs: independent skull pose and hinged speech jaw.
- Assets/Game/Editor/WatcherPlayerSetup.cs and Tests/WatcherPlayerTests.cs in that editor folder: scene installer and saved-scene validation.
- docs/game-design/watcher-playable.md: usage, scope, rollback.

## Decisions Made
Keep the stable player object for scene references, preserve its gameplay components and rebind joints/sockets. Bind the supplied rig using UHPA's anatomy profile; do not replace the existing gait controller with the experimental UHPA lab solver. Drive the floating skull in world space outside the skeleton. Give the jaw a separate hinge and normalized mouth input.

## Tasks Finished
- Merged both remote lines, imported all three supplied FBXs and validated the Watcher humanoid binding.
- Verified walking, throwing a held torch, crawling with a 0.85 m capsule, knockdown and recovery in Unity Play Mode. Mouth opened to 26 degrees. Captured output/watcher-player/watcher-in-motion.mp4.
- WatcherPlayerTests passed (1/1). Of 13 GloomSprout regression tests, two failed: StandingArmsHangWithMedialPalmsAndMatchRecoveryIdle (palm threshold) and UnmappedAdditiveSpringCannotAccumulateRotationAtIdle (spring-axis diagnostic).

## Important Context
The first-person camera excludes the owner's skull; other cameras can show it. This is a test-scene migration, not a network prefab rollout. Jaw control is ready for audio but is not connected to voice. A separate Stone_Target_Zombie dummy also has a mover and must not be counted as a second active player.

## Immediate Next Steps
Play ReadablePixelLab with the team to evaluate skull lag and item grip. Inspect legacy GloomSprout regressions separately. Voice and network prefabs can be migrated when requested.
