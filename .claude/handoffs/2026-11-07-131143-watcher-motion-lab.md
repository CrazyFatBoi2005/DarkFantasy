# Watcher Motion Lab — authoring over UHPA

## Current State Summary
User rejected uniform gait, then explicitly approved preserving UHPA as solver with per-character artistic profiles and an interactive page. Implemented and connected WatcherGait.asset to ReadablePixelLab. Local authoring page http://127.0.0.1:8766, Python server currently running. Continues [first UHPA slice](2026-11-07-125021-watcher-uhpa-grounded.md). Current work uncommitted; preserve unrelated art and prior handoff modifications.

## Important Context
Browser shows actual Unity frames from an isolated preview scene in Edit Mode. Uses the same WatcherStyleMotionSource and skull spring as runtime; neutral studio material/light intentionally replaces game renderer. Editor must stay open, Play Mode closes preview. Existing legacy fallback for items, crawling, jumping and physics remains. This is not full gameplay migration.

## Critical Files
- Assets/Game/Scripts/Locomotion/WatcherGaitProfile.cs: bounded character profile and UHPA settings mapping.
- Assets/Game/Scripts/Locomotion/WatcherStyleMotionSource.cs: per-character gesture overlay.
- Packages/com.uhpa.animation/Runtime/Gait/UHPAGaitMotionSource.cs: SetSettings preserves gait state.
- Assets/Game/Scripts/Locomotion/WatcherUhpaLocomotion.cs: runtime style asset integration.
- Assets/Game/Editor/WatcherMotionLab.cs: preview, resource disposal, fixed-file mailbox.
- tools/watcher-motion-lab/: Python localhost server, page, launcher and instructions.
- Assets/Game/Art/Watcher/WatcherGait.asset: profile edited by Save for game.

## Decisions Made
Draft sliders do not modify the game asset until Save. Save has its own mailbox so slider traffic cannot overwrite it. No arbitrary code or paths accepted by the web server. Studio output is up to 15 fps; simulation uses bounded substeps. Live setting changes preserve foot contacts/phase rather than rebuilding the source.

## Tasks Finished
Eight EditMode tests passed, including valid profile fallback and finite pose after changing live settings. Browser verified presets, actual asset save (read back through Unity), camera side view, pause with unchanged phase, resume and three-quarter view. Preview reports zero invalid inputs. Default Tягучий restored and saved after testing Расхлябанный.

## Immediate Next Steps
User tunes profile on the page. Review their saved result in gameplay with empty hands. Future item/crawl port is separate. To reopen, use tools/watcher-motion-lab/Open-Motion-Lab.command, then Connect preview on the page.
