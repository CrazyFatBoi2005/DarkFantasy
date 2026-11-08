# FranksFarm — architecture and gameplay integration (revision 3)

## Palette audit — 8 November 2026

Farm worktree still had the previous purple/brown ReadableTone ramp although the main project had already accepted C / Ashen Night. Copied the exact canonical shader change: eight ordered sRGB stops (#050609 #12151D #2C2D35 #424348 #595B59 #85867E #BDBAA9 #F1E6CC), with ramp initialized from stops[0]. No changes to lighting, fog, exposure, material colors, grain or palette strength.

Native saved-scene audit confirms camera paletteStrength=.91, 224 lines, grain=.85; FarmReadableRenderer's active Readable Tone pass references the canonical ReadableTone.mat/shader. ShaderHasError=false. Source matches main checkout byte-for-byte. Audit and fresh game-view images: output/franks-farm-palette-c/. Palette reference: ../game-design/color-palette.md. The palette intentionally retains smooth tonal transitions and some local light hue; it is not an eight-color quantizer.

## Revision 4 — sleeping house and night atmosphere

User rejected the bright, empty exterior/interior and absent sky/fog. Current atmosphere is a new art proposal for review, not final visual approval.

- Imported unmodified 2K HDR panorama Rogland Moonlit Night, Greg Zaal / Poly Haven, CC0. Includes moon, clouds and stars. Original source and checksum in Assets/Game/Art/FranksFarmAtmosphere/SOURCES.md. Native Skybox/Panoramic material; player camera clears to Skybox. Exposure .12, rotation 110 degrees are tunable hypotheses.
- All interior wall lamps and candle lights are disabled; hearth ember remains at intensity .28 and range 2.3m. Player's existing held torch is preserved. Exterior lamps reduced to .55/range4.5; moon .24; ambient sky/equator/ground substantially reduced.
- Plain Unity fog was visually insufficient in the pixel presentation. FarmReadableRenderer clones the existing Readable renderer/features and replaces only its fog material with FarmMist. A new renderer entry is appended to PC_RPAsset; original renderer/default selection unchanged. Farm camera overrides its readable index. Existing pixel canvas and tone pass retained.
- FogController drives FarmMist: exterior distance veil (start7/end52/density.91), lower drifting mist, sky/horizon separation. Interior surfaces remain dark when viewed from inside; exterior through windows can retain fog. Built-in RenderSettings fog disabled to avoid double application.
- Dry facade vines, uneven service awning and repair lumber break up the bare facade. Added cabinet/bookcase, toy chest, pantry bags, unlit chandeliers, book/mug, hanging cloth and cooking pot. Props reused from existing art library.

Native editor operation: FranksFarmArchitecture.ApplySleepingFarm in FranksFarmAtmosphere.cs, file trigger output/franks-farm-v4/atmosphere.request. It saves a unique scene backup; props are guarded by root markers and repeated light/material settings are idempotent. After a full v2 regeneration, apply v3 then v4. New renderer/shader are scene-specific; do not alter shared renderer assets to tune this farm.

Actual game-view captures and runtime report: output/franks-farm-v4/. First preview exposed overly bright sky; exposure was reduced and the dedicated fog pass added after visual review. Final Play Mode check: 30/30 sheep moved, pixel renderer active, zero runtime errors; facade/forest/kitchen inspected. Current targeted tests passed 3/3; native traversal to key and back through yard passed. Results are in editmode-results.xml; prior v3 unknown-surface render regression remains separately documented below.

## Revision 3 — 8 November 2026

User requested reuse of existing scripted sheep, the actual player/renderer, terrain/furniture fixes, entrance steps and a darker, fuller exterior.

- Native prefab `Assets/Game/Prefabs/FranksFarm_WanderingSheep.prefab` exported from a wandering sheep in SheepWalkaroundLab, preserving model, Animator, Rigidbody, collider and SheepWanderAgent. Thirty instances replace the fifty geometric placeholders. A scene-owned SheepFlockHabitat sets rectangular world-space pen bounds centered at (0,0,54.5). Existing test lab defaults remain supported; no lab hotkeys or pipeline override are included in the farm.
- Native `FranksFarm_WatcherPlayer.prefab` exported from the active Player in ReadablePixelLab. Includes Watcher/UHPA, body/skull, hands, camera and ReadableRendererPreview/ReadablePsxMotion/ReadablePixelCanvas. External lab-scene references removed. Original disabled FirstPersonController remains as authored; PlayerZombieMover is the active driver.
- House and furnishings raised 0.54 m. Front/rear three-step stone approaches, porch foundation and under-foundation footings. Landscape cut around house; duplicate Yard earth removed to eliminate coplanar terrain surfaces.
- Broken table rotation now preserves FBX rest orientation and rests on floor. Pots placed on real shelf heights; dolls lowered; floating letter moved beside broken table.
- Darker roof/plaster, damp plinths, buttresses, barred windows, uneven shutters, hanging bone wards. Cart/crates, firewood, cages/buckets, denser forest, rocks and vegetation retain clear route.
- Source test scenes and shared art assets untouched. SheepWanderAgent receives only backwards-compatible habitat support; new adapter is SheepFlockHabitat.

Native incremental editor implementation: `Assets/Game/Editor/FranksFarm/FranksFarmUpgrade.cs`. It backs up before modifying and refuses duplicate application. `FinishV3` performs idempotent final fixes, route validation, save and captures. Original Build Architecture Revision still generates revision 2; call UpgradeFarm afterward when rebuilding from scratch. Do not rebuild over hand edits casually.

Verification: actual player-sized capsule traverses front steps, upper key route and rear exit. Play Mode: 30/30 sheep moved over 2 cm, readable renderer active, world target 398×224, zero runtime errors. Game-view images in `output/franks-farm-v3/play-*.png`; renderer-aware edit previews in the same folder. EditMode: 7/8 pass (farm integration/bounds, movement, saved Watcher). Existing unknown-surface renderer regression fails darkness sum 5 vs <=3 even in an isolated empty scene; renderer assets/code were unchanged and this remains unresolved. Results in editmode-results.xml.

## Previous architectural status
Native Unity scene with 794 editable ProBuilder meshes. Replaces the rejected primitive first draft. This is an architectural walkthrough, not a finished 20-minute level. Work is isolated in Herdr branch `codex/franks-farm-blockout`; no commit or merge performed.

## Layout
- Forest portal clearing, winding approach, farmhouse blocking access to walled animal courtyard.
- Main house 24 × 24 m, two storeys; lower kitchen and tools/pantry wings give total width 44 m.
- Ground floor: entrance hall, parlour, dining/service rooms, kitchen, staircase, tools room and pantry.
- Upstairs: nursery, gallery, key antechamber before Frank’s bedroom. Route rises on east side, crosses west, turns north and returns east to the key.
- Courtyard: high stone enclosure, lean-tos, well, pens and 30 animated scripted sheep.
- True wall apertures, stairs and floor opening, pitched roofs and gables, timber braces, chimneys and porch.

## Authoring
Scene: `Assets/Game/Scenes/FranksFarm.unity`.
Generator: `Assets/Game/Editor/FranksFarm/FranksFarmArchitecture.cs`.
Dedicated materials/meshes: `Assets/Game/Art/FranksFarmArchitecture/`.
Existing AssetReview furniture/nature assets reused; originals unchanged. FBX source rotation preserved before scale normalization. Incorrect pine source atlas replaced in dedicated material with Leaf_Pine texture. Shelves built to dimensions because source shelf assets were flat.

Use `Dark Fantasy > Franks Farm > Build Architecture Revision` only with this scene open alone. Rebuild replaces its objects after saving a uniquely named backup in `Assets/Game/Scenes/Backups/`; manual scene edits are retained in that backup, not merged into regeneration. ProBuilder components remain editable. Native C# editor APIs create and save all scene/assets; no YAML authoring.

## Verification
- Native scene saved and reopened successfully.
- Floor raycasts at nine route landmarks.
- Physical CharacterController traversed staircase up/down and full upper gallery to key and back without obstruction.
- Ten rendered views visually inspected, including facade, kitchen, hall, nursery and plans. Capture renders twice to initialize URP resources before reading pixels.
- MovementSpeedTests: 4/4 passed. Report: `output/franks-farm-v2/editmode-results.xml`.
- Screenshots: `output/franks-farm-v2/`.

## Remaining gameplay/art work
Actual locked door/key interaction, Frank AI/snoring/chase, sheep reveal/carry/noise, camera focus, skeleton artifact and multiplayer interactions are not implemented in this architecture pass. Dolls/key and some story props remain placeholders. Sheep use the existing scripted actor; quest reveal/carry is still separate. Narrative letter placement needs final authored text. Forest ground is flat and its border is not yet a finished playable boundary. Room dressing and lighting need further art passes. No multiplayer session, performance target or 20-minute pacing claim has been validated.

The accepted 15-minute comfortable exploration / 5-minute tension structure remains the target; architecture alone cannot establish that duration.

## Window moonlight follow-up — 8 November

User accepted C / Ashen Night and requested slightly more readable sleeping interiors. Added native editor pass `Assets/Game/Editor/FranksFarm/FranksFarmWindowMoonlight.cs`: seven cool window spots with soft aperture/mullion cookie and five short-range bounce lights under `Lighting | Sleeping house window moonlight`. Final spot intensities 4.2–6.3, bounce .48/range 5; bounce lights have no shadows to avoid point-light shadow-map cost. Ambient, exposure, palette and practical lamps are unchanged. Existing player torch remains active. Native scene saved with unique pre-pass backups.

Final actual Play Mode screenshots: `output/franks-farm-moonlight/play-kitchen.png` and `play-nursery.png`; visually checked after tuning. Report PASS: active readable renderer at 398x224, 30/30 sheep moved, zero runtime errors. Palette audit PASS, strength .91 / grain .85 / 224 lines, no shader error. Targeted approved-palette review found no additional defect: exact canonical eight-stop ramp, correct active material/camera chain, no added per-frame palette logic. No full test-suite or performance-budget claim.

Current PlayReview request/output directory is `output/franks-farm-moonlight`. Apply request `apply.request` runs the idempotent window pass; `play.request` captures and exits Play. If regenerating atmosphere, run this window pass afterwards because the older atmosphere pass retunes scene lights. Next step: user visual feedback; keep existing sleeping-house state and accepted palette.

## Furniture and moon alignment completed — 8 November

Furniture pass applied after user stopped Play. Three tables, one chest, cabinet fittings and three dolls detailed; 80 decorative meshes, existing colliders preserved. Native route validation passed, targeted farm tests 3/3 passed; kitchen/nursery screenshots visually inspected. See docs/levels/franks-farm-furniture-pass.md.

User then reported shadows inconsistent with visible moon and requested keeping moon position. `FranksFarmMoonAlignment.cs` measures the actual rendered sky in five directions and refines the brightest moon pixel, then aligns Moonlight's forward to the incoming ray. Panorama material/rotation 110 unchanged; light changed from Euler (43,332,0) to (30.14,196.16,0), direction to moon (0.24070,0.50211,0.83063), dot alignment 1.000000. Native scene saved with backup; temporary probe destroyed. Existing local window fill is unchanged. Report output/franks-farm-moon-alignment/complete.txt.

Final Play Mode after alignment: zero runtime errors, 30/30 sheep moved, readable renderer active at 398x224. Facade and yard visually checked; output/franks-farm-furniture/play-facade.png and play-yard.png (replaces old forest capture). No full suite or hardware performance claim. Native editor restarted to load queued script changes; task PID now 9485, log franks-furniture-review.log. Main editor untouched. Prior pending-application note superseded: requests completed, no user action outstanding. Current next step is visual feedback and further furniture/art passes as requested.
