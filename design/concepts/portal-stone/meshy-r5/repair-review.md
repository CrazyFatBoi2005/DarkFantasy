# R5 repair candidates — not production approval

User-directed operation: retain front half (Blender Y<=0), mirror in Y, weld cut-plane seam. Original GLB and texture untouched. No blanket hole-fill; no paid generation.

- `portal-r5-mirrored-clean.fbx` / `.blend`: 3472 triangles. Matching `mirrored-clean-front/back/side.png`. Front detail retained, missing rear facade mirrored. Mesh still has 622 boundary edges from disconnected source details; no watertight claim.
- `portal-r5-mirrored-planar.fbx` / `.blend`: 3261 triangles. Matching `mirrored-planar-front/back/side.png`. Additional limited dissolve at5degrees preserving UV/material/seam boundaries. Visually retains clean candidate silhouette. This exceeds requested2000 budget; requires explicit tradeoff decision or further targeted retopology.
- REJECTED: `portal-r5-mirrored-budget`, `-protected`, `-welded`, `-edgepin`. Approximately1988–1989tri collapse variants introduce visible cracks/deformation; do not integrate. Old `portal-r5-repaired.fbx` also rejected by root.

Offline Blender Workbench texture previews only, not Unity validation. Independent art auditor requested to inspect clean/planar rear closure and original small seams. No Unity scene/model asset import performed by author.

## Controlled manifold alternative
`portal-r5-retopo-2000.fbx/.blend`, `portal-r5-retopo-color.png` (2048²), `retopo-front/back/side.png`: **1990 triangles, 0 boundary edges, 0 nonmanifold edges** (Blender BMesh topology check, `retopo-audit.json`). Clean mirrored mesh →0.002 solidify→0.005 voxel remesh→budget collapse→smart UV→selected-to-active emission bake from original textured clean mirror. Large arch silhouette and front/rear symbols retained. Author notes angular small bevel highlights and jagged central mirrored side crease; independent art review pending. Budget/topology success does not imply artistic acceptance. Raw/clean fallback preserved.
