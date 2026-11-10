# Portal restoration and ground overlap correction — verified candidate

Worktree: `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout`.

Confirmed ground causes: retained plateau render triangles under new road skin; ProBuilder restoration discarded direct visual mesh replacement after reload; imported portal floor overlaps road by 4–7mm. Ground author created plain persistent visual children and removed only redundant plateau render triangles, retaining original colliders. No live Damp hollow patches were found; none removed.

Portal render-only floor surgery isolates low horizontal triangles (all world y<.15, centroid y<.09, absolute normal y>.7) and subtracts exact aperture XZ rectangle x[-2.8,2.8],z[-103,-99]. Other triangles preserve original normals. Original2068 triangles;112 eligible floor triangles clipped; final2088 after subdivision. Original MeshCollider unchanged. Interior sample rays no longer find low stone over the road; exact footprint boundary still coincides by design.

Verification: native GroundSurfacePartitionTests2/2 passed. Play 20:48 road160 controller steps max error.0173m, heights.04–.10; forecourt seam error0. Play20:51 portal238 steps passed; main and foot routes553 steps each,error0; cliff guard passed; seal expected quest-gated response passed (no successful teleport forced). Ground visual children and trimmed mesh persist after Play/test scene reload. Sign prefab/materials, palette shader and PC pipeline hashes unchanged.

Evidence under worktree: `output/ground-overlap-audit/after-reload-surfaces.txt`, `tests.xml`, `portal-ground-low.png`, `cliff-edge-224.png`, `ground-fixed-native224-walk.mp4`. Walk is actual Play with scripted CharacterController.Move, silent native398×224 frames enlarged nearest-neighbour; not human input, wagon/pursuit or travel-time validation.

Portal: added roof coping disabled; neutral authored gray stone and local blue spill; bounded3D cloud with opaque central backing. Shader depth fix ensures player/foreground occludes cloud. Depth foreground and intersecting-cube images recorded. Initial coarse contrast revision rejected as blurry; restored medium flowing field pending final rear fit and runtime clip.

Initial rear/side defect was confirmed: asymmetric Meshy throat with protruding1.4m VFX envelope. Source topology closed manifold did not imply visually enclosed rear wall; floor trim did not affect upper arch. The subsequent structural correction is below. No user artistic acceptance claimed.


Rear fit correction: actual continuous imported throat is shallow around z=-100.7, unlike total model bounds. Added real stone return mesh around aperture: inner width5.5,height5.1,spring3.1; outer width6.5,height5.75; depth.9 centeredz-100.8. VFX envelope width5.6,height5.1,depth.7 same centre overlaps lining by.05 per side and is fully contained in depth. No new colliders. Rear/side native shots show no projecting magic slab and a continuous stone inner opening. Original outer decorative Meshy roof asymmetry remains, not an exact concept match. New mesh/material assets are persistent and helper is repeatable.


Final rear closure extends return into a real masonry spandrel bounded x±4.4 with roofline y=6.2−.34|x|; inner aperture unchanged. This closes upper sky slits and backs old left recesses with stone. Mesh asset updates use explicit Clear/vertex/normal/UV/index assignment preserving GUID, after native CopySerialized-only GPU update proved stale. Rear/side closure persisted through actual Play exit and scene reload (post-reload captures in ground-overlap-audit).

Final runtime evidence: `output/portal-restoration-r4/portal-runtime-fixed-orbit.mp4`,144 native960×600 frames; actual Play shader time elapsed10.0676s; first72fixed, then42°orbit. Silent24fps encoding6s, no manual shader advancement. `before-after.png` uses same native front camera. Existing Readable398×224/358×224 stills available. Depth foreground/cube-intersection tests pass visually; shader compiler flags false. Ground runtime video remains as above.

Limitations: stone rear spandrel is plainer and larger than ornate concept; existing Meshy detailing/roof asymmetry retained. VFX64-step volume GPU frame cost/full build unmeasured. No complete wagon/pursuit test or successful quest return teleport. No global lighting/exposure/palette changes; local portal light/material changes intentional. Accepted sign unchanged.

Final delivery: integrator confirmed saved Edit Mode, no queued requests and released Unity. Root inspected final rear and representative runtime frames. Real-time-duration encode is output/portal-restoration-r4/portal-runtime-realtime.mp4 (10.083333s versus measured capture 10.0676s; irregular source capture cadence). Diagnostic cube remains visible in the evidence clip for foreground occlusion validation. Rear closure verified; rear masonry is visually simpler than concept.
