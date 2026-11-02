# Shared skeleton clothing

User approved extending wardrobe with skinned clothing and a simple test shirt validated in movement/falling. Preserve rigid mode as default. Skinned mode uses garment-authored renderer transforms and bindposes, maps explicit bone names onto the shared base skeleton and rejects invalid mappings without losing existing outfit. Skinned garments occupy a slot ID but need no rigid socket. Do not mutate body, bindposes, meshes or skeleton during equip. Fits require compatible authored base/rest skeleton; arbitrary topology is not automatically refitted. No cloth simulation or networking in this change.

Provide a genuine weighted shirt covering torso and sleeves, persistent mesh/prefab/item, isolated scene, deforming motion and physical ragdoll checks. Validate actual baked geometry follows existing body bones without double transforms. Test missing bone, ambiguity, replacing/rebinding, shared references, unchanged source mesh and rigid regression.
