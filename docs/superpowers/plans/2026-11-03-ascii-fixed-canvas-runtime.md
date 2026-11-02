# Fixed canvas ASCII runtime implementation

**Goal:** Deliver approved B (240 columns, 45% ASCII) with display-independent world rendering and clear UI.
**Architecture:** Controller owns camera target lifecycle and per-camera shader settings. AsciiFixedCanvas redirects main world camera to fixed-height texture and presents beneath native UI. Shader retains original detail except unknown hints.
**Tech stack:** Unity 6 URP, C#, HLSL, uGUI.

- [x] Add validated fixedCanvas/canvasHeight/styleStrength settings and controller binding.
- [x] Add target ownership, resizing, camera replacement and cleanup in AsciiFixedCanvas.
- [x] Blend source detail and ASCII; preserve hidden identity and head-impact effects.
- [x] Update shared prefab/settings table and legacy test scene.
- [x] Add resolution invariance and camera-target lifecycle tests; extend shader bypass orientation check.
- [x] Run scoped renderer suite, standalone resolution captures, motion pass and disable/re-enable checks.
- [x] Inspect captures and publish local review video/report.
- [ ] Integrate verified changes into main checkout, preserving unrelated edits, and update handoff.

Reproduce: AsciiCanvasValidation.Build builds PortalFloor-only development app. Launch with -asciiSmoke and ASCII_SMOKE_OUTPUT directory to write requested/actual screen sizes, fixed target sizes, target hashes, native UI screenshots, 60 motion frames and lifecycle checks. This diagnostic path is opt-in. Main gameplay boot does not execute it.
