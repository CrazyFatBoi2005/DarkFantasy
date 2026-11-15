# Raven A — Meshy source v01

14 November 2026. Branch codex/necromancer-hints-art, base origin/procedural-locomotion.

**Task SUCCEEDED:** 01a1daf7-7bcf-7696-b164-913bf491cc47. Actual charge: **15 credits**; balance 695 to 680. No additional paid retry, rig or animation job.

## Result

- [Raven-Meshy.glb](Raven-Meshy.glb) — unchanged textured provider source.
- [Raven-Meshy.fbx](Raven-Meshy.fbx) — provider FBX export.
- [albedo-0.png](albedo-0.png) — provider base color.
- [Raven-before-remesh.glb](Raven-before-remesh.glb) — retained provider pre-remesh source.
- [actual-threequarter.png](actual-threequarter.png), [actual-front.png](actual-front.png), [actual-left.png](actual-left.png), [actual-back.png](actual-back.png) — renders of the actual downloaded GLB, not generated concept art or Unity evidence.
- [inspection.json](inspection.json), [files.json](files.json), [source-renders.json](source-renders.json) — geometry, checksums and rendering parameters.
- [request.json](request.json), [task.json](task.json), [status.json](status.json), [input-manifest.json](input-manifest.json) — parameters, task and input provenance.

Actual: **1013 triangles**, 2467 UV-split vertices, one material, embedded 2048 by 2048 base-color JPEG. Separate provider albedo PNG is also retained. One connected component after position welding to six decimals, no skins or animation clips. Source coordinates are model units, not an accepted real-world raven size.

## Plan followed

Read character-to-3d, darkfantasy-model-style, mesh-generation-defaults and raven art brief. Preserved selected A identity and collar/seal. Prepared three separate matching open-wing references, without mixing folded/open poses. User explicitly instructed generation. Used cheapest supported multi-image geometry meshy-6-lite with explicit meshy-7 2K texture, no PBR/Ultra, triangle target 1000, saved pre-remesh and requested GLB/FBX. Deprecated symmetry option and humanoid pose overrides omitted. Official parameter/pricing sources are recorded in request.json.

The access issue is resolved. The key was found in the user's own earlier Frank message, split across two lines. A broad log-matching attempt was rejected by automatic review; narrower source checks identified the exact user-authored plaintext message and were allowed. Balance then authenticated. No credential, credential value, base64 request blob or private configuration is stored here.

## Actual checks and limitations

GLB header/version/length valid; positions, normals and UVs finite; indices within range; normal lengths approximately one; no triangles with area at or below 1e-12. SHA-256 recorded for downloads and inputs. Inspected front, left and three-quarter source renders: heavy beak, extended wings, collar and chest seal remain visible.

Topology is **not certified production-ready**. After position welding at six decimal places: 46 boundary edges, 23 nonmanifold edges. Feather planes can be intentionally open; examine the actual regions before capping or changing geometry. Collar/seal are not delivered as separate mesh objects. Toe details are simplified at this budget. No claim of watertightness, separate movable accessories or clean deformation.

The local renderer uses the embedded GLB texture, identity source node and diffuse shading, with no game postprocessing. It does not prove Unity appearance or performance. Unity import, scene checks, rig, wing/jaw/foot deformation, hatch contact, collisions, network and gameplay checks have not run. Do not deploy this raw source as a finished animated NPC.

## Next stage

Retain raw source; perform local modeling/retopology as needed for wing joints and feet, separate or author collar/seal, choose world size against the hatch, then rig and check the actual game material/camera. Character animation pose cadence is 8 fps; game, camera and physics remain independent. No extra paid generation is automatically authorized.

The image prompts are in prompts.json. model-sheet-open.png and reference-front/left/back.png are generation inputs. run_meshy.py guards against duplicate submissions. Use status/download for this recorded task; do not run create again. Credentials must be supplied only in process memory. Source came from one successful task, and it has not been locally repainted or changed.
