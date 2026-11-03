# Cold fog and lighting — 2026-11-03

User selected cold fog plus lighting work after the PSX study. Accepted ASCII B remains240 columns and45% strength. No extra color quantization or ordered dithering was added.

Depth fog is applied after ASCII/source blending on the fixed canvas. Default start2m/end18m, maximum blend0.9, sRGB color(0.42,0.47,0.58). Clear-depth sky pixels are excluded. Fog samples per-pixel transformed depth so silhouettes and head-impact tears remain aligned. Unknown-object hint cells retain their own rendering, and UI remains native-resolution. Set coldFogStrength0 to disable only this effect.

The shared prefab/table and plain legacy test controller carry the settings. The common full-screen renderer explicitly requests depth. Native material fog is disabled in Lobby/Maze/test scenes to avoid applying distance haze twice; MiniGameSetup and scene rebuild recipes follow the same ownership.

PortalFloor and the test courtyard now use cool trilight fill: sky(0.16,0.18,0.24),equator(0.13,0.14,0.185),ground(0.055,0.045,0.055). Courtyard moon1.8 (previous1.6), fixed torches9.5/range20 (previous12/range18), warmer/desaturated colors(1,0.64,0.34). PortalFloor moon0.45 (previous0.35),hearth5/range22 (previous6/range18),portal3.2/range10 (previous4/range9). No light/object positions changed; the handheld torch was excluded. Builders call ColdFogLighting.Apply to preserve this recipe.

Validation: renderer suite61/61 passed, including non-finite/reversed fog range recovery. Before/after Unity camera captures inspected for face and environmental readability. The first lighting attempt used stale builder magnitudes; actual serialized scene lights were much stronger, so final values are based on those verified scene values instead. Final character exposure stays close to the accepted baseline while the distance shifts cooler.

Gallery and runtime validation artifacts: output/cold-fog-lighting. Numeric values remain artistic tuning choices, not a claim of hardware-accurate PS1 rendering or physical monitor color equivalence.

Standalone macOS validation: actual screen/PNG dimensions720p,1080p,1440p,4K and2560×1080; fixed target1920×1080 at16:9 and2560×1080 atwide. Native UI remained visible,60 motion frames completed, disable/re-enable checks passed, no logged errors/exceptions. Video encoded and contact sheet inspected. Small temporal shade differences are still possible; no exact pixel-hash or GPU-budget guarantee.

## Visible distance revision after user feedback

User reported that the first version barely changed anything except sky color. The earlier5–30m dark-purple treatment was too subtle on scene surfaces and is superseded. New2–18m lighter blue-grey haze visibly separates middle/far geometry while preserving near-face contrast; lighting itself is unchanged from the prior pass. Sky receives no additional fog tint.

GPU diagnostic captures verify valid depth and classify actual surfaces separately from clear-depth sky. Compared against fog disabled with identical lighting, sampled RGB mean absolute changes in PortalFloor are0.75/255 under4m,15.91/255 at6–15m and33.95/255 over15m. In the character scene they are0.15,7.42 and12.33 respectively; sky difference is0.0. Samples are on a3px grid, not an exhaustive full-frame or cross-hardware guarantee. Scoped renderer suite61/61 passed. Current captures and depth-validation.json are in output/visible-distance-fog. This revision has editor/GPU static validation; earlier standalone/motion results above refer to the preceding fog version.

## Superseded by visibility-loss correction

User reported that the brighter excluded-sky fog made outlines clearer. Current behavior is documented in [Fog must reduce readability](fog-visibility-loss.md):2–14m,0.98 strength, direct color upload, sky/world convergence and post-ASCII depth diffusion. Unknown bodies/marks now fade physically with fog while identity concealment remains. Earlier numeric settings and sky/hint exemptions above describe previous iterations.
