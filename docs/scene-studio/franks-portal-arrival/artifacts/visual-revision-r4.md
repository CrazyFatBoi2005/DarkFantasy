# Visual revision r4 — 2026-11-08

## Approval and production
User explicitly approved `design/concepts/magical-sign-r4/proposal-r4.png` and requested Unity implementation, matching volume of magic/letters, side-by-side concept/result and video showing shimmer and letter movement. This supersedes pending status below for the sign only. Portal and freight visuals remain unresolved. No new paid API authorization. Integrator owns builder/prefab/scene and live Unity; art_audit owns glyph meshes/motion; independent_judge owns cloud/contour shader/helpers; root independently judges the combined result. Functional navigation and palette remain fixed.

User rejected r3 portal/sign appearance despite functional tests. Do not treat technical passes as artistic acceptance.

## Required by user
- Portal: visibly deep, dense, glowing and flowing magic VFX; planar sprite appearance unacceptable.
- Sign: luminous arrow outline surrounding a deeper magical cloud. Actual 3D text sits **inside** the magical sign, with outline, textured faces and individual letter motion. Maintain readable Frank's Farm, Gothic forms and scythe-like F capitals; retain navigation target behavior.
- Attached MAGIC STONE reference supplies bevel/extrusion/outline character, not its gold or purple palette. Preserve darker blue accent and palette C.
- New concept first; no additional Meshy spending authorized.
- Freight room r8 is rejected: pattern still not symmetric to the door. Preserve approved black stone/circular idea, but do not implement current concept. Next diagram must explicitly align floor center and bilateral pattern to the door seam.

## Production distinction

New sign concept: `design/concepts/magical-sign-r4/proposal-r4.png`, generated with built-in image_gen, pending user approval. First generation physical metal rim rejected by director; revision replaces it with luminous flowing magical strands. Static front/side concept does not prove motion or game-resolution readability. Prompt intent: right-pointing magical arrow outline enclosing deep blue cloud, recessed extruded Gothic Frank's Farm with scythe F, dark outline, textured ashen-blue faces, no metal frame, no gold, muted forest, front and side views. No implementation approved from this image yet.
Portal depth must be visible during a camera orbit; isolated luminous planes do not meet the brief. Thick text needs side faces and depth occlusion, not merely duplicate flat labels. Cloud must not erase lettering or the arrow tip. Letter motion must preserve reading and the arrow's pointing direction.

Integrator finishes only safe verification and saving of existing work. VFX author prepares feasibility without new scene mutations while concept awaits acceptance. r3 test result: 35/35 focused EditMode tests passed; this does not verify runtime disable dispatch or artistic quality.


## 2026-11-08 — sign r4 implementation accepted; ground rejected
User accepted the actual sign with “табличка окей” after Unity comparison and videos. Preserve its current appearance; remaining earlier stylistic deviations are no longer blockers to acceptance. Mandatory feature-review-and-fix started for correctness/architecture/performance/test coverage. User rejected ground textures as ugly and boring; ground material direction is now next art scope. Ground concept pending, no new ground look approved yet.
