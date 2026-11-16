# Handoff: guaranteed thread return reserve

## Current State Summary

The user corrected the return explainer: ordinary landing areas can be unavailable because they have not been visited or were closed by level rules. A full landing area and a message instead of return must not be player-facing outcomes. The visualization and accepted authoring rule were updated; Unity runtime behavior was not changed.

## Important Context

For each reachable route phase, guarantee an already accessible protected reserve with enough distinct positions for the full party and an exit into the current route. Switch to the next reserve before disabling the old one. Do not allow movable items or temporary obstructions to exhaust the reserve. The rule applies to the arrival coast and lower bunker first, and future locations.

## Work Completed

Updated the interactive explainer to show unvisited, rules-closed, previous open, and guaranteed reserve cases. Recorded the invariant and acceptance conditions in the canonical authoring guide, GDD and dated decisions.

## Decisions Made

Prefer the most recent visited open support, then earlier visited open supports, then the reserve. Unvisited ordinary supports do not qualify. Lack of reserve is a content/configuration defect to catch before play, not a valid result of a fall. Do not cap landing locations at three. If all four party members are dead at the same time, fail the expedition and roll back to the latest checkpoint. This is a separate party rule with priority over individual returns; an unavailable landing spot never triggers party rollback.

## Critical Files

- docs/game-design/thread-return-authoring.md
- docs/game-design/decisions.md
- Assets/Game/Scripts/FranksConveyor/ConveyorLevel.ThreadReturn.cs
- Assets/Game/Scripts/Skeleton/ThreadReturnSupport.cs

## Validation Performed

Compared the design rule with current main (247651bb). Runtime still has ReportBlockedReturn and uses the first local support as fallback; an always-available protected reserve is not implemented. The revised visual is a conceptual simulation. Verified that all five current supports have three authored markers, and the runtime iterates all active child markers and tries safe offsets without a three-player cap.

## Blockers and Open Questions

Implementation still needs an authored reserve per relevant route phase and enforcement of capacity/accessibility. The exact scene placement and physical protections should be checked in Unity. No Unity gameplay retest was performed for this design-only change.

## Immediate Next Steps

1. Inspect both current route groups to select a protected reserve and confirm where it exits under each reachable phase.
2. Enforce reserve availability before changing route state; test early fall, closed ordinary supports, and simultaneous individual returns. Verify reserve capacity for the full party separately from expedition failure.
3. Connect four-player expedition failure on the fall path to the existing checkpoint flow and keep landing safety checks. Verify that individual falls do not reset the expedition.
