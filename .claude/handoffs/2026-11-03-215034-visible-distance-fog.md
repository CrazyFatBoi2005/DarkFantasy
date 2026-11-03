# Handoff: visible fog on world geometry

## Current State Summary
User said prior cold fog barely changed anything except sky. Revised fog to produce visible middle/far surface haze while retaining near detail. Implementation in Herdr codex/visible-distance-fog, with quantitative GPU capture validation and61 passing renderer tests. Main integration follows this commit.

## Important Context
Main /Users/1nternetdirector/Unity/DarkFantasy contains unrelated dirty PortalFloor placement, SkinnedWardrobeDemo, HeldItem, packages/settings and design docs. Do not overwrite them. Branch checkout /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-visible-distance-fog. No lighting tuning is changed by this revision; only fog, tests, review diagnostics and canonical documentation.

## Decisions Made
Previous5–30m dark purple haze was too weak on surfaces. New2–18m, strength0.9, sRGB(0.42,0.47,0.58). Clear-depth sky pixels are explicitly excluded; fog acts on actual geometry. Near character detail, native UI and unknown hints retain readability. ASCII B240/45% stays fixed. User feedback, not earlier test counts, determines artistic acceptance.

## Work Completed
Updated validated field defaults, material/shader defaults, prefab/table and plain test scene. Shader masks far-clip clear depth before fog blend. Editor-only FogDepthReview shader verifies per-pixel eye depth/surface masks. ColdFogReview writes final, depth-debug and fog-disabled shots using identical cameras/lighting. Added old-vs-new comparison sheets and numerical depth-region validation.

## Critical Files
- Assets/AsciiRenderer/Shaders/AsciiGlyph.shader
- Assets/AsciiRenderer/Runtime/AsciiSettings.cs
- Assets/Game/Prefabs/AsciiRendererB1.prefab
- Assets/Game/Editor/AsciiRendererPrefab.cs
- Assets/Game/Editor/ColdFogReview.cs
- Assets/Game/Editor/FogDepthReview.shader
- docs/game-design/cold-fog-lighting.md
- output/visible-distance-fog/index.html
- output/visible-distance-fog/depth-validation.json

## Validation Performed
Unity editor GPU renders at1920×1080 completed without C# or shader errors. Depth diagnostic visually matches scene silhouettes, so the original issue was artistic distance/color tuning rather than missing scene depth. Same-light fog-off comparison on3px sampling grid: PortalFloor near-under4m MAE0.75/255, middle6–15m15.91,far-over15m33.95. Character near0.15,middle7.42,far12.33; sky0.0. Near/far and sky checks pass. Old/new sheets visually inspected; new hall haze is clearly visible on geometry. Scoped EditMode61/61 passed. This revision has static editor/GPU checks; do not attribute prior standalone/motion runs to this revision.

## Immediate Next Steps
1. Integrate and show old/new screenshots directly to user.
2. User assesses visible world haze; retune if requested, preserving near-face readability.
3. Future runtime motion/platform verification should distinguish this revision from preceding smoke reports.

## Blockers/Open Questions
No technical blocker. Final subjective approval of stronger haze remains with user. Physical monitor brightness/color and small temporal shading variations are not normalized by fixed canvas.

## Final Integration Outcome

Main procedural-locomotion fast-forwarded to f76b4c6. Every pre-existing tracked local edit hash-checked unchanged. Review images, fog-off/depth diagnostics, numerical validation and61-test report copied to main output/visible-distance-fog. No required integration work remains. Next step is user assessment of the stronger world haze, with a Play restart/reload if the editor was already running the preceding preset.
