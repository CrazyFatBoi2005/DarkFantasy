---
name: ascii-render-tuning
description: Tune or debug the ASCII fullscreen render — glyph ramp, columns, contrast, palette, edges, dither, depth fade. Use when the image looks wrong (mush, banding, wrong colours, no glyphs) or when a design/05 artifact needs fixing.
---

# ASCII render tuning

The look is one URP `FullScreenPassRendererFeature` named `ASCII Renderer B1` on `Assets/SourceFiles/Settings/PC_Renderer.asset`, driven by a scene `AsciiRuntimeController`.

```
AsciiAtlasBuilder ──► Assets/Game/Art/ascii-atlas.png   (16 tiles = 12 ramp + 4 directional)
AsciiSettings     ──► material props on Assets/AsciiRenderer/Materials/AsciiB1.mat
AsciiGlyph.shader ──► Hidden/AsciiRenderer/Glyph, pass "AsciiGlyph"
```

**Never set material properties by hand in the Inspector** — `AsciiRuntimeController.Apply()` overwrites them from `AsciiSettings`. Change the setting, or change `DarkFantasySetup.ApplyDesignPalette` and re-run `Dark Fantasy/Apply Design 04+05`.

## The knobs

| Setting / property | Effect |
|---|---|
| `columns` (16–1920, project 64) | horizontal cell count; rows derived via `glyphAspectRatio` |
| `glyphAspectRatio` 0.58 | glyph width/height — wrong value skews every cell |
| `gamma` 0.65, `lumaExposure` 1.2 | luminance → ramp mapping. Mush usually means gamma too high |
| `minimumGlyphIndex` 1 | floor of the ramp; keeps pure-black cells from going empty |
| `localContrastStrength` 0.2 | per-cell contrast lift (`_ASCII_LOCAL_CONTRAST` keyword) |
| `blackPoint` / `blackKnee` | crush control on the dark end |
| `colorGain` 2 / `colorLift` 0.12 / `preserveSourceColor` | source colour carried into glyphs |
| `backgroundColor` / `backgroundOpacity` | the void — design 04 says tinted near-black, never pure black (A9) |
| `glyphColor` / `glyphAlpha` | used when `preserveSourceColor` is off |
| `glyphCount` / `rampCount` | **must match the atlas** (16 / 12). Mismatch = luminance maps to the wrong tiles |
| `edgeSensitivity` 0.55 | picks the 4 directional glyphs on normal/depth edges (design 05 A14) |
| `depthFadeDistance` 42 | distance fade (A6) |
| `ditherStrength` 0.06 | per-cell dither against banding (A1) |

Shader keywords: `_SOURCE_MAIN_TEX` (offline `Graphics.Blit` path vs URP `_BlitTexture`), `_ASCII_LOCAL_CONTRAST`.

## Debug order when the image is wrong

1. **No glyphs at all** — is the feature on `PC_Renderer.asset` and is there exactly one `AsciiRuntimeController` in the scene? Re-run `Dark Fantasy/Install ASCII Feature` (idempotent).
2. **Wrong glyphs / inverted ramp** — `glyphCount`/`rampCount` vs the actual atlas. Rebuild atlas, then re-run `Apply Design 04+05`.
3. **Grey mush** — gamma/exposure, then `localContrastStrength`.
4. **Banding in gradients** — `ditherStrength`, and check the atlas warning: the builder logs when two ramp steps differ by <2% coverage (design 05 A8 — the ramp is sorted by *measured* pixel coverage, not by taste).
5. **Blocky/aliased upscale** — expected: `Apply Retro Render Settings` sets renderScale 0.5 + point upscale, no MSAA/HDR.
6. Then look at the actual frame: `Unity_Camera_Capture`. Numbers lie about a look; the picture does not.

## Editing the shader

`Assets/AsciiRenderer/Shaders/AsciiGlyph.shader` is vendored — a change there breaks upstream parity and its EditMode tests (`AsciiShaderTests` checks properties and keywords exist). Add a property only together with its `AsciiSettings` field, its `Apply()` line, and its test. `read_console` for `Shader error` after every save.

## Design trace

Values here come from `design/04-palette.wip.md` and `design/05-render-artifacts.wip.md` (14 artifacts: symptom → cause → fix, referenced as A1…A14). Fixing an artifact means: change `ApplyDesignPalette`, re-run the menu item, capture the frame, then update the design file and flip its status suffix. See the `design-notes` skill.
