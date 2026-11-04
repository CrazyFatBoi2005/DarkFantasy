# Route fog

Approved November 4, 2026. Supersedes the coupled ASCII fog implementation in [fog-visibility-loss.md](fog-visibility-loss.md); the visual goal remains loss of distant contrast and outlines with clear near interaction feedback.

## Authoring

The ASCII renderer prefab also contains an independent **Fog Controller**. Its checkbox switches world fog off/on without disabling ASCII. Background holds the baseline state: Density, Color, Start Distance (clear near range), End Distance (maximum fog), Softness. Smoothing Time controls route handoffs and sudden position changes (0 means immediate). Optional Target Camera/Observer select an explicit view/player; normally each gameplay camera uses its own position and state. Offscreen portraits and the fixed-canvas presentation camera are bypassed.

Create **GameObject → Dark Fantasy → Fog Route**. Select it and move the labelled A, intermediate points and B using scene handles; the blue curve follows full 3D bends/elevation. Add intermediate points with the inspector button, remove/reorder through the Points array. These points only shape the route. From/To carry the two fog states; Transition interpolates over normalized arc distance. Each additional fog change is another route component.

Corridor Radius is the distance around the curve where progress updates. Outside the corridor the reached value freezes, even past the endpoints. Re-entering changes it again in either direction. Highest Priority wins overlapping corridors. Equal priorities keep the currently followed route, otherwise the first enabled route wins for that play session; set distinct priorities for intentional overlaps. Self-crossings follow the previously tracked branch while movement remains continuous. A disabled/deleted current route releases its retained state to baseline or another eligible route. Routes remain local to each camera/player.

Use matching From/To values on adjoining routes for predictable joins. Smoothing Time (default .2 s) also softens switching to a different route midway. Initial camera state is applied immediately.

## Render behavior

Opaque world/sky fog and depth-aware outline diffusion run before transparent effects. Additive embers attenuate their own emission from their own world position; neither opaque background depth nor a rectangular billboard depth write controls their fog. The throw shader has DepthOnly and DepthNormals passes and keeps normal wall occlusion. Its fog follows geometric camera distance: clear before Start Distance, maximum only beyond End Distance. All remain processed by the final shared ASCII pass. Unknown replacement hints separately attenuate after identity-safe glyph generation.

The old ASCII fog values remain serialized for legacy compatibility, but are ignored while Fog Controller owns the pipeline, including when its checkbox is off. Color/distance/density tuning now belongs to Fog Controller/Fog Route. Native material/RenderSettings fog remains disabled to avoid double fog. New custom transparent materials should implement the same own-distance transmission rule as Fog Ember; arbitrary third-party transparent shaders do not automatically acquire that behavior.

## Verification

Evidence and test report are in `output/route-fog/`. Controlled render comparisons exercise identical nearby particles against a wall and empty fog, near/far trajectory attenuation and opaque occlusion with fog enabled. Route tests cover bends/elevation, arc distance, reversal, off-route retention, priorities, disabled routes, endpoints, duplicate points, independent observers, self-crossings and finite values. Review motion is a deterministic editor-camera capture of route traversal forward/back, not a multiplayer network test.

Latest scoped run: **73/73 passed**. Raw particle linear-light contributions: wall 23.38, sky 24.14; final ASCII 26.45/24.37. Final trajectory green signal near 123.13, far 3.33. Actual standalone sizes: 1280×720, 1920×1080, 2560×1440, 3840×2160, 2560×1080; fixed canvas and native UI remained active; fog/ASCII toggles recovered; no captured errors/exceptions. Different frozen-scene frame hashes were recorded, so pixel-identical contents across sequential resolution captures are not claimed.

## Walkable test-scene example (2026-11-04)

`Assets/Game/Scenes/Tests/DarkFantasy_Test.unity` now contains `FogRoute_Example`: starts at player spawn (4.5, -5 in XZ), follows 33 cyan floor markers around existing jump-test blocks, then climbs a 0.8 m ramp to B. Nine editable 3D points, length about21 m, corridor radius1.4 m, priority10. From density.30 / clear4 m / maximum28 m / softness2; To density.98 / clear1.5 m / maximum10 m / softness10. Endpoints retain the accepted cold color. Edit the Fog Route component and scene handles; the nested ramp, landing and marker geometry are demonstration aids.

Validated193 path samples: no missing floor or body obstructions, maximum route-vs-surface deviation0.03 m. Observer traversal A→B→off-route→A produced density.30→.98→.98→.30. Saved/reloaded scene confirms all9 points and endpoint states persist;12/12 route EditMode tests pass. This verifies the route and geometry programmatically; no new manual Play-mode walking session was recorded. Screenshot overview temporarily bypasses fullscreen effects for editor visibility, then restores their original states; gameplay fog tuning is unchanged. Original active NetworkEquipmentLab scene was left open and the temporary additive test-scene load was closed. Evidence: output/route-fog/example/validation.txt and fog-route-example-overview.png.

### Example connection fix

The test scene contained a legacy, unpacked ASCII renderer without FogController; validating only FogObserver did not catch the missing scene-to-camera connection. FogController is now persisted on the actual scene renderer. FogSetup.Install also ensures missing controllers on legacy ASCII objects in the active scene, preserving ASCII settings and existing fog toggles/profiles. Added two installer regressions;15/15 scoped tests pass (setup, route and fog rendering). Actual main-editor Play Mode verified the real player camera/fixed canvas at A→B→A: density0→0.97874→0.000025 with the user’s current A/B settings0/.98 retained. Player was repositioned programmatically, not manually walked. Runtime evidence: output/route-fog/example/live-fix/runtime.txt and A-weak.png/B-dense.png. Returned to Edit Mode; no commit/push/merge performed.
