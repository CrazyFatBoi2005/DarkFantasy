# Portal R5, environment and scene look integration

Implemented in existing codex-franks-farm-blockout checkout; no commit/push, no additional paid calls by integrator.

- Replaced active old portal and patch masonry with locally repaired, mirrored Meshy retopo: **1990 triangles**, 5072 imported render vertices. Native front/rear show closed masonry and open passage. World dimensions 9.6 × 7.22 × 5.72m. Existing volume remains contained. Minor jagged side faceting remains, not exact master fidelity.
- Preserved seal components and moved buried return seal onto reachable front face at (-2.98,1.45,-98.57). Cart bounds 2.4 × 2.1m passed central aperture probes; this is not a driving simulation.
- Integrated actual spawn-side cliff, valley/river, rear world and denser forest. Corrected cliff UV/winding and removed confirmed unsupported old trees/rocks. Large distant shelf was triangle-picked as the new river, retained. River far straight boundary and flat distant appearance remain first-pass limitations.
- Wind configured on359 plants,307 active during runtime capture. GPU vertex motion leaves plant transforms/colliders fixed; measured maximum root displacement0m.
- Applied scene-specific look: palette strength .70 (before .91), bloom intensity .18 / threshold .80 / scatter .55, vignette .12 / smoothness .55. Exposure and eight palette stops preserved. Optional colour and temperature overrides default off. Profile: Assets/Game/Art/FranksConveyorLook/FranksConveyorSceneLook.asset. Selected FranksConveyor | Look in Inspector for user adjustments.

## Evidence and verification

All paths below relative to worktree output/portal-r5/.

- look-comparison.png and look-before/after-{portal,forest,river}.png: matched398×224 camera/light/shader time, actual player grade and copied URP postprocessing/volume mask. No global lighting edits. Comparison precedes obsolete rock cleanup; runtime final river includes cleanup.
- runtime.mp4: actual Play, three fixed controlled cameras (portal,forest,river),180 native398×224 frames over9.969374s, silent. Encoded source18.055296fps then24fps output to preserve elapsed time. Live shader time, no manual animation advance. Representative frames runtime-frames/0000.png,0090.png,0179.png. This is controlled camera evidence, not player-input traversal.
- tests.xml: **4/4** relevant native EditMode tests (wind2, look1, coast1), no full-suite rerun.
- play-smoke.txt: observed spawn(0,.04,-94), actual CharacterController.Move across portal238 steps toz-88.72, Y .0394.. .10, pass. Existing seal without required sheep correctly stays Arrival and reports expected gate; successful quest teleport untested.
- route-play-smoke.txt: both main/foot553 controller steps each, zero horizontal deviation, Y .065.. .10, pass; existing north cliff guard z-52 stops atx13.95 beforeedge15. New spawn-side guard was covered by geometry/coast tests, not separately driven against in Play.
- Preserved accepted sign prefab/materials, palette shader and PC pipeline asset hashes all match saved baseline.
- final-state.txt: saved EditMode, final Inspector selected. Play exit restored serialized scene. No pending request files. Native CUA confirmed Play button inactive and scene without dirty marker.

No GPU benchmark/full-build performance claim. Unity displayed existing graphics ring-buffer warning during final UI verification; no new owned shader compile failures reported. Source helpers remain authoring utilities, not new gameplay rules.
