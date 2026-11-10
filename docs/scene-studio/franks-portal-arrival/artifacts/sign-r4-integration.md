# Sign R4 integration — saved candidate

Approved concept: `design/concepts/magical-sign-r4/proposal-r4.png`. Scope only reusable sign; no portal or freight art acceptance implied.

- Sole Unity operator: arrival_integrator. Effect author: independent_judge. Glyph mesh/shader author: art_audit.
- Working checkout: `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout`.
- Before native prefab detail captured before rebuilding, fixed front/oblique/edge/back cameras: `output/magical-sign-r4/before-*.png`. These are preview-scene detail views, not a played approach. Original scene prefab automatically inherits rebuilt asset, therefore no misleading old in-level baseline is claimed.
- New prefab has two fixed extruded glyph groups inside the bounded cloud; no TMP or camera-facing text carrier. Arrow still points local +X toward actual route waypoint. Scene mount remains `(3.4,2.45,-91.7)`, scale `.8`, destination `(-4,0,-80)`.
- Label setter refreshes both physical inscriptions. Printable ASCII glyph library + visible `?` fallback and reported unsupported characters. OnValidate defers structural refresh to Update.
- First native frame exposed mirrored rear inscription bleed and overly uniform neon contour. Authors correcting these before final evidence.
- First relevant EditMode run: 36 passed, 0 failed. Includes navigation, actual physical label replacement/fallback, glyph layout/height/depth and retained existing checks. Final rerun also passed below.
- Nearby text in approach is authored quest notice from FranksConveyorBuilder.cs line176: sheep delivery objective. It is not diagnostic and has not been hidden or removed.
- Palette C, global exposure and render settings unchanged. Native224 uses existing Readable renderer. Detail cameras use default renderer with local preview light.

Initial pending items completed below.

## Final candidate after two visual correction passes

- Native details: `after-front.png`, `after-oblique.png`, `after-edge.png`, `after-back.png`; each also `-224.png`. Approach: `after-approach-224.png` (398×224, original route heading intact) and `after-approach.png`.
- Comparison: `concept-unity-before-after.png` combines approved concept and actual fixed review-camera frames. Source captures were resized only for sheet layout, not retouched.
- Actual Play Mode orbit: `sign-r4-runtime-orbit.mp4`, 96 captured 640×360 frames over 5.550384 seconds, encoded preserving that duration (24fps output with duplicates, 2× nearest upscaling). Unity Update drives glyph motion; shader `_Time` drives cloud/face animation. Only evidence camera movement is scripted. No audio. Main gameplay camera resolves depth=True. Measured first glyph local displacement 0.01153666m.
- Isolated detail motion: `sign-r4-detail-motion.mp4`, six seconds/144 frames, native960×540; deterministic camera orbit with explicit glyph ApplyAtTime, shader clock and particle simulation. This is editor evidence, not gameplay footage.
- Foreground depth verified with opaque blocker in `after-depth-ortho.png` and `after-depth-perspective.png`: cloud and glyph correctly disappear behind blocker. Runtime main camera depth already enabled by existing PC pipeline; no pipeline setting changed.
- Final targeted EditMode verification: **36 passed, 0 failed**, `tests.txt`/`tests.xml` in evidence directory. Original heading and changed real glyph label contract checked. No final shader compilation error encountered; native material builders reject errored shader imports.
- Final geometry: 2712 triangles per phrase ×2, true glyph thickness .10m at prefab scale1. Face planes use opaque depth-writing shader; rear inscription culled from inward hemisphere to prevent mirrored bleed. No camera-facing transforms. Actual label width3.25m/height.723m, inside cloud depth±.42 at centres±.20.
- Volume now uses64 spatial ray samples, stable jitter, actual3D density, optical filaments. GPU budget not profiled; capture timings include readback/encoding and are NOT runtime performance claims.

Remaining art gap: concept has more ornate lettering and stronger dark beveled edges; implementation lettering is more angular. Magic reads broader smoky folds rather than the concept's fine bright flowing strands. Extreme side view retains some sampling texture. These are disclosed limitations; technical verification and concept approval do not constitute user acceptance of final art.

- Fixed-camera actual Play clip: `sign-r4-runtime-fixed.mp4`,96 native640×360 frames over5.68614s,encoded at measured duration,2×nearest upscale; no audio. Measured glyph displacement .01191103m. Fixed close camera lets independent letter drift/cloud flow be assessed without orbit motion.
- Final editor observed in saved FranksConveyor Edit Mode (Play stopped), scene camera restored, no request queued. Unity lease released to root. No commits/push.

## Integration-owned files

- `Assets/Game/Editor/Wayfinding/MagicalSignBuilder.cs`: r4 hierarchy and materials, actual glyph placement,motion settings,prefab validation.
- `Assets/Game/Editor/Wayfinding/MagicalGlyphR4MaterialBuilder.cs`: local face/sides materials only.
- `Assets/Game/Editor/Wayfinding/MagicalSignR4Review.cs`: matched details,depth checks,scene integration and native runtime evidence bridge.
- `Assets/Game/Scripts/Wayfinding/MagicalWayfindingSign.cs`: reusable physical label updates with deferred validation.
- `Assets/Game/Editor/Tests/MagicalWayfindingSignTests.cs`, `MagicalSignTestRunner.cs`: real mesh-label contract and extended relevant filter.
- `Assets/Game/Art/Wayfinding/MagicalWayfindingSign.prefab`, generated glyph meshes/material assets, `Assets/Game/Scenes/FranksConveyor.unity`: native Unity-created/saved integration.

Author-owned new shader/glyph/runtime files are documented in their handoffs and retained.
