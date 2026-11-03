# Textured accessory fitting assets

prepare_accessories.py creates native UV-mapped assets under Assets/Game/Art/ClassAccessories. It reuses approved MageHat geometry/texture; hand-authors256px pixel albedos on StrongmanBoot/RogueBelt and exports one mirrored left shoe with corrected winding. Original downloaded Meshy files stay unchanged.

Belt centre was a solid capped surface, unsuitable for wearing. Local exact Boolean cut opens a10-sided elliptical waist passage, preserving original silhouette and pouches. Check ray through centre returns no intersection. Repair increases87to165triangles. Boot pair118each, hat164. art-validation.json records UV/counts/hole check; standalone textured previews are local Blender renders, not game screenshots.

No new paid generation/texture/remesh tasks. The dedicated Unity wardrobe fitting bench and its validation are documented in docs/characters/class-accessories-fitting.md. Numeric fit checks and visual inspection must be distinguished from manual gameplay testing.

## Current belt replaces initial generated-ring repair

rebuild_belt.py nowauthors a proper thin16segment leatherstrap with rectangularbuckle and attachedpouches,184triangles. OriginalBoolean165tri version is retired; originalMeshyR04 retained onlyasreference. prepare_accessories.py delegatesbeltcreationtonewscript. art-validation.json / belt-rebuild-validation.json identifycurrentcounts.

Unitycreates Items/RogueBelt_Fitted0.asset from the authoredsource, conforming top/bottomring profiles to actualnativewaist section. Pouches andbuckle translatedrigidly; UV/topology preserved. SourcePNGrequiresForceSynchronousImportafterrebake. ActualUnitywaist/front/side/back images arelatestvisualevidence. No paidgeneration.
