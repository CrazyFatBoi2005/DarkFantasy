# Handoff: player-facing text in menus and FranksConveyor

Continues from [the shared UI technical closeout](2026-11-27-182000-ui-technical-closeout.md).

## Current State Summary

The user asked to see the game's current screens and remove visible test wording in gameplay, including FranksConveyor, with no requirement to replace every retired caption. PR #122 covers the terminal menu, the standalone farm entrance, and the ritual room at the end of the Conveyor.

## Important Context

The world interactions and objectives provide action prompts from gameplay state. Keep farm sorting signs, the manifest, the Atlas, dialogue, subtitles, and HUD cues. The separate lab captures demonstrate real UI, with fixture dialogue or test state where needed. They are not evidence that lab-only helper text appears on the production route.

## Immediate Next Steps

PR #122 remains in draft. The graphics-only yard check passed on main. In the final variant it timed out waiting for two healthy sheep to move with the gates closed. Recheck that scenario before merging. Review the four Unity before-and-after captures in PR #122. The user can review the live UI gallery and identify any additional placeholders encountered in the player route. Merge when the user gives the go-ahead.

## Architecture Overview

AdaptiveMainMenu provides the terminal boot and the direct connection choice. FarmSheepPlaytest is the standalone connection UI. Its Host, Join, and Solo operations continue through the same NGO entry points. FranksConveyor contains the retired ritual-room caption. The ritual action and objective are provided by ConveyorLevel.

## Critical Files

- Assets/Game/Scripts/UI/AdaptiveMainMenu.cs
- Assets/Game/Scripts/FranksConveyor/FarmSheepPlaytest.cs
- Assets/Game/Scenes/FranksConveyor.unity
- Assets/Game/Editor/FranksConveyor/FranksConveyorBuilder.cs
- docs/ui/visual-standard.md
- docs/ui/evidence/2026-11-27-style/player-text/README.md

## Files Modified

Removed the font name from the boot log and localized the direct-connection and farm-entrance labels. Cleared the ritual-room caption and removed its builder call. Added four matched screenshots and a short section on player-facing text.

## Decisions Made

Use the label «НАПРЯМУЮ» or DIRECT for real direct transport. Label the farm's solo entry as a player action, since it starts the live level. Retire the ritual caption without an onscreen replacement and keep the actual goal and interaction hint.

## Assumptions Made

The requested cleanup applies to player-facing scenes and normal gameplay. Standalone developer scenes remain available. The gallery combines fresh Unity captures and recent native evidence for the same UI, including individual panels captured with test scenarios.

## Potential Gotchas

The focused test run without graphics passed 42 cases and skipped the graphics-only yard scenario. Native pre/post captures passed the terminal and farm-entrance path. The first two graphics trials with the complete caption object removed stopped at the sheep-inspection assertion. The same test passed on the baseline. The final variant preserves scene objects and changes only the text and its presentation. The final graphics test stopped at a different assertion, healthy sheep movement, before the inspection action. The cause is unconfirmed.
