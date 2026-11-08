# Accepted sign — independent shader/helper review

2026-11-08. Applied feature-review-and-fix after user acceptance. Reviewer arrival_integrator examined effect/glyph shader and helper code authored by other agents. No art or ground changes. Existing checkout reused; relevant files remain untracked as they were at implementation baseline.

## Result

No confirmed defect requiring a change in the accepted PC renderer configuration. No implementation changes made and no editor lease taken.

- `MagicSignVolumeR4.shader`: bounded proxy intersection, perspective/orthographic rays, premultiplied compositing, opaque depth termination, finite64-sample march and transmittance early exit inspected. `_UseSceneDepth=1` serialized; existing PC pipeline/main camera depth=True. Both native orthographic/perspective foreground-blocker captures pass. This does not imply support for the separate Mobile pipeline (its depth setting is off).
- `MagicGlyphR4.shader`: opaque color and DepthOnly passes share identical rear-hemisphere discard, preventing mirrored reverse letters and incorrect hidden glyph depth. Current materials disable GPU instancing; no new instancing/multiview support claim.
- `MagicalSignVolumeR4Builder.cs`: persistent material and32³ noise assets reused, collider removed, renderer uses shared material, runtime shader clock restored. No per-frame material allocation.
- `MagicalGlyphMeshBuilder.cs`: GUID-preserving existing mesh update, attributes/indices/bounds refreshed, correct16/32-bit index selection, serialized native mesh library rather than runtime JSON import. Full exported94-glyph offline validation found94unique characters,0invalid attribute/triangle-index/finite-vertex cases. Whole alphabet contains101764triangles; only instantiated phrase glyphs render.
- Integration material helper reuses persistent face/sides assets. Capture helpers clone and dispose review materials; actual runtime clips use live shared assets without manual clock override.

## Verification reused and actual limits

Unchanged final source/materials already passed native Unity compile/material validation,36EditMode tests, foreground depth captures, and two actual Play Mode recordings. No redundant editor/test run performed during this read-only review. Full JSON integrity audit was run anew and passed.

Static cost risk:64march samples each evaluate40contour segments and multiple3Dnoise reads. Cost increases with projected screen area and simultaneous signs. GPU timings were not measured; capture/readback timings are not valid performance benchmarks. No speculative visual/performance optimization applied to accepted art.

No commit/push. Ground remains outside this review.
