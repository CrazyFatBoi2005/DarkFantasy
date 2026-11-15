# PSX render studies — 2026-11-03

**Archive.** The capture tool depended on the old ASCII editor API, which is absent in current main. Its source is preserved [here](references/psx-study/PsxRenderStudy.cs.txt) with the [study shader](references/psx-study/PsxStudy.shader.txt). No runtime render settings, scenes or prefabs are changed. Earlier descriptions below refer to the historical captures, not current render defaults.

- [Portal comparison](references/psx-study/portal-comparison.jpg)
- [Character comparison](references/psx-study/character-comparison.jpg)

User requested several visual variants after discussing color precision, ordered dithering and depth fog. These are proposals for selection; accepted runtime remains ASCII B, 240 columns and45% strength.

All shots are actual Unity URP camera renders at1920×1080, with the same camera/lighting per scene and three warm-up renders per candidate. PortalFloor compares interior depth; DarkFantasy_Test uses a front view of GloomSprout_Preview. Player foreground is hidden only in the temporary editor scene. No scene/prefab is saved. Unknown hint cells bypass the study modifications.

- Current: existing ASCII B, no PSX color/fog changes.
- A soft:32 quantization levels/channel, ordered Bayer dither amplitude0.45.
- B raw:12 levels/channel, amplitude0.9. Stronger visible pattern and color steps.
- C fog:24 levels/channel, amplitude0.6; cold-purple depth fog5–30m, maximum blend0.82, perceptual target RGB(0.24,0.22,0.34).

Quantization uses approximate perceptual space (gamma2.2). Dither pattern repeats in4×4 blocks with2px samples on the fixed canvas, without a time-dependent noise seed. Values are artistic hypotheses; this is not hardware-accurate PS1 emulation. Vertex snapping, affine mapping, low-resolution texture replacement and modified lighting are not included.

Validation: both batches exited successfully; final log PSX_STUDIES_COMPLETE, no C# or shader errors. Eight nonempty source PNGs and overview/native-detail sheets visually inspected. Static appearance only; no motion/performance claims. Final images in output/psx-studies, gallery index.html. Generated packages/version changes restored in isolated Herdr checkout.

Recommendation: A is the least intrusive addition; B makes the raster conspicuous; C changes distant color/contrast more and needs a readability check in play if selected. No final PSX candidate is approved yet.
