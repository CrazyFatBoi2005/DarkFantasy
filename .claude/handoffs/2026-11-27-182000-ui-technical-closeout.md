# Handoff: technical acceptance of the shared UI

## Current State Summary

The user authorized technical fixes and integration in PR #117, asked to restore the shop background from the approved prototype, and requested a more interesting vote-wheel design. The Unity implementation restores the original purple dithered glass using the prototype's reduced-motion frame. The new wheel is awaiting a design choice.

## Important Context

PR #117 reuses the existing branch codex/ui-prefab-library-review. The feature branch merges main including PR #118. The only conflict was FarmSheepRound's player hints. Keep its variable flock size, coaching suppression and pen/cage messages when using the shared panels. The user supplied an approved shop reference and specifically called out the missing backdrop.

## Immediate Next Steps

Use the merged source in a clean checkout for any further UI work. Pick a direction for the new wheel with the user before changing its presentation. Review the source and evidence in the technical closeout and retain the current server-authoritative results, votes and reading budget.

## Architecture Overview

The single Panel backs HUD, Atlas and dialogue prompt. Static primary and secondary text comes from the shared HUD roles. The Atlas uses explicit keyboard navigation for actionable controls and measures its footer from the pooled prefab's font and layout. F2 reads the current Back binding when refreshing.

## Critical Files

- Assets/Game/Editor/UiPrefabLibraryBuilder.cs
- Assets/Game/Scripts/UI/UiOverlaySurface.cs
- Assets/Game/Scripts/Map/MapScreenArt.cs
- Assets/Game/Scripts/Voice/VoiceSettingsHud.cs
- docs/ui/evidence/2026-11-27-style/technical-closeout.md

## Files Modified

Updated native prefab sources, HUD binding, Atlas navigation and label width, the F2 Back caption, and corresponding tests and evidence. Consolidated the duplicate HudPanel asset and retargeted the single serialized consumer.

## Decisions Made

Use the original production-prototype pixels as a point-filtered, full-viewport sprite. Gameplay captures use matched settings and the production menu and economy, with initial position and Favor supplied by a disposable fixture.

## Assumptions Made

The approved request concerns the backdrop shown in the reference. The reduced-motion frame supplies the same art in Unity. The Unity backdrop is static.

## Potential Gotchas

Unity test runs can generate Map Lab, project-setting, and material changes. Keep them out of the PR. The initial test run passed 112/114 and the two failures both passed in isolation. PR #118 baseline reproduced an older Atlas ray-direction assertion. A local keyboard proof selected the second Atlas floor and closed the F2 panel with the remapped F9. Temporary screenshot drivers are excluded from the branch.
