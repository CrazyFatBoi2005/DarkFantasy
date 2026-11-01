# Adaptive PC menu

## Use
Open this Herdr branch in Unity, open `Assets/Game/Scenes/Lobby.unity`, and press Play. The menu is created beside LobbyState at runtime; it requires no manual prefab wiring. The default build scene remains Lobby.

For an isolated artwork/UI preview use **Dark Fantasy > UI > Open Menu Preview**. This adds a preview scene and leaves the current scene intact. Preview navigation is interactive when an EventSystem is present; use Lobby Play mode for the real network flow.

## Implementation
- `Assets/Game/Scripts/UI/AdaptiveMainMenu.cs`: main/play/room/settings/controls/quit pages and existing lobby actions.
- `Assets/Game/Scripts/UI/MenuUi.cs`: native uGUI controls and Input System EventSystem creation.
- `Assets/Game/Scripts/UI/ResponsiveMenuLayout.cs`: safe-area anchors and uniform design-frame fit.
- CanvasScaler: Scale With Screen Size, reference 1600x900, Expand. Centered composition: 1460x820, 20-unit minimum safe-area padding.
- Background: cover fit with original aspect ratio. Changing viewport proportions can crop the art; controls are never stretched.
- Startup attaches the new component in LobbyState. LobbyHud suppresses its IMGUI panel while the new menu is open. Other playtest scenes and RoundHud retain their existing behavior. While the fullscreen menu is open, the local player mover and item-hand input are disabled and their previous enabled states are restored when it closes. The cursor remains free for UI interaction.

## Review

Verified on Unity 6000.5.10f1: six geometry tests passed; all 36 page/aspect captures passed selectable-bounds validation. The local runtime smoke covers startup/navigation, Direct hosting, readiness, scene switching, Maze transition and disconnect. See generated result files for the latest execution. Existing prototype warnings about rig spring tuning and duplicate audio listeners, and an editor QuickSearch indexing exception were observed; they do not originate in menu code and are not treated as a clean whole-project console.
**Dark Fantasy > UI > Capture Responsive Menu Review** generates real Unity uGUI renders for all six pages at 1280x720, 1920x1080, 1280x1024, 1920x1200, 2560x1080 and 1080x1920. It verifies active Selectable bounds. Outputs are in `output/menu-review/`. These are UI review captures, not fake multiplayer session evidence.

Geometry tests are `DarkFantasy.EditorTests.ResponsiveMenuTests`. Batch integration entry point: `DarkFantasy.EditorTools.AdaptiveMenuSmoke.Run`; it disables voice for its local network test and never calls Relay. Check `output/menu-review/integration.txt` for the actual result.

## Art provenance
Asset: `Assets/Game/Resources/UI/necromancer-menu-v1.png`.
Generated with the built-in `image_gen` tool on 2026-11-01. User requested GPT Image 2; the built-in tool exposes no model selector or model-version receipt, so a separately pinned API model is not claimed. The full prompt is retained in [menu-art-prompt.md](menu-art-prompt.md).

## Validation results

- Six focused geometry tests passed (output/menu-review/tests.xml).
- 36 rendered page/aspect combinations passed viewport bounds validation (output/menu-review/validation.txt).
- Final local runtime smoke passed, including menu cursor and local mover-block assertions (output/menu-review/integration.txt).
- Spec and focused code review approved after fixing Relay pending-handshake state.
- Full screenshot evidence: [1920x1080](screenshots/main-1920x1080.png) and [2560x1080](screenshots/main-2560x1080.png).
- Validation used the installed Unity 6000.5.10f1 and its local package upgrades; automatic metadata changes were restored afterwards so this branch does not change the project engine/package pins.

## Limits
Original UI design documents have not been recovered. This is a working first iteration, not a claim of matching the missing GD. Remote Relay multiplayer needs live service configuration and another peer to validate. No GDD PDF or voiced video has been produced by this menu implementation. The gameplay HUD is still the existing debug HUD.
