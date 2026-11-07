# Handoff: Watcher ground contacts and smoother pelvis

## Session Metadata
- Created: 2026-11-07
- Project: /Users/1nternetdirector/Unity/DarkFantasy
- Branch: procedural-locomotion

## Handoff Chain
Continues from: .claude/handoffs/2026-11-07-132629-watcher-unity-gait-lab.md

## Current State Summary
User asked to push all existing work, provide Misha a skeleton brief, then fix sinking feet and vertical shaking. Checkpoint f7d70e3d includes existing Watcher integration, gait lab, preserved user profile, docs and source work. Its push is uploading historical LFS objects. Ground-contact fixes are implemented and verified locally; push final fix after checkpoint upload finishes.

## Architecture Overview
WatcherStyleMotionSource wraps UHPA without changing generic gait mathematics. WatcherGroundProbe is a main-thread scene-physics adapter shared by the laboratory and gameplay adapter. It samples each planted/landing contact and applies clearance at four calibrated sole points. The support-height ceiling considers both feet continuously, with 0.12 second smoothing and small continuous bob instead of switching bob amplitude at touchdown.

## Critical Files
- Assets/Game/Scripts/Locomotion/WatcherGroundProbe.cs — ignores own colliders and triggers, raycasts surfaces, four-point clearance.
- Assets/Game/Editor/WatcherFootCalibration.cs — idempotent menu calibrating foot support offsets from weighted mesh bounds via Unity APIs.
- Assets/Game/Art/Watcher/WatcherAnatomy.asset — calibrated sole offsets and landmarks.
- Assets/Game/Scripts/Locomotion/WatcherStyleMotionSource.cs — contact integration and continuous pelvis correction.
- Assets/Game/Scripts/Locomotion/WatcherGaitLab.cs and WatcherUhpaLocomotion.cs — configure probe mask and ray lengths in Inspector.
- Assets/Game/Editor/Tests/WatcherGroundContactTests.cs — physical sampling and saved gait clearance regressions.
- docs/uhpa/watcher-testing-brief.md — concise Russian brief for Misha with model, scenes, integration limitations.

## Work Completed
- Checkpoint committed before corrections; LFS push initiated.
- Real floor sampling enabled for each foot, calibrated soles no longer mistake ankle origins for ground contact.
- Removed single/double-support height discontinuity and smoothed pelvis.
- All 8 gait/style/contact EditMode tests passed (job 2283bc5de2744269bc6c33c4a7d22d35).
- Actual skinned foot vertices sampled for 7 seconds in lab: minimum 0.00356646 m over flat floor, 4887 samples. Evidence output/watcher-gait-scene/ground-contact.png, local raw CSV in Library/WatcherGround.csv.
- No compiler errors. Existing Metal memoryless depth load/store messages occur during captures.

## Decisions Made
Preserve saved WatcherGait.asset byte-for-byte; fix contact geometry and support transition rather than overwrite authored character. Keep physics integration project-side, not in generic UHPA jobs. Do not claim arbitrary terrain or moving platforms validated.

## Pending Work
### Immediate Next Steps
1. Finish and verify GitHub push; compare remote branch hash to final local commit.
2. Have user/Misha evaluate gait on slopes, stairs, turns and changing speeds.
3. If desired, extend support testing to moving platforms and missing-ground edges.
### Deferred Items
UHPA remains limited to healthy grounded empty-handed locomotion. Items, crawl, jumping and ragdoll still use legacy fallback. Voice is not connected; separate jaw exposes SetMouthOpen.

## Important Context
Do not reset user's saved gait. Original zombie remains inactive in ReadablePixelLab. Concurrent changes appeared in DarkFantasy_Test.unity, docs/game-design/README.md and skeleton-voice-debuff-proposal.md during this task; do not revert or fold them into the gait fix without inspection. Intermediate output folders and nested design-site repository are local and excluded from checkpoint.

## Potential Gotchas
SkinnedMeshRenderer has scale 100. BakeMesh default output already includes this scale: validate world vertices using renderer position + rotation * vertex, not TransformPoint (would double scale). EditMode tests can restore DarkFantasy_Test scene; explicitly open WatcherGaitLab before live validation. Never overwrite dirty scene. Lab currently stopped in edit mode.

## Tools/Services Used
Unity 6000.5.10f1, localhost MCP via /tmp/df-pal-http.py and /tmp/df-unity-tool.py. Main push exec session 38667; poll before starting another push. No new branches created. No sensitive values recorded.

## Related Resources
- docs/game-design/watcher-playable.md
- docs/uhpa/watcher-testing-brief.md
