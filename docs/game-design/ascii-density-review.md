# ASCII fixed-canvas review — 2026-11-03

Accepted by user: fixed internal canvas and moderate ASCII. User requested several densities on the same scene before choosing the final look.

Review only: PortalFloor, camera (8,1.7,0), facing left, FOV 70, target 1920×1080. Three candidates: 160/240/320 columns; all use existing prefab settings with only columns changed. Composite is 55% original + 45% ASCII in the GPU shader. Original and current 640-column pure ASCII are controls. Full-size PNGs, comparison sheet and HTML are in output/ascii-density/.

240 columns is the current recommendation, not an accepted final preset. 160 has more obvious coarse marks; 320 retains finer structure. Review was visually inspected after successful Unity batch rendering. No scene or prefab assets were saved.

Limitations: this is an editor-only fixed-target prototype, not runtime fixed-canvas integration. Static images do not validate movement, unknown-object hints, other aspect ratios, downsampling, UI isolation or performance. Target dimensions and 45% strength are hypotheses. Physical monitor differences cannot be eliminated by a render target.

Next: obtain density choice, then implement the owned runtime target and presentation pass, preserve UI and unknown '?' readability, and validate identical views at 720p/1080p/1440p/4K plus camera motion.

## Selection, 2026-11-03

User selected B (240 columns) and authorized runtime integration and resolution/motion checks. See [runtime settings and architecture](ascii-runtime.md). Earlier recommendations above describe the comparison stage.
