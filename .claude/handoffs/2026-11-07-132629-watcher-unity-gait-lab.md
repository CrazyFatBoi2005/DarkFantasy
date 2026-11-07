# Watcher — native Unity gait laboratory

## Current State Summary
User reported browser animation not playing and requested a separate Unity scene with live knobs. Created Assets/Game/Scenes/Tests/WatcherGaitLab.unity, opened it and verified in Play. Continues [browser lab](2026-11-07-131143-watcher-motion-lab.md). Browser workflow is no longer the primary interface. Changes remain uncommitted.

## Important Context
Scene is independent of ReadablePixelLab; real Watcher model runs UHPA plus the same authoring profile. Controller moves it around a circle, camera follows; no browser/server needed. Game View has sliders, pause, slow motion and camera presets. Inspector has the same style on НАСТРОЙКА ПОХОДКИ.
Save profile before Stop to persist values into WatcherGait.asset. Start loads the saved profile each run. Skeleton's head component is disabled as an automatic updater; lab explicitly resets and evaluates it on its own clock, so pause and slow motion include the skull.

## Critical Files
- Assets/Game/Scripts/Locomotion/WatcherGaitLab.cs: runtime loop, immediate controls and profile save.
- Assets/Game/Editor/WatcherGaitLabSetup.cs: idempotent open/create scene and custom Inspector.
- Assets/Game/Scripts/Locomotion/WatcherFloatingSkull.cs: explicit ResetMotion for manual lab ticking.
- Assets/Game/Scenes/Tests/WatcherGaitLab.unity: standalone scene.
- docs/game-design/watcher-playable.md: instructions.

## Decisions Made
Preserve the same UHPA/style implementation; replace the fragile browser preview with native Game View authoring. Keep authoring drafts separate from saved asset. Only this scene is automatically animated; original gameplay stays untouched.

## Tasks Finished
Two targeted style tests passed. Live evaluations advanced from 12542 to 21443, character position changed around loop, invalid input count zero. Changed arm swing mid-cycle without resetting phase. Saved 28 degrees, stopped Play, verified 28 persisted, restored prior 12 after testing. Captured output/watcher-gait-scene/live.png. Fixed stale left-panel drawing by explicitly clearing the GUI background.

## Immediate Next Steps
User tunes the scene and saves desired profile. Then evaluate in actual gameplay. Held items/crawl/physics remain legacy fallback; this task does not claim their full UHPA migration.


## Follow-up: bent support knees and disconnected arm rhythm
User authored and saved a new profile. Preserved WatcherGait.asset byte-for-byte. WatcherStyleMotionSource now raises pelvis against actual planted ankle reach (0.997 reserve; downward authored bob retained). Arms derive opposite-side swing from actual foot contact separation; asymmetry scales amplitude only. Reuses ArmClearanceTargets and PalmOrientation. Six focused tests passed; actual running graph reported zero invalid/unreachable limbs at inspection. Lab remains running for review. These corrections are Watcher-only, not changes to all UHPA rigs.
