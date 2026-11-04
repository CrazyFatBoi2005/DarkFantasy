# Fitted mage and rogue boots

Four JSON meshes use Unity world rest-pose coordinates from body.json. Each triangle has split UV vertices; triangles/uv are per JSON schema. A single Foot bone is specified for rigid-weight binding. JSON is authoritative; Blender review coordinate conversion is (x, -z, y).

M05: latest regenerated-v2 geometry (836 triangles), new smart UV and 256px diffuse using indigo, burgundy binding/strap, dark soles and brass hardware. Hardware is identified by disconnected components; strap/sole surface bands follow geometric height. No paid work. R06: regenerated-v2 existing geometry/UV/diffuse preserved (1068 triangles).

Source geometry retained, nonuniform scaling only for fit. Mirrored footwear pairs permitted; buckles face outwards. Cuffs align ankles; foot/toe weighted skin bounds are enclosed with margin. Real Blender review renders M05-fitted.png and R06-fitted.png show no bare toes in this standing pose. Movement has not been sampled here. Parent performs Unity binding/review.

Validation: finite vertices, matching UV counts, valid triangle indices, expected triangle count, referenced textures exist. Source files unchanged; output restricted to this directory.
