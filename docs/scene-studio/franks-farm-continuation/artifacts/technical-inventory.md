# FranksConveyor technical inventory — 2026-11-08

Scope: read-only source, handoff and existing evidence inspection. No Unity mutation, builder, tests or Play run; no scene/prefab YAML hierarchy inspection. Paths below relative to `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout`. Only this report written. Branch is `codex/franks-farm-blockout`; `.codegraph` absent. Existing tracked modifications include ReadableTone.shader, SheepWanderAgent.cs, PC_RPAsset.asset and game-design documents; preserve them. RTK.md absent in this checkout.

## Ownership and rebuild map

| Owner/source | Methods and actual responsibility | Risk |
|---|---|---|
| `Assets/Game/Editor/FranksConveyor/FranksConveyorBuilder.cs` | `Build()` lines 53–75 saves dirty active scene, backs up existing FranksConveyor, creates **EmptyScene / Single**, builds all sections then overwrites `Assets/Game/Scenes/FranksConveyor.unity`. | Full scene replacement. It does **not** invoke PortalArrivalPass or MagicalSignBuilder. Any scene-only patches, sign instance and hand edits vanish from the new scene. Backup is recovery, not preservation in result. |
| Same file | `Landscape()` lines 149–177 owns root `01 | Cliff and forest approach`: flat Forest plateau, 16 5×8m winding trail boxes (7m spacing, sine x), repeated pines, cliff buttresses/parapet, river and base portal. `Portal()` builds old rectangular portal and return button. | Forest/road are authored procedural blockout, not Unity Terrain. Road is not a measured traversable wagon spline/loop. Rebuilding restores old portal until standalone pass reapplied. |
| `Assets/Game/Editor/FranksConveyor/FranksConveyorLandscape.cs` | `GroundHeight`, `GroundPatch`, `LivingLandscape` own root `14 | Worn earth vegetation and wind`. ProBuilder terrain meshes have MeshColliders. Patches cover forecourt z −34..−3 and farm z20..97, not the portal forest z≈−101..−34. Soil texture, vegetation, damp patches, birds, generated wind are included in full builder. | Forest continuation requires explicit new ownership; editing only this existing yard pass does not finish portal forest. `WindClip()` rewrites scene wind WAV; `LivingLandscape()` changes soil material/texture. |
| `Assets/Game/Editor/FranksConveyor/FranksConveyorArchitecture.cs` | `RelocateFreight()` line 84 moves roots 05–08 forward 60m and serialized lift endpoints, adds root12 freight house/paving/parapet. `Atmosphere()` adds root13 dust/motes. | Do not use unrelocated underground source coordinates as world locations. Global rebuild also regenerates these. |
| `Assets/Game/Editor/FranksConveyor/PortalArrivalPass.cs` | `Apply()` guards active scene path and unsaved edits, backs up scene, replaces only root `Portal arrival | art pass`; disables named original portal parts at z<−85 and trail parts at z≤−93; creates arch/apron/bench/tether/boundary/membrane/reserved sign mount; relocates existing return seal. `Finish()` validates player capsules, saves and captures. | Standalone non-integrated pass. Its entire owned root is destroyed on reapply, including any future children attached there. `Finish()` itself lacks active-scene-path guard; never issue finish.request against unknown active scene. Repeated pass creates unique mesh assets, not cleanup. |
| `Assets/Game/Editor/Wayfinding/MagicalSignBuilder.cs` and `Assets/Game/{Art,Scripts}/Wayfinding/` | Separate VFX-owned prefab/material/shader production; output now `output/magical-sign-v2`. | Coordinate with VFX owner; rebuild rewrites shared assets. Portal pass does not integrate or modify sign assets; reserved mount is not evidence of actual sign instance integration. |

## Portal dimensions and arrival anchors

`PortalArrivalPass.Apply`: portal centre `(0,0,-101)`, membrane 4.8×5.55m; arch inner radius 2.4m, 13 wedges. **4.8m is not a verified minimum wagon clearance.** Pier plinths centered x±2.95 with width1.55 imply only 4.35m between plinth inner edges at y0..0.44. Arch clearance also varies with height. `Finish()` tests five capsule lanes, radius0.3, x −1.9..1.9, 9m forward; it does not test wagon bounds or turning radius. Existing pass report asserts those lanes passed, not a wagon run.

`FranksConveyorBuilder.Player()` instantiates FranksFarm_WatcherPlayer at `(0,.15,-94)`. `Hub()` gives castle arrival `(180,.1,-7)`. Portal pass keeps return interaction and moves its seal to `(-2.98,1.45,-100.15)`. `ConveyorLevel.Interact(Portal)` transports player to hub only after sheep is held. No arriving/departing wagon movement or timed 20–30 second approach is implemented in these sources. Underground carriage deck 3.4×3.5m is a different object and cannot determine road wagon size.

## Conveyor / 2–4 players / old worker: verified code only

`FranksConveyorBuilder.Conveyor()` creates **one** sorting system/platform, five pens/docks, eight animals: five day deliveries plus three night entries. Four local station actions exist: inspector, navigator catalogue, operator lever, manifest clerk. Operator is behind a screen. `ConveyorSorting` maintains one index/dock/manifest and moves the platform at serialized default speed5. `ConveyorLevel` holds one player reference; local keyboard focus routes arrow controls to operator/clerk. `ConveyorPlayerInteraction` is added to the one player prefab. This is a single-player prototype of four roles, **not implemented 2–4-player assignment/scaling, multiplayer sessions, or 2–4 independent conveyor groups**. No player-count routing or network ownership is present in these scoped source directories.

`Underground()` creates workers barn geometry, four beds, rest interaction and BarnQuoits game. It does not instantiate an old worker NPC or dialogue behaviour. `House()` creates Frank silhouette proxy. No old-worker implementation found in current FranksConveyor runtime/editor sources; do not infer it from barn names or planned story. `ConveyorLevel` still has old wife-leaving letter in Lore action; later accepted lore handoff explicitly says it is not yet implemented. `Feed/Pump/Brush` set flags/messages, not rich chore simulations.

## Native polling bridge — commands are mutations

- `FranksConveyorBuilder.Poll()` (InitializeOnLoad): `output/franks-conveyor-build/build.request` triggers full rebuild; `capture.request` creates/destroys camera and writes images. Gated when compiling/updating/playing.
- `FranksConveyorReview.Tick()`: same directory `tests.request` **saves active scene** before EditMode tests; `play.request` opens FranksConveyor and starts automated Play, then stops it. `PlayPrototype()` menu also starts Play. None is a read-only status endpoint.
- `PortalArrivalPass.Poll()`: `output/portal-arrival/apply.request`, `finish.request`; both mutate/save scene.
- `MagicalSignBuilder.Poll()`: `output/magical-sign-v2/build.request`, `video.request`; `MagicalSignTestRunner.Poll()` handles its tests request. Preserve external VFX ownership.
- No `.request` files found under output during inventory. Do not enqueue new requests for inspection.

## Current evidence and limitations

Process inspection confirms live task Unity editor PID51838, Unity6000.5.10f1, exact task project path, log `franks-conveyor-environment-final.log`. Startup command contains historical executeMethod Build; this is not a command issued in this audit. Process existence does not establish active scene, dirty state, Play state, or whether editor is idle. Historical handoffs warn MCP/CUA could address main; re-identify before any control.

Existing evidence files (local mtime 8 November):
- `output/portal-arrival/complete.txt` 17:08: five capsule lanes clear, return seal retained. `error.txt` 17:05 is earlier Player-blocking error; its continued existence is not evidence of current failure.
- `output/franks-conveyor-build/play-report.txt` 13:35: 24 PASS lines including physical yard traversal, lift roundtrip, day/night batches, escape/portal/ritual, renderer, no runtime exceptions. This predates portal/sign changes and cannot certify their current behaviour.
- `tests-report.txt` 13:33: 10 passed, 0 failed; no rerun here. `complete.txt` 03:56 is older than later builds, so completion sentinel alone is stale.
- `output/magical-sign-v2/complete.txt` 17:11 and tests/capture evidence exist; not independent integration/art approval.
- Log tail includes Unity licensing entitlement404 and Connect401 service errors. They do not demonstrate a scene gameplay exception. A relay connection message exists but is not proof of a working scoped MCP control session. No blanket clean-console claim is made.

Read portal handoff `2026-11-08-170805-portal-arrival-pass.md` fully; skill staleness check returned FRESH/no intervening commits. Independently inspected source because that heuristic does not prove editor state. Read environment handoff and relevant architecture/prototype predecessor bridge/limitations. Historical pass acceptance is not current visual approval.

## Minimum safe next step

Agree the forest/road slice in the studio brief and reserve source/root ownership. Before scene mutation, exclusive Unity owner must establish exact active checkout, scene, Edit/Play and dirty state through a genuinely read-only editor observation; obtain matching 224p player-view evidence without invoking full rebuild. Resolve VFX sign owner/revision. Then use a narrow additive environment pass with explicit owned root, preserve PortalArrival/Wayfinding and return-seal interaction, save native backup, and measure road/wagon envelope plus actual walk duration. Treat wagon dimensions, route split and 20–30s timing as unverified constraints, not numbers proven by blockout geometry. Do not rerun Build merely to see current state.

## Construction handoff: team 1 isolation proposal

User subsequently authorized team1 forest/portal/approach and team2 existing dialogue/NPC integration (root message). Suggested team1 ownership: a **new** `Assets/Game/Editor/FranksConveyor/ForestApproachPass.cs`, new `Assets/Game/Art/ForestApproach/` outputs, and one top-level scene root such as `Forest approach | studio pass`. Team2 must not parent NPCs/dialogue anchors beneath that disposable root; team1 must not own shared builder, PortalArrivalPass, Wayfinding or NPC files. The scene file remains single-writer Unity lease even with separate code owners.

Implement this as an additive/re-runnable pass against the loaded clean FranksConveyor, with scene-path, Play/compile and dirty guards and native backup. Replace only its exact owned root. For replacing base road/tree objects, capture explicit object identities and original active flags in a component owned by the pass; do not broadly disable `01 |` because it also holds plateau collision, cliffs and return seal. Preserve portal apron overlap boundary z≈−101..−90, seal and reserved VFX mount. New ground should avoid overlapping collidable plateau surfaces/raised lips on walking corridor; explicitly test seams and passage after integration. Keep visual-only foliage nonblocking where the inherited asset convention does so; use deliberate collision for gameplay barriers.

No general-purpose local arbitrary-command/read-state mailbox was found in scoped editor search. Existing bridges above are feature-specific request pollers. A new pass can expose its own named request endpoint, but adding/refreshing that code is itself production work requiring the Unity lease; do not misuse old `build.request` to force it to compile. Historical handoff warns external source refresh may lag and a request may execute the old assembly once. Verify compile/import result and executing code revision before relying on a pass result.
