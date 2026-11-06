# Kostoprav — local diffuse texture review

K01–K06 generated locally without Meshy credit usage. Original source FBX files remain untouched. Six assets / seven texture variants: K06 has independent L and R patch/stitch layouts, not mirrored images. The two glove variants intentionally use the same source geometry; handed geometry and fitting are a later stage.

Each `../Kxx/textured/` contains textured FBX (embedded image), editable Blender file, 256 × 256 diffuse PNG, front/back/side actual Workbench renders, and validation.json. Workbench review uses matte studio lighting with specular highlights disabled. Assets use nearest texture sampling, roughness 1, metallic 0; no normal/PBR maps.

## Visual direction
- K01/K02: matching aged ivory collars, brown binding/clasp areas, dark interior, thin segment seams. Separate meshes retained.
- K03: charcoal brown cloth, russet repair patches, coarse ivory cross-stitches.
- K04: dark brown stitched fabric belt, two beige stitch rows, broad overlap patch.
- K05: dark patchwork leather, ivory clasp, repaired instep, dark sole.
- K06: ochre pale leather, rusty and olive repairs, distinct L/R stitch routes.

## Review limitations
- K01: visible gap in the original collar surface persists. Texture approval does not approve its geometry; review before fitting.
- K03: original neckline is capped, explicitly geometry-blocked. Textured for color review only. No geometry repair performed.
- No wardrobe integration or fit claimed; no asset is artistically approved yet.
- Per-triangle UV islands preserve topology; coarse seams may need artistic refinement after review.

## Checks
`validation.json`: original triangle counts retained (99 / 104 / 121 / 168 / 160 / 208), UV layer and material/image preserved on FBX roundtrip.
`export_checks.json`: roundtripped triangle vertex world positions match originals to five decimal places, images are 256 × 256, every face uses valid material 0, UVs remain within atlas.

Rebuild only this class with `texture_batch.py`; audit exports with `check_exports.py`.
