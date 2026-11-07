# Watcher: first UHPA gameplay slice

## Current State Summary
Continues [Watcher integration](2026-11-07-042503-watcher-playable.md). WatcherUhpaLocomotion is saved on Player in ReadablePixelLab. Grounded empty-handed idle/walk/run uses real UHPA jobs; unsupported actions release to ProceduralRig. Not a full migration. Work remains uncommitted this turn.

## Important Context
UHPA temporarily removes the humanoid avatar. Legacy solver must be disabled before acquisition and restored only outside ragdoll/recovery. Bind calibration is reset from the anatomy profile before acquisition; do not calibrate a crouched pose. The controller still owns root motion. Floating skull remains independent.
Initial scene holds a torch, so drop/place it to see UHPA. Terrain queries for individual feet and moving support transport are not wired in this first slice. The default gait uses the mover's ground plane.

## Critical Files
- Assets/Game/Scripts/Locomotion/WatcherUhpaLocomotion.cs: pose ownership and gait bridge.
- Assets/Game/Editor/GlideBlackBox.cs: skip legacy diagnostics on a non-human animation stream.
- Assets/Game/Editor/Tests/WatcherUhpaLocomotionTests.cs: fallback eligibility.
- docs/game-design/watcher-playable.md: current scope and usage.
- output/watcher-uhpa/locomotion.mp4: actual Unity capture including crawl fallback.

## Decisions Made
Start with healthy unladen locomotion; preserve working legacy gameplay for unsupported states. No changes to the reusable UHPA package. Do not describe this as complete replacement or terrain-ready integration.

## Tasks Finished
Six EditMode checks passed, including saved-scene test. A live knockdown returned to standing with UHPA ownership restored; the fresh console contained zero errors. In Play Mode observed UHPA ownership true, legacy disabled, walking displacement. Capture records UHPA ownership, crawling fallback and reacquisition in Library/WatcherUhpaCapture/metrics.csv.

## Immediate Next Steps
Review gait visually. Next port carried-item arm targets and ownership, then crawl/recovery and terrain support, with gameplay checks after each. Preserve unrelated concurrent art and handoff changes.
