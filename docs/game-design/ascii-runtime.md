# Fixed canvas ASCII — accepted preset B

On 2026-11-03 the user selected B: 240 columns at 16:9, 45% ASCII and 55% original scene. The user authorized runtime integration and resolution/motion validation; parameters can be retuned later.

The scene's AsciiRuntimeController owns an AsciiFixedCanvas at runtime. Only the enabled main base camera on display 0 is redirected to its owned target. Internal height is 1080, width follows display aspect; 16:9 always renders at 1920×1080. Wider screens expand horizontally with proportional extra columns, preserving vertical field of view and glyph scale. A bilinear screen-space surface presents this texture beneath ordinary UI, through a separate empty camera. Interface resolution follows the display. Offscreen portrait cameras and externally owned targets are excluded.

The existing ASCII shader blends original full-resolution scene detail with ASCII in linear space. Unknown-object '?' cells bypass blending to conceal identity. Head-impact distortion applies to the retained scene and ASCII together. No time-dependent dither is added. The prefab and approved-settings table carry the same settings; the older plain controller in DarkFantasy_Test is updated too.

Tune columns, canvasHeight and styleStrength on the shared AsciiRendererB1 prefab; keep AsciiRendererPrefab.ApplyApprovedSettings in sync. Toggling fixedCanvas returns the main camera to direct rendering. Disable, camera replacement, resize and scene unload release owned resources without claiming external RenderTextures.

Validation details are recorded in output/ascii-runtime/captures/report.txt and the runtime handoff. Scope: desktop primary display, single local world camera. Split-screen, XR and secondary displays are outside this implementation. Scaling cannot remove physical display brightness/color differences. A static fixed canvas does not eliminate glyph changes when moving scene geometry crosses cells.

## Validation, 2026-11-03

- Standalone macOS development player: actual screen and PNG dimensions verified at 1280×720, 1920×1080, 2560×1440, 3840×2160 and 2560×1080. World target remains 1920×1080 at all four 16:9 sizes, and 2560×1080 at ultrawide.
- Native 24px UI text remains visible above the presentation surface.
- 60 moving camera frames recorded; contact sheet inspected for missing frames/black output and video generated.
- Disable restores a null world target; re-enable restores fixed rendering. No errors/exceptions in the successful player run.
- Scoped EditMode renderer suite: 60/60 pass, including new size/ownership tests and source-preserving blend orientation. Updated material defaults to explicitly serialize new style strength and existing head-impact vector; color checks use the framework's floating-point tolerance.
- Static world-target differences between display sizes average about 0.10/255 per RGB channel; hashes are not identical. Small temporal shading variations remain, while grid and composition stay fixed. No hardware performance or cross-platform color equivalence claim.

Artifacts: output/ascii-runtime/resolutions.jpg, motion.mp4, captures-v2/report.txt, editmode-final.xml. The first diagnostic run lacked a camera in standalone PortalFloor; its harness was corrected and the successful run is captures-v2. Initial macOS build also required a temporary microphone usage description because the existing voice module references Microphone; no microphone access was requested.
