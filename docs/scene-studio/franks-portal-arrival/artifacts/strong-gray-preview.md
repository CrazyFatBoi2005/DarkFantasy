# Strong gray forest — temporary preview

Evidence W/output/portal-r6/strong-final-comparison.png: left current, right proposal; top road, bottom house. Individual strong-final-before/after-road/house.png and -224.png. Same camera, materials, geometry, palette C .70, exposure unchanged; magic clock2 and foliage frozen for comparison.

Exact proposal relative current: saturation−38,contrast−12,temperature−18; directional intensity55%, colour(.70,.73,.86), soft shadows and shadowstrength70%. Point/spot lights unchanged. Exterior fog density.82,colour(.25,.27,.34), clear distance8m,max65m,softness1.5. Temporary renderer effect _LocalLightFog0 permits outdoor depth veil rather than indoor local-light attenuation. All restored in finally; no scene/profile/material save or SetDirty. Before/restored Look JSON matches; strong-restored-state sceneDirtyFalse. Palette stops/ASCII untouched.

Diagnosis: this scene currently has0FogController, ManagedFalse; existing Readable renderer effect was configured indoor mode1. Prior weak preview therefore did not demonstrate an applied outdoor fog system. Final images are a proposal using existing WorldFog shader, not a claim these settings already operate in gameplay. If approved, scene-owned controller/outdoor configuration must be integrated and runtime checked.

Result has clear cool/lavender distance separation and muted greens while road remains readable. It does not reproduce reference details: house warm focal lights absent, tree surface detail limited, composition/model differences remain. No further visual iteration performed.
