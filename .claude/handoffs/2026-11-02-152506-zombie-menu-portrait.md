# Handoff: Live zombie ASCII menu portrait

## Session Metadata
- Created: 2026-11-02
- Project: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-adaptive-pc-menu
- Branch: codex/adaptive-pc-menu

## Handoff Chain
Continues from [parallel reveal](2026-11-02-125110-parallel-terminal-reveal.md).

## Current State Summary
Added actual local session zombie as a live ASCII portrait on Main/Room, following the user's explicit choice. Menu keeps responsive fit, RU/EN and 2.5 second text reveal. Source network player is never cloned; rendering-only skeleton snapshot restores its hidden head locally. Runtime smoke and EditMode suite verified; visual screenshot captured from the live lobby.

## Codebase Understanding
## Architecture Overview
ZombiePortrait captures baked proxy geometry via CommandBuffer at 72x52, 12Hz. A disabled camera supplies projection only. PortraitCapture shader has explicit object/viewprojection matrices and depth test selected for reversed Z. Grid uses real Departure Mono Text, independent of global terminal scramble budget.
## Critical Files
- Assets/Game/Scripts/UI/ZombiePortrait.cs: capture, glyph conversion, bind/release, localized panel.
- Assets/Game/Scripts/UI/PortraitBodySnapshot.cs: rendering-only copied skeleton/materials, restored head, bounds and baked draw.
- Assets/Game/Rendering/Resources/PortraitCapture.shader: isolated URP capture.
- Assets/Game/Editor/AdaptiveMenuSmoke.cs: live source and lifecycle assertions.
- docs/ui/adaptive-menu.md: evidence and operation.
## Key Patterns Discovered
BakeMesh(true) compensates imported FBX scale here; false plus transform made body 100 times oversized. Actual bounds ~1.82m versus source renderer ~1.92m. Dynamic font atlas can invalidate immediately captured meshes; screenshot helper renders once, dirties UI and renders again. Normal menu is Overlay after world ASCII, screenshot camera temporarily bypasses world features and restores them.

## Work Completed
## Tasks Finished
- Added rendering-only source snapshot and readonly HeadSelfHide metadata.
- Added live ASCII capture and 2.5 second row reveal.
- Integrated portrait and narrowed Main/Room controls.
- Verified 72 responsive captures and local Direct host through Maze, no duplicate player, source head still hidden and resource release.
- EditMode 209 total: 205 passed, 2 preexisting Color-epsilon failures, 2 skipped. All 3 portrait tests pass.
## Decisions Made
Actual current NetPlayer only; offline menu honestly says waiting for body. No raster or faction images added. Projection faces model with slight slow orbit, waist-up framing. No scripts, animator, physics, networking or audio in proxy.

## Pending Work
## Immediate Next Steps
1. Open this Herdr worktree in Unity and Lobby scene for visual iteration with user.
2. Collect user feedback on portrait scale/contrast.
3. Resume coursework deliverables separately when requested.
## Blockers/Open Questions
None for implemented portrait. Relay/remote peers and low-end hardware performance not exercised.
## Deferred Items
GDD PDF, assignment screenshots/HUD and English voiced 2–3 minute MP4 from original request remain separate unfinished deliverables. No user's voice can be invented.

## Context for Resuming Agent
## Important Context
All edits belong in this existing Herdr worktree. Main checkout has unrelated changes. Never overwrite them. Branch prior tip 0a0b76f already pushed. User wants actual result shown after changes, speak Russian. Do not rebuild NetPlayer prefab from scratch. No image generation required for model capture.
## Assumptions Made
Current model uses SkinnedMeshRenderer; proxy materials are initialized on bind. Dynamic cosmetic material/blendshape changes are outside current feature.
## Potential Gotchas
Unity installed 6000.5.10f1 upgrades version/package files automatically: restore these worktree-only changes before commit. Existing project warnings include spring defaults, 2 AudioListeners, QuickSearch editor exception. Existing 2 test failures are AsciiRuntimeControllerTests exact Color comparisons. Do not fix unrelated issues.

## Environment State
## Tools/Services Used
Unity batch via /Applications/Unity/Hub/Editor/6000.5.10f1/Unity.app/Contents/MacOS/Unity. Unity MCP had no instances. Herdr worktree requirement persists.
## Active Processes
No long-running service required for feature.
## Environment Variables
None added.

## Related Resources
- docs/superpowers/specs/2026-11-02-zombie-menu-portrait.md
- docs/superpowers/plans/2026-11-02-zombie-menu-portrait.md
- output/menu-review/portrait-editmode.xml
- output/menu-review/integration.txt

## User feedback follow-up
User found initial silhouette unreadable and requested visible animation. Enlarged head framing, denser rows and richer glyph ramp/lighting. Proxy head now has independent nod/turn/sway, camera orbit increased; source untouched. 48 deterministic frames at 12Hz encode docs/ui/zombie-portrait-motion.mp4. Smoke re-passed, all 3 updated glyph tests passed.

## Framing correction
User reported clipping. PortraitBodySnapshot now tracks baked vertices influenced by the head; HeadBounds updates after procedural pose. Camera fits projected 8-corner head bounds with 18% padding, including width/depth, rather than fixed 40%-body crop. Cell aspect corrected to .65. Runtime smoke and 48-frame clip re-captured; head stays inside panel on examined phases.

## Latest user correction — ASCII drawing, overrides previous architecture
User supplied PvZ image and rejected a generated raster; wants an authored ASCII zombie standing in menu. Replaced conversion with 36-line character Drawing in ZombiePortrait.cs, full body, colored face/jacket/trousers, sway and blink at 12Hz. Visible offline too. No camera, snapshot or GPU readback; deleted PortraitBodySnapshot and PortraitCapture shader. NetPlayer binding retained only as session association. New tests validate animation/height/reveal, output/menu-review/miniature-tests.xml; video docs/ui/zombie-miniature.mp4. Generated raster was not integrated. Old portrait-motion clip is historical.

## Detailed miniature follow-up
User requested more detail and PvZ-like proportions while preserving animation. Drawing now 45 rows with larger head, orbital contours, teeth/jaw, sparse shading, patched/torn jacket and heavy boots. Font14/lineSpacing.66 passes 550-high bound; .70 initially overflowed and was corrected. Blink row7, head boundary17/body33. 72 captures and smoke re-passed; tests and previews updated.

## Actual character redraw study — latest direction
User rejected generic ASCII and requested: take our zombie and its proportions, redraw PvZ-style, then attempt ASCII. Captured actual zombie-rigged.fbx front via isolated editor tool ZombieConceptReview.CaptureSource. Actual identity is huge round head, uneven eyes, three teeth, short tunic + rope, one bare foot, one shoe; previous generic jacket/tie was wrong. Generated redraw based on actual source render and original clothed-front concept; saved docs/ui/studies/zombie-pvz-2026-11-02. Contour ASCII conversion yields genuine 96x63 and 72x47 text; PNGs render those text cells in Departure Mono. Review HTML compares model/redraw/ASCII. Current menu code unchanged during this study; no newly approved art direction yet. Scripts require Pillow/NumPy via bundled workspace Python; capture via Unity batch succeeds. ASCII files verified ASCII-only and column bounds.

## Tavern study — latest user-approved experiment
After rejecting portrait redraw too, user agreed to try our recommended standalone tavern scene. Created docs/ui/studies/tavern-2026-11-02: hand-authored 82x40 text layers, zombie at table, mug, flame, rain window, chair, barrel and bottle shelf; sway/blink/leg/fire animations. Six-second MP4, HTML with pause/frame selection and reduced-motion, PNG and literal text. Runtime menu unchanged. All 48 frames pass ASCII/grid bounds checks; PNG visually inspected. HTML controls exercised via Node DOM mock. CUA browser security blocked file protocol; no browser workaround attempted, show MP4 instead. Spec review approved. User has not yet evaluated resulting scene.

## Latest choice — restore old motion portrait with reduced brightness
User explicitly chose docs/ui/zombie-portrait-motion.mp4 and requested it less bright. Restored runtime ZombiePortrait/PortraitBodySnapshot/shader and glyph tests from cd7ad59, preserving framing/animation. Added serialized portraitOpacity=.45 affecting only body grid alpha; menu labels remain normal. Offline waiting state returns. All later artwork studies remain separate; do not re-integrate them. Current evidence will be docs/ui/zombie-portrait-dim.mp4 and live-zombie-portrait-dim.png.

## Game UI planning — current task
User accepted dim animated portrait and removal of SESSION caption, then asked to determine and build start menu/lobby/settings/in-game UI. Audited GDD and code. User chose physical flow: connection room -> in-world hub -> readiness at portal, not Ready checkboxes. Existing PortalFloor/HubScene are geometry scenes not enabled in build; portal gameplay/net travel not yet wired. Wrote discussion spec docs/superpowers/specs/2026-11-02-game-ui-draft.md, implementation plan docs/superpowers/plans/2026-11-02-game-ui.md, and six RU/EN static mockups docs/ui/game-ui-draft/review.html (overview-ru.png). Actual PortalFloor background captured through temporary editor helper then removed; no scene/gameplay files saved. New UI not implemented yet: waiting for feedback on concrete screen layouts/HUD. Preserve dim real-player portrait; no more illustration studies. HUD minimal per GDD (no HP/inventory; protect unknown item identities); Maze special profile, settings shared with ESC, co-op not paused. Source docs: 10,15,24,26,27 and Items/Voice/Lobby/Round scripts. Spec reviewer approved discussion draft.
