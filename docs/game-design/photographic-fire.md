# Photographic fire — implementation and accepted direction

Updated 2026-11-05. User accepted: all fire uses deliberately 2D photographic animated frames, with configurable colour. Existing candle, ring lantern and torch models are preserved. Other world fire instances are not migrated automatically.

## Components

- `AnimatedBillboard` is the general renderer: atlas playback, FPS, loop/interpolation, camera-facing quad, HDR tint and independent distance fade. `AnimatedBillboardProfile` shares the atlas and appearance configuration.
- `Fire : AnimatedBillboard` adds ignition/extinguishing, restrained flicker and a short-range point light. It is one renderer component, not a second competing renderer. Light colour may follow the photographic recolouring or use its own colour.
- `LightSourceFuel` contains source-specific fuel and impact rules. Candle extinguishes after an unheld impact; lantern has neither impact extinction nor timed expiry; torch ignores impact but consumes fuel while lit. `TryIgnite` rejects an exhausted torch.
- `LanternBodySwing` remains responsible for the suspended body. Flame and light are children of that body; the top ring remains the held part.

Colour belongs to the shared profile. Duplicate the profile and assign that copy to a source when an individual fire needs its own colour; editing a shared profile deliberately changes every referencing source.

Two generated RGBA 4×4 atlases are stored in `Assets/Game/Art/LightSources/Fire/`. Candle frames are shared with the lantern, torch uses its own frames. Adjacent frames crossfade including last-to-first. The generated frames are visually coherent, but a mathematically seamless photographic source loop has not been established.

## Alternative B: photographic fire after ASCII

User requested an A/B experiment; B is not the approved new default. A remains `AsciiIntegrated`. B (`AfterAscii`) runs at render event 601, after the actual ASCII and diffusion fullscreen features at event 600, and before final display. It draws the same world-space mesh/material into the active colour attachment with the retained world depth attachment. It is not a render-queue workaround. No extra canvas, camera or duplicate world render is introduced.

B uses world-canvas resolution (currently 1080 high), then the existing RawImage presents it. It bypasses ASCII glyph processing; it does not promise native screen resolution on larger displays. Light still illuminates the ASCII world normally. Both modes use the same photographic atlas, size, tint and fog.

**Compare in Inspector:** select a source’s `PhotographicFire` child → Fire → enable **Override Rendering Mode** → **Rendering Mode: After Ascii**. Return to **Ascii Integrated**, or disable the override to use its profile. Shared profile assets also have **Rendering Mode**, initially A. The three saved scene/prefab defaults remain A.

Renderer feature: `PC_Renderer / Photographic Fire B After ASCII`. Existing renderer features were preserved. Without this feature, B cannot render; A remains portable through the standard renderer. The independent inspection snapshot uses its own normal MeshRenderer/material, so it renders in the preview camera and survives source cleanup. Snapshot resources are released on close/rebuild/destroy.

Validation: real fixed-camera A/B images, actual B pass execution, opaque occlusion, own-distance fade at 1/5/9 m, A→B→A/disable restoration and inspection snapshot lifetime. `compare-AB.mp4` shows A left, B right. Images freeze the same atlas frame; videos sample each real renderer’s playback over two seconds. Current visual choice remains with the user.

## Provisional tuning

These are Inspector-editable hypotheses, not approved balance: torch fuel 180 seconds; light intensity/range candle 1.2/1.8 m, lantern 4/3 m, torch 6/3.5 m. Candle/lantern 10 FPS, torch 14 FPS. Candle/lantern fade from 2 to 6 m; torch from 3 to 8 m. Small sparks in transparent atlas margins are discarded by alpha threshold.

The shader uses depth testing against opaque scene geometry, additive transparent emission, no depth writing, and its own source-distance attenuation. It renders after the world fog pass so it does not inherit the wall behind it as a fog distance. HDR recolouring preserves photographic luminance and a pale hot core. Ordinary and coloured previews are actual URP renders under the current fixed 240-column, 45% ASCII presentation.

## Validation and limits

Fourteen targeted EditMode tests passed after independent review fixes (saved XML: `output/light-source-fire/test-results.xml`, 14 passed / 0 failed): frame addressing, impact policy, fuel clamping, inheritance/lifecycle, three prefab grip attachment/release checks, and two lantern suspension tests. Three additional regression tests cover matching renderer clock, null/disabled cleanup and original renderer flags, profile shader replacement and live culling bounds. Runtime validation additionally used a temporary copy of the existing Player, real ItemHands.TryTake/Throw and PlayerZombieMover autopilot. Each source was picked up, carried ~2.25 metres, turned ~144 degrees and thrown; maximum measured grip error was below 0.00064 m. Fresh independent 1.5 m drops extinguished the candle and left lantern/torch burning. A torch with its remaining fuel shortened to 0.3 seconds burned out and rejected further fuel use. The user’s Play was not stopped; one interrupted run was discarded, then an agent-started test Play was restored to Edit mode.

Generated shader and atlas references are persisted through profiles. Prefabs and the `LightSource_Fitting` scene instances were configured through Unity APIs; model geometry was not regenerated. No shared ItemHands/HeldItem implementation was changed.

Ignition/fuel are local runtime state; multiplayer authority and replication remain unimplemented. No new player input for relighting is provided. The controlled burnout validates the timer and extinguishing, not the proposed 180-second balance. No claim of complete production readiness.

Known existing fire usages awaiting deliberate migration: Monolith/Embers particles, four Torch_00–03 lights, two legacy Item_Torch/Torch_Light objects, HubSceneBuilder Woodfire, and PortalFloorBuilder Hearth/M_HubFire.

Actual render checks additionally show opaque geometry occluding the flames and Extinguish disabling their local light. `fire-preview.mp4` is a 32-frame deterministic sample of the real renderer, stepping playback time without running player locomotion.

Runtime evidence is in `runtime-validation.txt`, `fresh-drop-validation.txt` and `runtime-*-walking.png`. Teleporting an already-contacting candle back upward did not produce a new extinction callback in one fixture; fresh independent drops were used to isolate real free-fall collisions. The current real first-person hand occupies much of the right side and the torch top is cropped in the captured walking pose; final visual fitting is not claimed approved.

Distance-fade evidence: one actual flame rendered at the same projected size from 1, 5 and 9 metres. With profile fade 3–8 metres, the 9-metre render contains only the background; no opaque surface sits behind the flame. See `fog-validation.txt` and `fog-{1,5,9}m.png`.

## Evidence

- `output/light-source-fire/normal-ascii.png`
- `output/light-source-fire/colored-ascii.png`
- `output/light-source-fire/atlas-validation.json`
- `output/light-source-fire/prompts.md`
