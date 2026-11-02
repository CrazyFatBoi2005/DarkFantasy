# Handoff: approved B fixed canvas runtime

Continues from: [density comparison](2026-11-03-033456-ascii-density-review.md).

## Current State Summary
User selected B, 240 columns and moderate ASCII, authorized runtime fixed canvas plus resolution/motion checks, and allows later retuning. Implementation and standalone validation are complete in codex/ascii-fixed-canvas; integration into the main checkout follows this commit.

## Important Context
Use Herdr for branch work. Worktree: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-ascii-fixed-canvas. Main project: /Users/1nternetdirector/Unity/DarkFantasy. Preserve unrelated main PortalFloor placement, HeldItem, package/version/probuilder and richer design document changes. Main Unity MCP unavailable; UI inspection confirmed main Unity idle on DarkFantasy_Test before integration. The batch editor's generated package/settings changes were restored.

## Decisions Made
Accepted B: 240 columns at 16:9, 45% ASCII. Fixed height1080, proportional width and column count for other aspect ratios. Native UI above presentation canvas. Unknown hints bypass source blending to conceal identity. Style/canvas/columns remain serialized tuning parameters. Desktop single-local-camera/display0 scope.

## Work Completed
AsciiFixedCanvas owns world RT, redirects only active main base camera, creates empty presentation camera and non-interactive screen overlay below UI, resizes only on aspect/height changes, restores camera target and dynamic-resolution state on cleanup. Offscreen targets are left alone. Controller installs/ticks it in play, supplies per-camera columns and disables ASCII on presentation camera. Shader blends original detail, preserves unknown masks and head-impact distortion. Prefab/table/legacy test scene updated together. Image review harness explicitly forces pure strength before its diagnostic blend, so the original comparison remains reproducible.

## Critical Files
- Assets/AsciiRenderer/Runtime/AsciiFixedCanvas.cs
- Assets/AsciiRenderer/Runtime/AsciiRuntimeController.cs
- Assets/AsciiRenderer/Runtime/AsciiSettings.cs
- Assets/AsciiRenderer/Shaders/AsciiGlyph.shader
- Assets/Game/Editor/AsciiRendererPrefab.cs
- Assets/Game/Prefabs/AsciiRendererB1.prefab
- Assets/Game/Tests/AsciiCanvasSmoke.cs
- Assets/Game/Editor/AsciiCanvasValidation.cs
- docs/game-design/ascii-runtime.md
- output/ascii-runtime/index.html

## Validation Performed
60/60 scoped EditMode tests pass, including new target sizing/ownership checks and zero-style-strength orientation. Stabilized explicit material property serialization and replaced exact Color equality with framework tolerance in existing controller tests. Standalone macOS development player captured actual requested screen/PNG sizes720p,1080p,1440p,4K and2560×1080. World targets1920×1080 for16:9,2560×1080 forwide. Native text visible. Recorded60 moving frames, inspected contact sheet and encoded motion.mp4. Disable restores target, re-enable recovers. Successful player run has no errors/exceptions. Static target differences average about0.10/255 RGB, so hashes are not identical. No cross-platform or GPU-budget claim.

## Known Limitations
Initial smoke needed a synthetic camera because standalone PortalFloor has no active camera until session start; successful results are captures-v2, not the failed earlier capture folder. Initial Mac build required a temporary usage description for existing voice code; diagnostic builder now supplies/restores it. No microphone access was requested. Scene light appearance may differ from editor previews; selected blend values stay fixed. Split-screen/XR/secondary displays not covered. Physical monitor color/brightness cannot be normalized by a render texture. Overlay presentation incurs an extra camera; no hardware performance profile was done.

## Immediate Next Steps
1. Complete scoped integration into main while restoring user document overlay and verify main Unity compiles.
2. User can play DarkFantasy_Test or start the normal Lobby session and assess B; tune prefab/table together if requested.
3. If future work targets performance or other platforms, profile presentation plus effect and rerun display/motion checks there.

## Environment State
Unity6000.5.10f1, Metal, batch builds with burst-disable-compilation. Standalone diagnostic is development-only opt-in -asciiSmoke; normal game does not run it. Runtime frame/report artifacts copied to main output/ascii-runtime for access from the regular project. Keep branch until integration is confirmed.

## Final Integration Outcome

Integrated into procedural-locomotion via Herdr branch; newer skinned-wardrobe commit6a5c744 was merged into the branch first, then main fast-forwarded to c17f0f8. Backup of main tracked overlay: /tmp/darkfantasy-ascii-integration-backup with hash manifest. Unrelated tracked file hashes preserved. Main richer README restored with ASCII links; accepted B appended to its GDD/decisions. Those original user edits remain uncommitted. Artifacts copied to main output/ascii-runtime. Final scoped renderer suite after diagnostic source move/build-helper fix:60/60.

Main Unity initially reloaded scene before new fields finished compiling, temporarily showing default fixedCanvas=false/styleStrength1. After compilation, reopening DarkFantasy_Test from File/Open Recent restored disk values; inspector visibly confirmed fixedCanvas=true, height1080, strength0.45, columns240. Started Play again and visibly confirmed moderate rendering and native UI in main project at GameView2560×1440. Main is left in Play for user review. This is editor deserialization ordering, not a saved preset drift; do not save the intermediate default settings.

Immediate next action: user assesses the running B preset. No required integration work remains. Handoff validated92/100 with no secret findings.
