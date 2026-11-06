# K03 texture revision v3

Status: texture review, not approved. Local work only; no Meshy credits or Unity changes.

Replaced one-tile-per-triangle UV mapping with smart-projected connected UV islands and raster-painted coherent surface color. 256×256 diffuse PNG, nearest sampling, large deliberate material regions and repair marks; no PBR/normal maps. FBX embeds the image.

Geometry unchanged from the source identified in validation.json. K03 uses repaired-v1 with the open neckline and wall thickness. Triangle positions were compared after FBX re-import; UV, material and image presence/dimensions passed. Front/back/side are actual matte Workbench renders.

Limitations: geometry remains coarse; faceted lighting and the simplified clasp silhouette are inherited from the source. Stitch edges are deliberately pixelated. This is an artistic revision for approval, not a claim of exact concept replication or finished wardrobe fitting.
