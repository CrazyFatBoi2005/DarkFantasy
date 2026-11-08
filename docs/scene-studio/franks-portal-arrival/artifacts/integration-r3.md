# Portal/approach r3 — integration in progress

Operator: arrival_integrator, sole Unity editor lease from root. Checkout `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout`. No live Blender use; separate headless Blender only. No paid API jobs by integrator.

## Model audit and preparation
Source Meshy FBX in main `design/concepts/portal-stone/meshy/portal-r3.fbx`: 582 vertices,998 triangles, no UV. Clay headless front/back/side/oblique evidence main `output/portal-r3-model-audit/`. Frontal architectural masses broadly follow approved stone-only master; excessive generated depth did not: raw bounds width1,depth.982,height.649. Corrected width9.6,height6.25,depth1.8 metres; preserves original width:height ratio. Added metre-based planar UV. Weld/recalculated normals and thin .055m inward shell lining: actual2068tri, no nonmanifold/boundary edges in headless audit, aperture remains open. Solidify even-offset initially produced invalid spikes; rejected and corrected to direct normal-offset, then imported instance refitted. This failed candidate was not accepted.

Unity asset `Assets/Game/Art/PortalArrival/PortalStoneR3.fbx`. Local stone coping meshes cover the upper seam; existing weathered limestone used with larger UV scale. Local muted-blue spill lights on stone only, no global lighting/exposure changes. Generated stone fidelity remains an approximation; not identical to the master.

## Integrated candidates
- Curtain from VFX owner `PortalCurtainBuilder`: opaque depth-writing backing, layered directional folds/parallax. Native shader audit no messages. No collision on curtain.
- Sign from root/VFX source: solid arrow body + camera-facing inscription carrier, unambiguous tail/point corrections. Instance scale.8, mount(3.4,2.45,-91.7), separate target Transform(-4,0,-80) on actual next bend. Source navigation unchanged. All18 sign/facing tests passed19:11:29, output/magical-sign-v2/tests.txt and tests.xml.
- Portal local road: broken variable-width dark ruts, compacted gray/olive mid-surface, irregular verge, embedded shoulder stones and damp pockets. Underlying terrain retained. It remains visually flatter than the concept; no claim of final art acceptance.
- ForestApproach1.3 native applied19:09:26; two-path continuity1356 samples0 issues. This source belongs to art_audit, not integrator.
- Approved HouseApproachDressing native applied; source belongs to art_audit. Existing door/gameplay retained. Actual house-front224 screenshot available.

## Evidence, with limitations
All paths below relative to worktree:
`output/portal-arrival/r3-before.png`, `r3-after.png` same technical camera1280×800.
`output/portal-arrival-r3/after-arrival-sign-224.png`, `after-exit-224.png`, `after-bend-224.png`, `house-front-224.png`, `forest-bend-224.png`, `forest-cliff-224.png` native398×224 via existing Readable renderer, eye-height1.65m. Non-sign TMP authoring labels temporarily hidden only for captures and restored. Player actor visible: these are editor-rendered review views, not live player screenshots.
`cliff-probe-224.png` at(35.5,1.7,-52) failed to reveal drop because a rock occluded it. Root authorized a scoped cliff repair assigned to art_audit; not completed in these frames.
`motion/` and motion.txt contain native moving-camera frames. Motion is editor camera with deterministic shader time/actual scene assets, not a gameplay walkthrough or audio capture. Latest rerender pending after final source changes.

## Pending
Play collision smoke portal→junction + both forest paths; reapply cliff helper/forest when owner hands off; rerender motion and final native frames; independent art review. Do not infer user acceptance from technical passes or previous rejected r2 review.

## Runtime and motion evidence at 19:21

Latest actual Unity mesh2068tri, bounds(9.59,6.25,1.80); five capsule lanes and hypothetical cart envelope clear. Native Play smoke now starts **behind arch at z=-103**,238 CharacterController steps through actual stone aperture to z=-88.72: PASS. Source locomotion disabled only transiently to remove competing input; does not measure keyboard movement/time. Original observed spawn(0,.04,-94). Existing seal.Use() still returns expected no-sheep gate/Arrival unchanged; successful teleport not forced.

ForestCliffReveal + ForestApproach1.5 integrated by native editor helpers. Static1356 floor samples0issues; coast rays z=-60,-56,-52,-48 retained-floorTrue/unsupported-top-colliders0. Actual Play controller553steps on each main/foot route: horizontal error0, Y≈.065..10, both PASS. A further100 eastward movement steps at z=-52 stop against cliff guard at(13.95,.06,-52.04), edgeX15, no fall: PASS. `route-play-smoke.txt` and `play-smoke.txt` in output/portal-arrival-r3 contain results.

Native moving footage `output/portal-arrival-r3/portal-sign-r3-motion.mp4`:192 Unity-rendered398×224 frames,24fps,8s, nearest3× presentation scale. First4s camera moves across portal, second4s around sign; deterministic shader time and actual Unity particle simulation. No audio, no player-input walkthrough. Sampled frames0000/0095/0140/0191 inspected: opaque curtain, readable camera-facing inscription and visible arrow depth. Camera can intersect the nearby sign at the end of first segment; this is review footage, not a polished trailer.

Actual `cliff-main-path-224.png` and `cliff-forward-224.png` now show fenced open valley, replacing original all-rock occlusion. View still does not strongly communicate30m drop from road centre; a closer road-edge downward look is under review. Do not call this final art acceptance.

## STOP / user rejection at 19:26

Root relayed explicit user rejection of current portal/sign visuals. Further portal/sign polish stopped. r3 is a saved rejected candidate, **not accepted final art**. New direction requires concept first: truly deep portal VFX; luminous3D arrow outline with deep magic cloud; extruded Gothic outlined/textured/animated letters INSIDE the volume; no detached camera-facing text. Current per-camera inscription implementation remains only as saved rejected r3 pending replacement. Do not infer art approval from35 passing tests. Freight visual concept r8 also rejected; no freight visual build applied by integrator.

Safe final state: FranksConveyor saved via Unity, Edit Mode, clean title, original Scene view camera. No queued portal/forest/sign request files. Latest combined tests19:24:53 =35 passed/0 failed (sign, facing, cargo, FranksConveyor). One initially failing cargo disable test was corrected by its owner to invoke runtime callback explicitly in EditMode; actual runtime lift-disable dispatch remains untested.

House same-camera comparison available: `output/portal-arrival-r3/house-before-224.png` recovered from untouched `Assets/Game/Art/HouseApproach/Backups/Before_house_dressing.unity`, and `house-after-224.png` current. Own after-shot dark damp foreground reads as polygon; reported to house author without modifying their source. Cliff additional `cliff-road-edge-224.png` still underplays depth; reported to forest author. No further visual mutation after stop.
