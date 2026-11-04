# Strongman boot fitting correction

Source: existing StrongmanBootLeft.fbx / StrongmanBoot.fbx; original UV and approved StrongmanBoot_Albedo_256.png preserved. Neither original is modified.

SBoot_L.json / SBoot_R.json use Unity world rest coordinates, split per-corner UV, indices, texture, slot, Foot bone. 118 triangles each. Imported source already has distinct mirrored left/right geometry; no additional mirror or triangle reversal. Source Blender coordinates (x,y,z) map to canonical boot (x,z,-y), a proper rotation (det +1). World foot frame also det +1, so winding preserved.

Cuff is computed from upper 13% source geometry and aligned horizontally to ankle. Toe axis explicitly follows original boot -Y in Blender, then native Foot->ToeBase horizontal direction. Scale fits actual weighted foot+toe skin with toe/sole margins; boots remain flat to floor in rest pose. No legacy socket Euler angles reused.

Front/side/back real Blender renders inspected: toes fully covered, ankles enter cuffs, exterior straps match sides. Animation not sampled here. Base body is gray-green only for review; source zombie untouched.
