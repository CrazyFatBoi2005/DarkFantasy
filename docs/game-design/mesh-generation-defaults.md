# Meshy generation preferences and PSX budgets

2026-11-03. Standing user instruction: run paid Meshy generation on explicit generation commands only; choose the simplest cheapest suitable model and 1000 triangles for the next base generation (latest November 3 instruction, supersedes 3000). Preparing concept images does not authorize a 3D generation task.

## Required Meshy workflow

Before executing a Meshy task, read the official [Meshy 3D Generation skill](https://github.com/meshy-dev/meshy-3d-agent/blob/main/skills/meshy-3d-generation/SKILL.md) and its linked recipe for the operation. Keep the project defaults and authorization above. Use the connected Meshy MCP when it exposes the required operation; for CLI commands, read the official [Meshy CLI skill](https://github.com/meshy-dev/meshy-cli/blob/main/skills/meshy-cli/SKILL.md) and verify flags against the actual CLI. The official skill guides the operation; it does not require switching a working connector or submitting a paid job.

- **New mesh:** Use the approved master reference. When the task ends at concept art or master preparation, stop at image delivery.
- **Existing mesh, texture only:** Use Retexture. Reuse valid UVs and apply the new texture to the original model when practical. Check the imported result against the original geometry and material brief.
- **Local or free texturing:** Work on the existing mesh in Blender. Start with part masks and base color; for a matching view, project it onto the corresponding surfaces and bake into the existing UVs. Paint uncovered surfaces from the material brief. [Blender Texturing](https://github.com/EL4CTEO/blender-skills/blob/main/skills/blender-texturing/SKILL.md) covers painting and baking; [Blender Expert Skills](https://github.com/edemaistre/blender-expert-skills) pairs texturing with UV and bake checks. Check version compatibility before using their scripts.

## Verified connection and pricing

Direct meshy_mcp_server tools are available. meshy_check_balance succeeded read-only on this date. No credit-consuming task was launched. Official API pricing checked at https://docs.meshy.ai/en/api/pricing and parameter reference at https://docs.meshy.ai/en/api/image-to-3d.

At time of verification, meshy-t2 and meshy-t2.5 single-image Smart Topology both cost 5 credits mesh-only, 15 with 2K/4K texture, 20 with 8K. meshy-6-lite is also 5/15, but requires the standard pipeline rather than direct Smart Topology count. Default proposal is explicit ai_model meshy-t2, model_type smart-topology, target_polycount 1000, topology triangle. Target count is an actual triangle target for this mode, unlike ambiguous general UI wording. Do not use retired lowpoly/T1 route or latest implicitly. Recheck pricing if it changes or the requested task differs.

Polycount reductions do not reduce the per-generation price in the verified pricing table. Lower counts serve style and runtime budgets, not a cheaper task. PBR, 8K textures, Ultra geometry, remesh, rigging and animations are not added without task scope authorizing them. Intended use is Unity; choose required export formats before generating to avoid paid conversion later.

## PSX art direction

User supplied skeletal knight/skeleton references as fidelity examples: coarse low-poly geometry, broad planes, low-resolution painted diffuse color and deliberately limited fine detail. They do not request replacing the zombie with a skeleton, armor or a realistic human. Current small compact zombie identity, asymmetric eyes, bald intact round head, plain tunic and bare feet remain.

Mouth is toothless plain dark opening, no visible socket pits, no detailed gums/interior. Nose is a centered muted pixel-painted mark, not a high-contrast anatomical aperture. Future tooth slots are invisible authoring points, one shared simple tooth, random free slot on acquisition; count remains unapproved.

## Budget proposals, not overrides

- Current base target: 1000 triangles, explicitly chosen by user on November 3.
- Increase above 1000 only if inspection shows lost fingers, face silhouette or failed joint deformation; a higher budget is not automatically authorized.
- A 500–700 triangle base remains an optional later experiment, not the current target.
- Accessories are separate; final dressed character budget is measured in actual exported triangles.

Do not arbitrarily crush all geometry to force PSX style. Keep loops for joints and silhouette-defining head/eyes, spend fewer triangles on flat tunic and cosmetic seams. Round/intact scalp means no tuft/hole; it does not demand dense smooth geometry.

For texture integration, a 128–256 px nearest-filtered diffuse atlas is a proposed PSX starting point; 512 px is an alternative if face readability suffers. These are artistic hypotheses, not Meshy's available native generation sizes. The API's minimum base-color output here is 2K; producing a small game atlas is a later integration step. Do not claim 256 px was generated natively or resized unless actually done.

## Validation

Inspect exported counts, silhouette, asymmetric eyes, separate limbs, empty mouth, nose readability, rig deformation and accessory fit. A generated image does not establish actual topology. Compare at intended game camera scale, through ASCII rendering where applicable, not only a close-up studio viewer.

## Latest hand requirement — November 3

Both hands must have the same simple separate digits, not one claw/mitten and one fingered hand. Working reference interpretation: five digits per hand (thumb plus four fingers), short low-poly shapes with readable gaps, no nails/knuckle detail. Five is an artistic interpretation of ordinary fingers, not a confirmed anatomical design rule if user chooses otherwise. Favor correct mirrored hand anatomy over sacrificing fingers to an arbitrary lower count. Validate the actual generated mesh; an image prompt does not enforce 1000 exported triangles or correct fingers.
