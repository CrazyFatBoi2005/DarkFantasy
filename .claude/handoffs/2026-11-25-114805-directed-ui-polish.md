# Handoff: Directed DarkFantasy UI polish

## Session Metadata

- Created: 2026-11-25 11:48 Asia/Almaty
- Project: DarkFantasy Unity
- Branch: `codex/ui-directed-polish` in its Herdr worktree, based on `97b12bc89` (merged PR #105).

## Current State Summary

The user chose the running main-menu and inventory styles and approved the crosshair, pickup and held-object HUD. The feature branch contains targeted runtime changes and five separately reviewable gift-shop layouts. [Draft PR #108](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/108) remains for team and user review. Keep the worktree until the final revision is merged and the Herdr closeout checks pass.

## Codebase Understanding

### Architecture Overview

- The current inventory and physical pickup use the existing player and HUD. The world is still the source of Necromancer hint text.
- `PlayerMapView` consumes map exploration and marker state. `MapScreenArt` composes the paper, low-profile controls and explored route. Farm and Intake use independent overview bounds without changing world coordinates.
- `QuestSheetViewer` owns the isolated model camera. Its reader separates `InspectableItem.DocumentText` from the intelligence-based personal impression.
- `ConveyorLevel` already owns the noise signal and threshold. The right-hand meter displays that input. `PartyFailureCutscene` displays local effects while the existing checkpoint controller owns rollback.

## Work Completed

### Critical Files

| File | Change |
| --- | --- |
| [UI decision](../../docs/game-design/decisions.md) | Recorded the user’s accepted direction and the pending shop choice |
| [Gift shop review](../../design/ui/necromancer-gift-review/README.md) | A–E alternatives with all seven offers in one row and embedded project fonts |
| [Verification](../../docs/validation/ui-directed/README.md) | Outcomes, visual evidence and open checks |
| [AdaptiveMainMenu](../../Assets/Game/Scripts/UI/AdaptiveMainMenu.cs) | Additional control reference page in the existing terminal UI |
| [Inspection](../../Assets/Game/Scripts/Inspection/QuestSheetViewer.cs) | Large interactable model, optional reading and separate personal impression |
| [Night Atlas](../../Assets/Game/Scripts/Map/PlayerMapView.cs) | Wide surface and per-floor framing for Farm and Intake |
| [Party failure](../../Assets/Game/Scripts/FranksConveyor/PartyFailureCutscene.cs) | Red moon with an eye contour while keeping checkpoint timing |

## Immediate Next Steps

1. Review the interactive `THE ORB` proposal with the user before editing the runtime shop. It supersedes the earlier A–E comparison. The proposal keeps all offers visible and adds an effect summary, a price and remaining-balance confirmation, cancellation, and an owned state. Confirm the rarity assignments and replace model stand-ins with linked offer assets where available.
2. Verify the shared microphone meter with a real signal, and the party failure and checkpoint restoration with two clients.
3. Keep the old equipment and item list, sheep interactions, and world hints. The sorting manifest belongs at the active clerk station.

## Important Context

The Witcher and Resident Evil references establish the relationship among map, controls, model and reading. Use the project’s own typography and plan data. Farm cartography is derived from the authored terrain and composited with the project's routes. Intake uses the existing plan framed around its actual rooms and corridors. The note proof uses the existing drawing and authored sample text. The current runtime drawing already presents the image and the intelligence impression.

### Potential Gotchas

Unity imports may rewrite unrelated material and project settings serialization. Keep those and the QA harness out of the feature commit. Check the global two-editor limit before any batch or GUI run.

## Related Resources

- [Prior pickup reticle handoff](2026-11-24-054952-hud-open-palm-reticle.md)
- [PR #105 and original A/B review](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/105)
- [Game-design reference on readability](../../notes/01_геймдизайн.md#уровни-пейсинг-читаемость)
