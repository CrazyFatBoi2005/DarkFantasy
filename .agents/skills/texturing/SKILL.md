---
name: texturing
description: Texture or retexture an existing DarkFantasy mesh from a visual reference. Use for exact concept matching, PSX 64×64 base color, reference projection, wood and metal wear or UV baking. Defaults to local Blender.
---

# Texturing an existing asset

Read the [DarkFantasy model standard](../darkfantasy-model-style/SKILL.md) and [approved palette](../../../docs/game-design/color-palette.md). Use local Blender for free work. If Meshy is explicitly requested, follow the [Meshy workflow](../../../docs/game-design/mesh-generation-defaults.md).

1. **Lock the sources.** Record the input mesh, official reference and any close-ups. Leave originals untouched and write to a new versioned folder. If multiple sessions produced similar files, compare hashes for identical files and decoded pixels for visually identical references with different encodings.
2. **Read the reference by part and scale.** Name what each region contributes: broad hewn planes on the wooden grip, irregular grain along its axis, interrupted wear on iron edges, darker unworn flats. Use actual reference patches where they line up with the surface, rectifying perspective if useful. Exclude background and prominent baked lighting. For unseen faces, continue the same material logic without cloning distinctive marks. Uniform stripes, full-length bright edges and all-over procedural noise erase what makes the reference specific.
3. **Separate relief from paint.** Keep the original mesh for a texture-only task. If the brief calls for a recognizable physical split, gouge or chipped contour, put that change in the affected part of a copy. Align the painted marks with the relief so a second phantom crack does not appear. Preserve unrelated parts, pivot and fit.
4. **Bake base color.** Reuse valid UVs; unwrap a copy if the mesh has none. Bake color without scene shading. Use **64×64 for the PSX prop atlas**. If an essential feature fails to read at gameplay scale, first simplify the texture or give that region more UV space. Only change resolution when explicitly approved. Pad UV islands at final resolution and use nearest filtering for review. Skip extra maps unless they serve the brief.
5. **Review the exported model.** Show the reference-facing and reverse views at matching scale. Compare candidate atlases at the intended on-screen size; choose the smallest one that still reads. Confirm the material boundary, worn edges, dominant grain and physical damage; check UV bleed and verify texture embedding, bounds and any mesh changes. Where possible, confirm in Unity at 224 lines under normal light and a lantern. Label a downscaled Blender preview as such.

The well crank is the reference case: the first pass looked like two colored pencils because it used procedural stripes and soft noise. The stronger pass transferred irregular grain planes and edge wear from the reference, cut the split only into the wooden grip, and judged the bake from both sides. For the crank, the user chose **64×64** over 128×128 and 256×256 for the stronger PSX look.

## Exact concept match (redesign)

Use this mode when the brief says «ровно под концепт». The selected image is the appearance contract. Geometry, dimensions, pivots and gameplay keep their measured sources; if a generated illustration contradicts those, record the specific difference instead of copying it (for example, an illustrated leaning ladder that must stay vertical in play).

1. Make a coverage table: **visible part → material and value → wear placement → paint / physical detail**. Include every visible component and every required camera side, even details that use no new texture. Lock openings, fit, silhouettes and functional clearances before painting.
2. Match the dominant shapes first: board or stone course count per metre, siding direction, bright and dark masses, roof contrast and the boundaries between materials. Preserve the reference's *locations* of distinctive wear. Use separate face coverage or explicit wear placement if a repeating tile would duplicate the same scar. Do not substitute a generic noisy material of a similar color. Inspect wood at hand and foot distance: break long hairline grain into short irregular patches, and give flooring its own board joints instead of stretching a beam texture across a deck.
3. **Final game textures are exactly 64×64** for this pipeline. Use distinct 64×64 tiles or face atlases where one cannot cover the design. Import at native size with point sampling and explicit repeat/clamp; keep sources separate. Bake material color only. Use actual offsets and thickness for frames, chipped silhouettes, reveals and shadows, without overlaying coplanar faces.
4. Take matched before/after shots in Unity from the reference angles. Inspect at 224 rows and at close range: compare the coverage table item by item; check seams, stretching, texel density, directionality and gameplay clearances. If a reference region is deliberately omitted or cannot be reproduced, report that specific gap. Do not call a similar material, concept illustration or flat material preview the finished asset.

Worked example: [Frank’s house facade coverage and master](../../../docs/game-design/farm/house-material-concept.md).
