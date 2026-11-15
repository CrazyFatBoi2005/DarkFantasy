# PSX visual comparison

User requested several PSX variants after suggestions: reduced color depth, ordered dithering and distance fog. This is a preview study; no runtime default change is approved.

- [x] Create isolated Herdr checkout from current main.
- [x] Clone current ASCII shader into an editor-only study shader. Keep 240 columns and 45% style; exempt unknown-object hints from color/fog changes.
- [x] Create reproducible fixed 1920×1080 captures in PortalFloor and DarkFantasy_Test.
- [x] Inspect current/soft/raw/fog outputs, check render log and differences.
- [x] Publish full-size images, labelled comparison sheets and exact settings for user selection.

Candidates: current unchanged; soft32 steps/channel with45% ordered dither amplitude; raw12 steps/channel with90%; fog24 steps/channel,60% amplitude, cold purple distance fog5–30m with82% maximum blend. Quantization is in approximate perceptual space. Values are artistic hypotheses. No claims about hardware-accurate PS1 emulation; no vertex snap/affine/texture replacement in these studies.
