# Handoff: General noise system accepted in main checkout

## Current State Summary
User tested NoiseLab, confirmed it works, and requested adding it to main project. All system files were already copied to main at explicit request; acceptance recorded. No specific NPC integration, commit, push or branch merge requested.

## Important Context
Main checkout is /Users/1nternetdirector/Unity/DarkFantasy. Development checkout remains /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-farm-noise. Preserve extensive unrelated local edits (locomotion, grip, scenes, equipment and docs). User’s live Unity is running GripWorkshop during this review; do not interrupt it for noise testing.

## Decisions Made
General scene-scoped NoiseChannel; microphone is one source. Four simulated world sources and three filtered independent listeners in lab. Confirmed server events stay server-side; no automatic client broadcast. No Frank-specific integration. Existing behavior accepted in user playtest.

## Work Completed
Main includes runtime scripts, lab scene and player prefab, editor setup/launcher and tests. Open existing scene via Dark Fantasy/Labs/Open Noise Lab. Scene verified with zero missing scripts, four emitters, three listeners, one channel and one microphone adapter. Feature review checked event validation, ownership, cleanup, subscriptions, calibration and hot paths. Fixed startup event loss by registering transport before Send; keep outgoing sequence monotonic through adapter disable/enable. Added first-frame world-event assertion to integration test.

## Critical Files
- Assets/Game/Scripts/Noise/NoiseChannel.cs
- Assets/Game/Scripts/Noise/NoiseNetworkRelay.cs
- Assets/Game/Scenes/Tests/NoiseLab.unity
- Assets/Game/Editor/Tests/NoiseNetworkIntegrationTests.cs
- docs/game-design/farm/noise-implementation.md

## Validation Performed
Before review: main Unity compiled and 10/10 noise tests passed (output/noise-validation/main-results.xml). Main scene re-open checked in Unity. Review regression: Unity compilation and all 10 targeted tests passed in development checkout with identical corrected relay/test; XML copied to main output/noise-validation/review-results.xml. No measured performance improvement claimed.

## Blockers and Open Questions
No blocker to keeping approved system in main. Physical microphone behavior reported working by user; exhaustive device/hot-swap, speakers/Vivox coexistence and separate remote client checks remain unverified. Generic producers are not automatically connected to gameplay footsteps or collisions.

## Immediate Next Steps
1. Use existing channel/emitter interfaces for future noise producers; do not create a second noise bus.
2. Retest physical devices and two-process network before shipping.
3. Let active main editor recompile after current Play session; do not interrupt other work.

## Workspace Differences
Noise assets remain uncommitted. DefaultNetworkPrefabs includes laboratory player registration. Other working tree edits belong to concurrent tasks and were preserved. Review touched only relay, its integration test and noise documentation/index.
