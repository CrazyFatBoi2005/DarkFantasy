# Fog must reduce readability — 2026-11-03

User rejected the brighter haze because outlines became easier to see. This revision prioritizes loss of distant contrast/detail, with nearby faces and native UI remaining clear. ASCII B240 columns/45% stays unchanged.

## Current rendering

- Fog starts2m, reaches maximum at14m, strength0.98, colorRGB(0.28,0.31,0.38). Scene color properties are passed directly to Material.SetColor; explicitly applying .linear here double-darkened the color.
- All world pixels, including sky and unknown-object shading, converge toward the same atmosphere color. Keeping sky unmodified had emphasized the silhouette against it. Unknown identity is still concealed: source albedo is never restored, and '?' marks now dim with distance.
- After ASCII, Cold Fog Diffusion fetches the processed image and scene depth. Softness8 fixed-canvas pixels scales with fog. Distant edges and glyph strokes soften; closer foreground samples are rejected to avoid smearing near objects. Unknown hint pixels are not spatially blurred, but their color already attenuated in the first pass.
- Runtime controller provides camera-scoped globals, disables diffusion on the presentation camera and clears globals on disable. UI remains outside world processing. New renderer feature follows ASCII in PC_Renderer; the installer/rebuild path preserves it.

## Validation

A controlled12m character view uses identical camera/lighting for fog-off/on. Other renderers are temporarily hidden and FOV narrowed to keep the character legible for comparison; no game scene/camera asset is saved. Mean edge-response in the fixed character crop drops from33.505 to1.376 (ratio0.041). A near-face crop retains ratio0.994. These are image-specific checks, not a universal perceptual guarantee.

Pass execution was separately verified by a red full-screen probe. Diffusion-on/off captures differ, confirming the added pass is active. Legacy editor Camera.Render does not invoke BeginCameraRendering, so capture code explicitly sets the same globals that the normal runtime callback supplies.

63/63 scoped renderer tests pass. New checks cover feature order/dependencies, uniform cleanup and color upload; trajectory/depth rendering test disables fog to isolate its original contract. Standalone macOS player completed720p,1080p,1440p,4K and2560×1080 captures,60 moving frames, native UI and disable/re-enable checks without logged errors/exceptions. Video generated. No hardware performance guarantee; diffusion adds a pass at fixed world resolution.

Review: output/fog-visibility-loss/index.html, character-visibility-comparison.jpg, visibility-validation.json, editmode.xml and runtime/report.txt. These results supersede earlier bright/excluded-sky fog versions.
