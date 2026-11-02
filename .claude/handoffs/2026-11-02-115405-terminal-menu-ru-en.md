# Handoff: Departure Mono terminal menu with RU/EN

## Session Metadata
- Created: 2026-11-02 11:54 Asia/Almaty
- Project: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-adaptive-pc-menu
- Branch: codex/adaptive-pc-menu
- Continues from: [previous menu handoff](2026-11-01-194441-adaptive-pc-menu.md)

## Current State Summary
User approved replacing the illustrated menu with the left terminal reference and Departure Mono, retaining adaptive layout and Russian/English. Implementation and validation are complete. User asks to see the current appearance after completion; final response should embed real Unity screenshots in both languages.

## Important Context
The original GD archive was recovered in origin/docs/game-documentation commit 7b78ba2 and merged into this menu branch. Previous claims that the GD was unavailable are superseded. Canonical menu notes are now `design/26-terminal-menu.wip.md`; all original markdown links were updated after renaming. User approved terminal appearance and bilingual adaptation, not a lying interface or command interpreter.

## Architecture Overview
`Assets/Game/Scripts/UI/AdaptiveMainMenu.cs` retains LobbyState/RelayLauncher routing and input blocking. It stores RU/EN in PlayerPrefs and rebuilds page labels without losing name/address/join code. `MenuUi.cs` uses the real embedded Departure Mono 1.500, point-filtered atlas and pixel-perfect Canvas. `TerminalMenuButton.cs` highlights selected/hovered rows consistently. Existing safe-area/CanvasScaler layout remains unchanged.

## Critical Files
- `design/26-terminal-menu.wip.md`: accepted terminal decisions and still-open design questions.
- `design/27-fonts.md`: type decisions and future HUD candidates.
- `Assets/Game/Art/Fonts/Resources/Fonts/DepartureMono-Regular.otf`: official font; SIL OFL at parent Fonts/LICENSE.
- `Assets/Game/Editor/AdaptiveMenuReview.cs`: 72 bilingual renders, glyph/text/bounds validation and font-import setup.
- `Assets/Game/Editor/AdaptiveMenuSmoke.cs`: local runtime language/form/lobby verification.
- `docs/ui/adaptive-menu.md`: launch, provenance, implementation and exact results.

## Work Completed
- [x] Merged original GD archive into this branch.
- [x] Replaced illustrated background/card buttons with terminal text and highlighted rows.
- [x] Added persistent RU/EN on every page and localized connection/room/settings/control text.
- [x] Verified Cyrillic and Latin glyphs, text fit and viewport bounds at six aspect/size combinations.
- [x] Verified runtime name «Ёжик» and join-code retention across language changes, preference persistence, cursor/input blocking, Direct host/ready/scene selection/Maze transition/disconnect.
- [x] Ran full EditMode suite: 195 total, 191 passed, 2 skipped, 2 known pre-existing Color-epsilon failures in AsciiRuntimeControllerTests. No new test failures.
- [x] Spec/code review approved; final raster-font rendering verified in Unity.

## Decisions Made
Departure Mono 1.500 is licensed under SIL OFL; real font and license are committed, no system-font dependency. HintedRaster import and point sampling preserve pixel style. Main menu has New Shift/Join/Settings/Controls/Quit; no fake Continue, teeth or shift progress. The previous generated background is archived outside Assets Resources. Voice footer reports service connectivity, not microphone mute state.

## Immediate Next Steps
1. Show current RU and EN screenshots to the user; gather aesthetic feedback.
2. Integrate the approved menu branch with other gameplay work only when requested; preserve main checkout changes.
3. Complete earlier course PDF/video task once team roles and the user's English recording are available.

## Pending Work
Remote Relay multiplayer and live voice are not verified. Local smoke disables voice and uses Direct IP. The game HUD remains the original debug HUD; terminalizing shop/inventory/HUD needs its own scope. Original gameplay worktrees for hand cursor and throw trajectory exist independently.

## Potential Gotchas
User's original Unity editor/main checkout has unrelated scene/package changes; this branch never overwrites them. Unity MCP has no connected instance, so validation used installed Unity 6000.5.10f1 batch mode in the isolated worktree. Automatic version/package metadata changes are restored after validation. Existing rig/listener warnings and an editor QuickSearch indexing exception still occur; do not claim a clean whole-project console. Full test XML preserves the exact two expected ASCII failures.

## Environment State
Batch verification processes exit after completion. No new credentials or API configuration. All branch operations go through Herdr. Only this branch's menu files/documents were changed. Header version reads Application.version from existing project settings.

## Related Resources
- `output/menu-review/validation.txt`
- `output/menu-review/integration.txt`
- `output/menu-review/terminal-editmode.xml`
- `docs/ui/screenshots/main-ru-1920x1080.png`
- `docs/ui/screenshots/main-en-2560x1080.png`
