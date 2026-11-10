# Handoff: Palette C accepted and installed

## Session Metadata
- Date: 2026-11-07, Asia/Almaty
- Project: /Users/1nternetdirector/Unity/DarkFantasy
- Branch: procedural-locomotion; no branch creation, commit or push.

## Current State Summary
User approved retaining C after same-frame Unity comparison. Permanent ReadableTone shader now uses the approved eight colors. Verification completed and Play mode stopped. ReadablePixelLab remains open.

## Work Completed
Changed only ReadableTone.shader and appended acceptance to GDD.md/decisions.md. Captured permanent shader in output/palette-c-accepted/original.png. No scene, light or material settings saved.

## Decisions Made
Cold shadows, ash midtones, bone highlights. Preserve strength .91 in existing lab and all existing scene settings. No four local accents added. Ramp starts at stops[0], matching approved preview and supporting its nonzero first stop.

## Critical Files
- Assets/Game/Rendering/Readable/ReadableTone.shader — accepted ramp.
- docs/game-design/decisions.md — exact colors and scope.
- output/palette-c-comparison/comparison.png — prior matched comparison.
- output/palette-c-accepted/original.png — permanent shader screenshot, despite filename now C.

## Validation
Asset refresh passed; ShaderHasError false. Visual capture inspected. ReadableRendererTests 1/1 failed: unknown surface dark brightness 5 versus <=3. Temporarily restored exact HEAD shader and reran: identical failure, establishing pre-existing issue. Restored C and refreshed again. No full suite or build run.

## Important Context
Workspace contains extensive unrelated modifications from other chats; none were reverted. No new Unity instance launched. HTTP MCP bridge was restored earlier in this chat. Original palette comparison is historical; C is now accepted. Palette only affects cameras with palette grading enabled.

## Pending Work
No remaining work for palette replacement. Existing darkness-test issue is separate.

## Immediate Next Steps
User can play ReadablePixelLab with C; investigate pre-existing darkness test if separately requested. Do not revert C based on earlier proposal-only README.

## Blockers/Open Questions
None for replacement; renderer suite is not fully green due to verified baseline failure.

## Reference publication in main checkout
User requested storing the palette and updating agent guidance. Added docs/game-design/color-palette.md, exact sRGB SVG and matched Unity comparison under docs/game-design/references/palette-c/. AGENTS.md now routes visual work through PALETTE_C_REFERENCE. Design index and GDD link to the canonical document. Main ReadableTone already contains C; no extra transfer needed. No commit or remote push performed.

## Follow-up: darkness-test isolation fixed
The earlier baseline failure is resolved. Test runner injected an enabled Directional Light (intensity 1), causing dark pixel RGB (2,2,1); distance isolation did not exclude directional lighting. ReadableRendererTests now puts its root and camera in a preview scene and closes it in finally. Added external directional-light case (intensity 10), with cleanup. Neither production shaders nor palette C changed. Original test reproduced red; both final scenarios passed in the standard EditMode runner, job 4ea4d962fc694972af4d6473c3a7ee74, 2/2 passed. Temporary DEBUG-dark instrumentation removed. Canonical palette document and AGENTS validation pointer updated. Earlier statements calling this issue pending are superseded. Other dirty files preserved. No commit or push of this fix performed.
