# Cold fog and lighting implementation

**Goal:** Integrate the user-selected cold fog plus scene lighting work while preserving ASCII B.
**Approved direction:** User selected cold fog and lighting after PSX studies. Keep240 columns/45% ASCII, no extra palette quantization or ordered dither.

- [x] Add validated fog strength/start/end/color to AsciiSettings, shader/controller and canonical prefab/table.
- [x] Require camera depth for fog; apply per-pixel after ASCII/source blend, exempt unknown hints and retain head-impact alignment.
- [x] Disable native material fog in common-renderer game scenes to prevent doubling.
- [x] Adjust PortalFloor and DarkFantasy_Test ambient/moon/warm sources with targeted YAML property edits; retain positions and geometry.
- [x] Keep builder lighting recipes and MiniGameSetup consistent with camera fog ownership.
- [x] Capture matching before/after interior and character views; inspect near-face and distant readability.
- [x] Run renderer EditMode suite61/61.
- [x] Validate standalone resolution/motion/lifecycle, copy artifacts, integrate without losing unrelated user edits.

Fog:5–30m, maximum0.82, sRGB(0.24,0.22,0.34). Trilight sky(0.16,0.18,0.24),equator(0.13,0.14,0.185),ground(0.055,0.045,0.055). Courtyard moon1.8 and warm torches9.5/range20; PortalFloor moon0.45,hearth5/range22,portal3.2/range10. These remain tuning parameters.
