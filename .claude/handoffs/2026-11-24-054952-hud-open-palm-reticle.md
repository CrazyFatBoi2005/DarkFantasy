# Handoff: approved pickup reticle

## Current State Summary

The user chose variant 05, the open skeletal palm, for pickup and deferred the other five poses. The shared HUD uses the approved asset at the center of the viewport in a 48×48 logical-pixel slot. PR #94 targets main and is pending team review.

## Important Context

Use the existing shared Player HUD and preserve the existing pickup eligibility and sprite GUID. The Conveyor crosshair yields to the native HUD only while the local pickup palm is visible. The five unselected poses remain review assets outside the gameplay project.

## Decisions Made

The original pickup prompt was reviewed at 720p. The user approved the larger reticle, requested that it occupy the crosshair's position, and then selected the open palm. Item name and action remain below the icon.

## Architecture Overview

GameplayHudPresenter owns the local HUD. GameplayHudView shows the pickup sprite from the HUD model and exposes its actual visibility. ConveyorPlayerInteraction uses that visibility when drawing the fallback crosshair. GameplayHudBuilder imports the authored sprite through its existing asset reference.

## Critical Files

- `Assets/Game/Art/UI/AshenEquipment/hud-palm.png`
- `Assets/Game/Scripts/UI/Gameplay/GameplayHudView.cs`
- `Assets/Game/Scripts/UI/Gameplay/GameplayHudPresenter.cs`
- `Assets/Game/Scripts/FranksConveyor/ConveyorPlayerInteraction.cs`
- `Assets/Game/Editor/GameplayHudBuilder.cs`
- `docs/validation/hud-pickup-hand/compare.png`

## Testing and Validation

Unity 6000.5.10f1 passed 24/24 focused Edit Mode tests. Local solo-host Play Mode at 1280×720 verified the imported 64×64 sprite, viewport alignment, real lantern pickup and the return of the crosshair after occlusion and pickup. The source PNG matches the chosen variant byte for byte. Separate-client and standalone build checks were outside scope.

## Immediate Next Steps

1. Review [PR #94](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/94) using the before-and-after captures. Merge remains with the team.
2. After merge, verify the integrated commits and inspect the Herdr checkout for local evidence before removal.
