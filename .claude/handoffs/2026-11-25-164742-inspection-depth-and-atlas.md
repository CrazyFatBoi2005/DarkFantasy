# Handoff: Inspection depth and atlas finish

## Session Metadata

- Project: DarkFantasy Unity
- Branch: `codex/inspection-depth` in its Herdr worktree
- Previous work: [Directed UI polish](2026-11-25-114805-directed-ui-polish.md), merged as PR #108.

## Current State Summary

The player’s inspection window now keeps a blurred still from the active gameplay view behind the isolated item. Inspection applies the shared Ashen Night palette and local item lighting. The atlas fills the screen with a soft vignette and ordered dithering on artwork. Player markers and controls remain above the effect. The branch is for visual review.

## Codebase Understanding

- The shared `QuestSheetViewer` owns the item preview. It reads the player’s already rendered world target when available and uses a one-frame screen capture for cameras without a target texture.
- `MapScreenArt` owns parchment, terrain and route rendering. `PlayerMapView` draws the images, then the vignette, then labels and markers. Farm and equipment HUD prompts yield while the map is open.
- `AshenNightPalette.hlsl` defines the same eight stops for the world tone pass and the inspection item pass.

## Work Completed

- Added the still backdrop, item grade and local preview lighting.
- Removed the hard atlas frame and moved text above the art effects.
- Exercised the shared component paths in Conveyor Solo Playtest and captured [comparison frames](../../docs/validation/inspection-depth/README.md).

## Immediate Next Steps

1. Review the object/background contrast and atlas border softness from the attached captures.
2. Merge after approval. Keep the Herdr worktree until merged and after confirming which local captures should be preserved.

## Important Context

The visuals use the authored Conveyor camera and route assets. The proof reveals both floors and supplies test inspection items and sample copy to reach the requested screen states. Conveyor Solo Playtest verified the Readable target and Quest Inspection Lab verified the direct-screen capture path. The 56 targeted Unity Edit Mode tests passed.

## Related Resources

- [Palette reference](../../docs/game-design/color-palette.md)
- [Screenshots and verification](../../docs/validation/inspection-depth/README.md)
