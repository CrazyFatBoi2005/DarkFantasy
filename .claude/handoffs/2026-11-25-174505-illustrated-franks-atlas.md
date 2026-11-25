# Handoff: Illustrated Frank's atlas

## Session Metadata

- 2026-11-25, Asia/Almaty.
- Worktree: `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-illustrated-frank-atlas`.
- Branch: `codex/illustrated-frank-atlas`. Draft [PR #112](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/112).
- Previous visual comparison: `/Users/1nternetdirector/Unity/DarkFantasy/.claude/handoffs/2026-11-25-170507-franks-atlas-five-methods.md`.

## Current State Summary

The user chose the ImageGen candidate. They specified a viewport extending the full screen width, a map larger than the display, centering on the player when opened, and progressive exploration. The Farm surface is wired up with the chosen illustrated art. It uses the original map bounds and exploration state. Intake keeps its existing art.

## Work Completed

- Registered the approved ImageGen output to its capture rectangle and filled the remaining atlas bounds from the orthographic source. Connected the finished texture in the current Farm map definition.
- Opened at the player's coordinates and overscanned the screen at the initial scale. Panning and cursor-centered zoom share the same world-to-screen transform as map markers.
- Kept illustrations behind exploration fog. Removed horizontal page margins while retaining top and bottom control space. Preserved dark tones through the Unity display path.
- Added targeted opening-size, centering, zoom and illustration coverage checks. Recorded local before/after, progression, pan and reopen comparisons.

## Validation Performed

- Unity 6000.5.10f1 Solo Playtest on FranksConveyor at 1280×720. Verified x=0 to x=1280, first opening shows local ground, travelling reveals the route but keeps the distant yard hidden, actual right-button drag, and recentering at a different world position.
- Map and HUD targeted run passed 34/34. An earlier retry had a single intermittent legacy HUD test failure that did not recur in the next run. Separate-client co-op and standalone player builds were not exercised.
- The radius follow-up passed 23/23 PlayerMapTests. Solo Playtest recorded the 12 m reveal circle and kept the distant yard hidden.
- Screenshots and conditions are under `docs/validation/franks-atlas`. The ordinary first-opening and travel shots are distinct from the diagnostic matched-reveal before/after pair.

## Decisions Made

- Use ImageGen for the surface art, with original world positions and existing saved reveal mask.
- The map viewport is full width. The starting scale shows less than the full map. Reopening resets pan and zoom.
- Reveal radius increased from 10 m to 12 m after feedback. The Farm and Map Lab scenes and the default use the new radius.
- Shared rendering changes also apply to the existing Intake floor. Intake has no new illustration.

## Important Context

The base main revision at development start was `84e3e72b8`. PR #111 separately touched the map renderer and overlapping prefab-independent HUD presentation. Coordinate integration if that PR merges first. Local gameplay evidence still shows the existing Farm quest and equipment prompts, which are outside this change.

## Critical Files

- `Assets/Game/Scripts/Map/PlayerMapView.cs` — opening, pan and zoom.
- `Assets/Game/Scripts/Map/MapScreenArt.cs` and `Assets/Game/Resources/Map/NightPlan.shader` — viewport, display and fog compositing.
- `Assets/Game/Art/Watcher/Map/FranksConveyorMap.asset` — Farm floor illustration reference.
- `docs/game-design/player-map-spec.md` — accepted map behavior.
- `docs/validation/franks-atlas/README.md` — recorded evidence conditions.

## Immediate Next Steps

1. Review draft PR #112 and the three matched screenshots.
2. If the frame or fog policy changes in main, integrate it without shifting the map evaluation coordinate space.
3. After an authorized merge, verify the pushed target and preserve any unique evidence before normal Herdr cleanup.

## Blockers/Open Questions

No feature implementation blocker remains. Separate-client validation and final team review are pending.

## Environment State

The radius follow-up updates one setting in each of the Conveyor and Map Lab scenes. A disposable Unity snapshot ran the captures and tests, leaving the shared working checkout unchanged. The Herdr worktree remains attached to its open PR.
