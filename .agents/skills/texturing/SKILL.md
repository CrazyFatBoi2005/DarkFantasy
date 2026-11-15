---
name: texturing
description: Texture or retexture an existing DarkFantasy mesh from a visual reference. Use for PSX base color, reference projection, wood and metal wear, UV baking, or choosing an atlas size. Defaults to local Blender.
---

# Texturing an existing asset

Read the [DarkFantasy model standard](../darkfantasy-model-style/SKILL.md) and [approved palette](../../../docs/game-design/color-palette.md). Use local Blender for free work. If Meshy is explicitly requested, follow the [Meshy workflow](../../../docs/game-design/mesh-generation-defaults.md).

1. **Lock the sources.** Record the input mesh, official reference and any close-ups. Leave originals untouched and write to a new versioned folder. If multiple sessions produced similar files, compare hashes for identical files and decoded pixels for visually identical references with different encodings.
2. **Read the reference by part and scale.** Name what each region contributes: broad hewn planes on the wooden grip, irregular grain along its axis, interrupted wear on iron edges, darker unworn flats. Use actual reference patches where they line up with the surface, rectifying perspective if useful. Exclude background and prominent baked lighting. For unseen faces, continue the same material logic without cloning distinctive marks. Uniform stripes, full-length bright edges and all-over procedural noise erase what makes the reference specific.
3. **Separate relief from paint.** Keep the original mesh for a texture-only task. If the brief calls for a recognizable physical split, gouge or chipped contour, put that change in the affected part of a copy. Align the painted marks with the relief so a second phantom crack does not appear. Preserve unrelated parts, pivot and fit.
4. **Bake base color.** Reuse valid UVs; unwrap a copy if the mesh has none. Bake color without scene shading. Use **64×64 as the default PSX prop atlas**. If an essential feature fails to read at gameplay scale, first simplify the texture or give that region more UV space. Increase resolution only when a matched comparison shows a clear need. Pad UV islands at final resolution and use nearest filtering for review. Skip extra maps unless they serve the brief.
5. **Review the exported model.** Show the reference-facing and reverse views at matching scale. Compare candidate atlases at the intended on-screen size; choose the smallest one that still reads. Confirm the material boundary, worn edges, dominant grain and physical damage; check UV bleed and verify texture embedding, bounds and any mesh changes. Where possible, confirm in Unity at 224 lines under normal light and a lantern. Label a downscaled Blender preview as such.

The well crank is the reference case: the first pass looked like two colored pencils because it used procedural stripes and soft noise. The stronger pass transferred irregular grain planes and edge wear from the reference, cut the split only into the wooden grip, and judged the bake from both sides. For the crank, the user chose **64×64** over 128×128 and 256×256 for the stronger PSX look.
