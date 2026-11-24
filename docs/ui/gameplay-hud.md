# Gameplay HUD

## Pickup artwork — 2026-11-24

The pickup prompt uses native 32×32 pixel artwork of a bone-colored grasping hand with a black outline in `Assets/Game/Art/UI/AshenEquipment/hud-palm.png`. GameplayHud and Player share the existing sprite GUID. The HUD centers the icon in a 48×48 logical-pixel slot. In Frank’s Conveyor it replaces the crosshair while pickup is available. The item name and action sit below the icon. The HUD builder loads the authored sprite when rebuilding the prefab.

## English interface — 2026-11-21

User chose English as the interface baseline. Shared HUD, map chrome/floor/landmark labels, farm tasks and interactions, cargo/manifest text, farm dialogue content, group/solo dialogue controls, voice settings and farm signage use English. Starting lantern and feed-sack display names are translated in their existing data. The main menu defaults to English for new profiles; this review profile was explicitly set to English using the existing preference API. Existing language-selection support and player-entered names are preserved. Builders for the affected farm/map content retain the English labels when rerun. Only text fields were migrated through Unity APIs; unrelated light values, import versions and serialization churn were excluded from the commit.

Validation: 132/132 targeted tests passed, including network dialogue scenarios, shared HUD/map, unknown-item privacy and an English map/starting-item regression. Dialogue IDs, routes, conditions and effects were compared before/after and preserved. Real farm-host HUD and atlas captures in docs/testing/control-hint-icons/english/ were inspected. The matched atlas capture hides the unrelated legacy farm overlay, as in the earlier reference capture; normal-play overlay coexistence is not changed here. Microphone binding legend comparison recreates the former M and final P captions through GameplayHudView model data, without hardware recording.

## Compact responsive layout — 2026-11-20

User requested a smaller HUD that follows the screen size. Held panel is now 250×86 logical units, status 150×48 and shortcut rows 250×26. Canvas.scaleFactor applies a continuous shared scale: max(0.75, safeHeight / 900), capped by safeWidth / 520 for narrow windows. Root stays at unit scale within Screen.safeArea. Scaling the Canvas rather than shrinking Text transforms preserves full glyphs at fractional sizes. Existing panel art, font family, colours and input ownership remain. The legacy Conveyor overlays share the same scale and safe area, with smaller header/noise panels; GUI.matrix is restored even on early return. This is a compact desktop layout; below the verified 640×360 range readability is not claimed.

Validation: 44/44 focused tests passed, including scale continuity, 4K proportionality, panel bounds with safe-area insets and native HUD ownership/privacy. Actual farm-host captures reviewed at 640×360, 868×420, 1920×1080 and 3840×2160; resolution changes applied in Play. Original Game view size restored. See docs/testing/control-hint-icons/responsive/.

## Control hints — 2026-11-20

Map and conveyor microphone hints now use the existing GameplayHudModel/Presenter/View, shared sliced panel, Departure Mono font, bone tint and responsive scaling. Temporary line icons are ordinary non-interactive UI graphics. The map uses its configured key; microphone P appears only in the existing quiet context and shows an explicit ON/OFF caption plus an off slash. The legacy quiet overlay keeps its noise meter and suppresses its duplicate microphone binding while the shared HUD owns presentation. Player prefab and scene references require no changes; the common HUD view applies across its existing instances. This follows the user’s request to keep the base UI, not a new visual direction.

## Current iteration — 2026-11-16

Requested: a held-item slot using the actual game model, and an eligible-target prompt `E — Взять`. The slot uses the existing equipment mesh/material thumbnail renderer, never generated item art or a gameplay-prefab clone. The presenter retains at most the current item's preview and releases it on item/player changes or disable. Unknown identities retain the private caption and do not expose a revealing thumbnail.

The existing Model/Presenter/View remains the only HUD owner. Pickup comes from `ItemHands.HudPickupTarget`; its binding comes from `InteractionKey`. The palm is reserved for pickup, while shared gameplay/window locks hide the HUD and release legacy-label ownership. Held models, physical carry, throwing and world rendering are unchanged.

`Dark Fantasy → UI → Gameplay HUD → Install on Shared Player` builds the HUD and idempotently attaches an explicitly owner-bound nested HUD to `Assets/Game/Prefabs/Player.prefab` through Unity's prefab APIs. Remote-player HUDs remain hidden. Future installs use this entry point rather than manually editing scene or prefab YAML.

The editor-only `GameplayHudLiveReview` accepts fixed `state`, `install`, `tests`, `play` and `stop` requests in `output/gameplay-hud-live/request.txt`. Start tests/play in Edit Mode. Play uses the real FranksConveyor solo-host launcher and its authored starting item; it captures the old held label, the model slot, inventory before/after drop and eligible pickup, then checks occlusion and real pickup. It does not save review-time item placement or the temporary occlusion cube into the scene. `state` writes timestamped playing/changing/compiling/updating flags; stale status files are not proof of current editor state.

Fresh validation: **43/43 EditMode tests**, followed by a successful real-farm solo Play review with zero collected runtime errors. [Native screenshots, reports and limits](evidence/2026-11-16/README.md). A live second client, narrow screens and a comparable old ornate inventory capture remain unverified.

Subsequent combined inventory/camera/still-pose verification: **54/54 EditMode**, actual solo Play pickup/occlusion and zero collected runtime errors. [Current Gothic inventory evidence](evidence/2026-11-16-gothic/README.md). The existing multiplayer and later-main integration limits remain.

Design basis: [UI roadmap](ui-roadmap-2026-11-16.md), [accepted physical carry](../game-design/light-source-fitting.md), [palette C](../game-design/color-palette.md), and the [readability/learning notes](../../notes/01_геймдизайн.md#игрок-и-обучение). Keep urgent prompts immediate and concise rather than showing a persistent tutorial panel.

## Historical first data-bound slice

User requested player state, interactive objects and objects in hands, using accepted variant B and shared AshenPanel frame. Built on codex/ui-equipment-art; not yet merged into main or installed into a live gameplay scene.

## Runtime
- GameplayHudPresenter resolves explicitly assigned ItemHands, otherwise NetPlayer.Local, otherwise MainCamera owner. Rejects remote spawned players and inactive/non-owner cameras. Hides for unlocked cursor or AdaptiveMainMenu. No player input/cursor/timeScale ownership.
- GameplayHudModel holds display data. Body priority: dead, caught, escaped, rising, knocked down, crawling, standing. No invented HP/stamina gauges or hidden NPC suspicion values.
- GameplayHudView uses shared sliced panel, bone/ash colors and point-filtered Departure Mono on an independent integer-scaled UI grid. Bottom-left status, bottom-right hand/item/action, contextual prompt near aim. No delayed animation for urgent status/target changes.
- ItemHands exposes its already-resolved eligible target, current interaction key and transient message. HUD does not perform a new pickup raycast. ItemInspectionInput exposes a gated target via its actual inspection eligibility. Target inspection uses its existing method; it is not a new universal interaction system.
- Names use HeldItemPresentation.CaptionFor, retaining unknown-item privacy. One-handed item uses actual E-equivalent binding for place/throw; two-handed carry uses placement hints, never a throw instruction. Inspection R is the current prototype binding; revalidate against newer skeleton/input integration before merging.
- Old ItemHands/held-label drawing is suppressed by a Unity-object presenter lease only while owned; release on hide/disable/player change restores fallback. Existing first-person/world item geometry untouched. Legacy held label also hides behind menu/unlocked cursor.

## Supported scope / limits
Physical pickup and existing InspectableItem inspection are supported. Doors, NPC dialogue, quests and arbitrary interactions need adapters to their actual eligibility APIs; this slice does not invent action availability. Current ItemHands supports one carried object with 1 or 2 hands, not two independent items. No unsupported left-hand inventory is implied.

The 2026-11-16 iteration was built on main snapshot `787a8ad59`. It preserves the existing EventFocus/gameplay input gate and skeleton controls, including the skeleton's use of R. The historical first-slice results below predate that integration and must not be used as proof of current multiplayer behavior.

Russian HUD strings implemented; English localization, gamepad glyphs, configurable inspection bindings and small screens below ~600 logical pixels need further work. UI texts update only when changed, but no profiler claim is made.

## Install / remove
Dark Fantasy → UI → Gameplay HUD → Build creates GameplayHud.prefab from the imported sprites under Assets/Game/Art/UI/AshenEquipment. Add to Current Scene is Undoable and does not save the scene automatically. In Play, the prefab resolves local player; assign Player in GameplayHudPresenter for an explicit owner. Remove/disable presenter to restore old labels. It can coexist with the art-only equipment preview, but production window visibility must come from the shared window router later.

## Verification
Actual results in output/gameplay-hud-tests.xml and output/gameplay-hud/. Screenshot renders the actual Unity view with a controlled state snapshot on a dark clear background, not the live hub. Runtime fixture verifies local binding and releasing legacy HUD ownership; pure checks verify state priority and unknown-name policy. Full remote client/hub/door integration not claimed.

Final focused Unity run: 14/14 passed (GameplayHudTests, HeldItemPresentationTests, EquipmentArtTests, ItemHandsTargetTests). Includes privacy, state priority, local owner binding/release, no raycast interception, existing wall/eligibility regressions, panel lifecycle/motion. Batch cannot lock OS cursor, so the runtime fixture injects that one environmental boolean through the private Refresh method; actual OS cursor integration is not verified here. Captures are real Unity HUD rendering with controlled snapshot data: output/gameplay-hud/unity-hud.png and unity-heavy-carry.png. Images visually inspected. Full game/remote client/English UI not tested.

