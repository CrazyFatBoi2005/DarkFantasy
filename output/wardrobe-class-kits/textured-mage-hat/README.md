# M01 mage hat — hand-authored texture study

Reference: ../items/M01-mage.png. Source geometry: ../meshy-test/M01.fbx. No additional paid Meshy or image generation. Original mesh retained unchanged,164triangles. Applied source object transforms for authoring/export, flat shading retained, new non-overlapping smart UVs and hand-authored pixel albedo256×256 with4texel island padding.

Plum cloth, ochre patch and coarse gold repair stitches follow the reference. Patch/seams are painted into the texture, not new meshes. texture_hat.py reproduces the authoring, UV atlas, exports and previews. No camera highlights/shadows baked into albedo; lighting is live in previews. Texture uses nearest filtering; matte material roughness.95, metallic0.

- MageHat_Textured.glb: texture bundled for portable viewing/import.
- MageHat_Textured.fbx and MageHat_Textured.fbm/: FBX material and relative texture bundle; keep together.
- MageHat_Albedo_256.png: editable diffuse atlas.
- MageHat_Textured.blend: editable scene, UVs, packed image and preview cameras/lights.
- front.png, three-quarter.png, back.png: actual exported-source model renders, not AI concept artwork.
- validation.json: triangle/UV/texture checks and FBX round-trip.

Unity: use Point filter, no texture compression for first inspection, sRGB enabled, matte base-color material. Shape/fit/inside clearance and owner head visibility not changed or validated by this texture study. Do not equip it on the default spawn automatically; wardrobe fit is separate.
