# Glove fitting study

Eight separate L/R glove assets, original class-specific PNG textures retained. JSON coordinates are Unity world rest pose, same as ../body.json. UV seams split into per-vertex UV entries. Bone weights are nearest native-body vertex weights; parent should re-evaluate binding. Triangle orientation matched to native body signed volume. Blender diagnostic transform is (Unity x, -Unity z, Unity y).

S06/M06/K06 original meshes subdivided once for fitting: 920/832/832 triangles respectively per glove. R07 remains 1072. No base-body, teeth, or Unity files edited. Existing UV interpolation retained; texture files are copied unchanged from each independent L/R source.

IMPORTANT: This is a provisional full-outfit fitting study, not a finished glove fit. Landmark warp aligns all 5 digits, but visible local intersections persist at palm sides and fingers, most strongly S06/M06. K06 covers more of the hand. R07 intentionally exposes fingertips but still needs cuff/palm cleanup. No body hiding/masking/shrinking was used. Do not advertise clipping-free animation or final fitting.

Files: S06_L/R.json, M06_L/R.json, K06_L/R.json, R07_L/R.json; manifest.json; *_fit.png diagnostics; fit_gloves.py reproducible background Blender source.
