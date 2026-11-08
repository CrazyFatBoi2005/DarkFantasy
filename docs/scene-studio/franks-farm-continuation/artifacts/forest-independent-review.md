# Independent source review — ForestApproachPass, 2026-11-08

Reviewer is not author. Read current evolving file and original FranksConveyorLandscape/Builder/PortalArrivalPass; no edits to implementation, Unity mutation or tests. Findings sent root before Apply. Latest observed revision string forest-approach-1; file gained native request bridge and ValidateWalkRoad during review.

## Correct before visual/geometry signoff

1. **Boundary is not actually stitched at z=-34.** `Height()` equals original GroundHeight function at this z, but `BuildGround()` uses nine irregular x columns while original `GroundPatch("Undulating forecourt margins", -32,32,-34,-3)` has x vertices every 2m. Actual mesh edges interpolate linearly between different samples of a nonlinear shoulder/Perlin function. Equal formulas at independently sampled vertices do not give equal rendered/collider edges. Broad shoulder sections and left road edge near x=-8.4 can have height discontinuities. Use exactly the same boundary x/height vertices as the forecourt, or stitch explicitly; verify all edge segments, not just three centre lanes. Exact max discontinuity has not been measured, so no invented magnitude.

2. **Plant placement samples a different surface from ground mesh.** `Prop()` sets base y using analytical `Height(x,z)` whereas generated ground triangles use sparse columns (wide cross-slope spans). Between vertices the mesh surface is barycentric, not analytical. Most shoulders have varying heights and random plant positions, so this produces floating/sunken grass, tree bases and rocks. Query generated triangles or use the same barycentric interpolation for planting, independently of baseline plateau collider. Portal margin y=.012 is constant and does not have this problem. Intentional cliff buttress baseY overrides should remain intentional.

## Checks that look sound in source

- Portal apron end is exactly z=-89.36 (last centre -89.9 + half length .54). New StartZ matches that, with y=.0475 matching apron top. No portal/seal/mount root edits.
- Route columns remain ascending for current Centre values; triangle winding yields upward surface. New road/soil use same vertices at material border, avoiding road overlay z-fighting. Preserved plateau beneath provides fallback ground; new ground above is walk surface.
- Six required FBX files all exist on disk. Converted material naming is identical to FranksConveyorBuilder.Convert. Runtime AssetDatabase checks still need root's read-only preflight; no claim every referenced material renderer binding was independently loaded.
- Apply requires correct scene, clean/idle Edit Mode, one portal root and landscape; duplicate owned-root check present. Backup saves native scene before mutation; per-run mesh assets preserve old backup geometry.
- Exact old objects only: direct landscape children named Winding trail/Pine_1/Pine_2 in z[-93,-34). Does not disable landscape root or plateau/seal. Previous owned root removed only after new build succeeds.
- Undo group and exception rollback protect in-memory edits; generated assets intentionally remain for investigation. New ground/assets are additive; no shared material values altered. Actual Unity Undo/redo reconstruction has not been exercised.
- New ValidateWalkRoad explicitly calls evidence a floor snapshot, not traversal. Its ±1.65 lanes do not cover full road/shoulder seam; road width, wagon turning envelope and requested full-route timing remain unverified.

## Additional nonblocking observation

Reapply report records current active state of old objects (already false after first pass), so it is not a durable canonical original-active ledger across multiple runs. Native per-run backups remain recovery evidence. If an uninstall/restore command is added later, it must use first-pass ownership state, not last report's wasActive values. No uninstall currently claimed.

## Follow-up review — revision forest-approach-1.1

Both identified source blockers are addressed:

- BuildGround now creates its final z=-34 row at exactly 33 even x values [-32,32], matching existing forecourt's first-row samples and Height values. Variable-width zipper triangulation connects preceding 9-vertex row to this edge; indices advance monotonically in sorted x, preserving upward winding and connecting every boundary segment. The two meshes now share the same piecewise-linear edge, not merely the analytical height formula.
- BuildGround returns the new MeshCollider. Apply calls Physics.SyncTransforms before BuildPlanting; Prop raycasts this collider directly, so neither old plateau nor previous pass can supply planting height. Portal planar margin and explicit buttress baseY retain intentional overrides. Missing new surface throws and follows rollback path.

Independent source recheck confirms these corrections; **no Unity runtime/collider/visual PASS is claimed**. Root may proceed with compilation and native Apply under its editor lease, then inspect seam slopes, floor samples and player-view evidence. A narrowed review of the two changes found no new source blocker. Side slopes and generated road material silhouette still need in-engine observation, especially within the final transition strip; corrected edge connectivity alone is not a traversal acceptance test.
