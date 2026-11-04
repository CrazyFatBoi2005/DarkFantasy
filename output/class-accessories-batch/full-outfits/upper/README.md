# Upper accessory fitting

Eight source Meshy accessories fitted against body.json native rest pose. Each JSON contains Unity world-space vertices, flat triangle indices, per-vertex UV, texture absolute path and intended bone. UV seams are split into vertices. Source triangle count is preserved; meshes were deformed, not replaced.

S01 shoulder -> LeftArm; S02 diagonal chest strap -> Spine2; M02/R02/K03 capes -> Spine2; R01 hood -> Head; K01 collar upper -> Head; K02 collar lower -> Spine2 (combine K01/K02 into a single neck item with two bindings).

Source materials and texture files reused unchanged. No paid calls. Blender source build.py and UpperFitting.blend; front/side renders show the actual fitted geometry against a neutral-colored base. Some tunic sleeve edges remain visible beyond cape hem, intentionally not hiding the base mesh. This is rest-pose visual fitting; animations/ragdoll have not been verified. Root performs final Unity render and front-face check.
