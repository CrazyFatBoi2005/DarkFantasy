# Handoff: PSX render studies

## Current State Summary
User asked to create and show several PSX visual variants. Completed eight actual Unity captures (two scenes, four looks) and comparison/detail sheets. No final candidate selected; main runtime remains approved ASCII B.

## Important Context
Work is isolated in Herdr branch codex/psx-render-studies, checkout /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-psx-render-studies. Main project has unrelated scene/item/package/design changes; no runtime assets there were edited. Main output/psx-studies contains copied review artifacts. Current scene paths include Game and Tests subdirectories; old paths are obsolete.

## Decisions Made
Only visual previews were authorized. Keep240 columns,45% ASCII and1920×1080 constant. A soft32 levels/channel+dither0.45; B raw12+dither0.9; C24+dither0.6+depth fog5–30m, max0.82, purple targetRGB(0.24,0.22,0.34). These are proposals, not accepted defaults. Unknown '?' cells bypass modifications.

## Work Completed
Added editor-only cloned shader and capture harness. PortalFloor camera stays at(8,1.7,0) looking left; character scene uses front view of GloomSprout_Preview with bounds-based camera. Player foreground hidden only in temporary editor scene. Three renders warm buffers for every candidate. No scene/prefab saved. Generated comparison sheets and1:1 crops plus full-size gallery.

## Critical Files
- Assets/Game/Editor/PsxRenderStudy.cs
- Assets/Game/Editor/PsxStudy.shader
- docs/game-design/psx-render-studies.md
- docs/superpowers/plans/2026-11-03-psx-render-studies.md
- output/psx-studies/index.html
- output/psx-studies/character-comparison.jpg
- output/psx-studies/portal-comparison.jpg

## Validation Performed
Final Unity6000.5.10f1 batch exited successfully and logged PSX_STUDIES_COMPLETE; no C# or shader errors. Eight nonempty1920×1080 PNGs with distinct variant outputs. Both comparison sheets visually inspected; face visible and geometry consistent per scene. Static visual review only; no motion, runtime integration or performance claim. First pass improved with warm-up and closer front-view framing. Package/version changes created by batch Unity restored in worktree.

## Immediate Next Steps
1. User selects A/B/C, combinations or requests another adjustment from inline comparison.
2. If selected, integrate chosen treatment into runtime shader/settings with an opt-in toggle, then validate motion and display consistency.
3. Keep preview source in isolated branch until selection; do not overwrite accepted B from this study alone.

## Blockers/Open Questions
No blocker to preview delivery. Final PSX treatment remains open. Vertex snapping, affine mapping, texture-resolution replacement and lighting changes are not implemented in these previews.
