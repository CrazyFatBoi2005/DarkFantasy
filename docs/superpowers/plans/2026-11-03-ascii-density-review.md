# Fixed canvas ASCII density comparison

**Goal:** Choose a readable moderate ASCII density from identical PortalFloor captures.
**Approved direction:** Fixed internal canvas and moderate ASCII; final density remains open.
**Architecture:** Editor-only review renders the same camera to 1920×1080. A linear GPU composite retains 55% original scene and 45% existing ASCII result. Compare 160, 240, 320 columns with original and current 640-column pure ASCII. No runtime preset is replaced before selection.

- [x] Isolate work with Herdr; preserve main checkout changes.
- [x] Add reproducible camera capture and review-only blending shader.
- [ ] Execute in Unity with graphics enabled; inspect outputs for empty frames and shader errors.
- [ ] Provide full-resolution comparison and identical enlarged crops.
- [ ] Record candidate settings and limitations; let user select density before runtime integration.

Runtime follow-up: render world and ASCII into an owned fixed-resolution target, then present to the display; keep UI outside the target. Wide aspect handling and downsampling require runtime checks. Static review does not prove temporal stability or runtime resolution invariance.
