# Handoff — advance the shared dialogue clock

Continues [the compact dialogue handoff](2026-11-28-002516-compact-dialogue-wheel.md).

## Current State Summary

The player reported that skipping Frank's conversation stopped the voice and revealed all text while the original reading timer kept running. The request was to reproduce this on Frank and fix the shared scripts. [PR #133](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/133) targets main from the Herdr branch codex/dialogue-line-skip.

## Decisions Made

The existing first press reveals the text. Once the line is fully visible, the next confirm or left click advances a timed answer or a closing line. An open choice keeps its normal controls. A solo participant controls their own conversation. A strict majority of human participants can advance a shared spoken line. Wheel animation skip retains its existing unanimous rule.

## Architecture Overview

The presenter owns input for the normal dialogue panel. The subtitle overlay owns input for a closing line and calls back into the director with the captured line identity. The server shortens the active deadline. Natural and early completion both run the existing state machine, including the committed choice, quest effects and release of player locks. A repeated or late packet for a previous line cannot count toward the next one.

## Critical Files

- `Assets/Game/Scripts/Dialogue/Group/DialogueDirector.cs` and `Assets/Game/Scripts/Dialogue/Group/DialogueDirector.Solo.cs` own server timing.
- `Assets/Game/Scripts/Dialogue/Group/DialoguePresenter.cs` and `Assets/Game/Scripts/Dialogue/Group/DialogueSpeech.cs` own input and voice reveal.
- `Assets/Game/Editor/Tests/GroupDialogueNetworkTests.cs` exercises owner checks, strict majority, delayed input and completion.
- `docs/game-design/group-dialogue-runtime.md` describes player controls and the network rule.

## Validation Performed

Unity 6000.5.10f1 passed all 123 targeted tests, including a host with three remote NGO clients inside one editor. The live FranksConveyor solo run exercised the authored farm briefing with synthetic Enter input. From the advance key to the next node, the spoken answer changed from 2.848 seconds to 0.016 seconds and the closing line from 13.762 seconds to 0.009 seconds. The capture verified that the first press revealed without advancing and the farm received its normal briefing completion. The screenshots are in `docs/validation/dialogue-line-skip/frank-timing.jpg`.

In GroupDialogueLab, the same result-line click still showed the old answer after half a second on main. With the fix, the next vote was already open. See `docs/validation/dialogue-line-skip/group-timing.jpg`. The lab used one human host and one simulated voter.

## Important Context

The shared director is present in FranksConveyor, PortalFloor, CastleTutorialLab and GroupDialogueLab. The reproduction used FarmFrankIntake on the farm. Standalone multiplayer across separate machines was outside this run.

## Immediate Next Steps

Review PR #133 and its two timing comparisons. Keep the Herdr workspace and local branch while the PR is open. After an authorized merge, verify the integration and clean up the local branch and workspace.
