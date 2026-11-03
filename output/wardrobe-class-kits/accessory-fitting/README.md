# Textured accessory fitting assets

prepare_accessories.py creates native UV-mapped assets under Assets/Game/Art/ClassAccessories. It reuses approved MageHat geometry/texture; hand-authors256px pixel albedos on StrongmanBoot/RogueBelt and exports one mirrored left shoe with corrected winding. Original downloaded Meshy files stay unchanged.

Belt centre was a solid capped surface, unsuitable for wearing. Local exact Boolean cut opens a10-sided elliptical waist passage, preserving original silhouette and pouches. Check ray through centre returns no intersection. Repair increases87to165triangles. Boot pair118each, hat164. art-validation.json records UV/counts/hole check; standalone textured previews are local Blender renders, not game screenshots.

No new paid generation/texture/remesh tasks. The dedicated Unity wardrobe fitting bench and its validation are documented in docs/characters/class-accessories-fitting.md. Numeric fit checks and visual inspection must be distinguished from manual gameplay testing.
