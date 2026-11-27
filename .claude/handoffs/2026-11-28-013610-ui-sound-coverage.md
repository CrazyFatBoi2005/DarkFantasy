# Handoff: UI sound coverage

- Created 2026-11-28 in DarkFantasy, Herdr workspace `wEK`, branch `codex/compact-dialogue-surface`.
- Pull request [#123](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/123). Continues the [compact dialogue and staged wheel](2026-11-28-002516-compact-dialogue-wheel.md) handoff.

## Current State Summary

The follow-up expands local audio feedback across game UI. It uses 16 original OGG clips from the free CC0 Kenney Interface Sounds pack. The asset registry and screen-to-cue mapping are available in the repository for later sessions.

## Architecture Overview

`UiAudio` resolves the cues and plays them locally, with one shared 2D source, master volume, and same-cue suppression within a frame. The UI plays events from changed values, actions, or confirmed results. World audio and the wheel's phase-bound audio keep their own sources.

## Critical Files

- `Assets/Game/Scripts/UI/UiAudio.cs` maps cues to imported clips.
- `Assets/Game/Scripts/UI/UiSoundSlider.cs` and `Assets/Game/Resources/UI/Library/Slider.prefab` define shared mouse and navigation feedback for master and voice volume.
- `Assets/Game/Editor/UiPrefabLibraryBuilder.cs` regenerates the same shared slider.
- `Assets/Game/Editor/Tests/UiAudioInteractionTests.cs` covers clip imports and native slider events.
- `docs/audio/sound-list.md` maps actions to clips and `Audio/Sources/CREDITS.md` records the source.

## Files Modified

Shared buttons, the menu and its form, sliders, the room connection panel, dialogue and speech skip, the Atlas, item inspection, shop dismissal, checks, the Conveyor manifest and microphone, and HUD denial messages.

## Decisions Made

The player requested a free UI pack and coverage across the game. Slider feedback plays once on release of a changed value or on a keyboard step. Repaints and passive cursor movement remain quiet. Confirmations from the shop, equipment, and group vote use the resolved local result. Changed settings, room connection success, and fast dialogue advancement use different clips.

## Important Context

The PR has existing screenshots and a Unity recording of the dialogue wheel. This follow-up changes sound feedback. Unity creates test captures and importer churn in the worktree. Preserve local work and stage only files relevant to this change.

## Verification

The first native Unity run passed 252 checks, including both new audio tests. The final run passed 287 of 287 checks, including the two audio checks, farm scene, player map integration, dialogue networking, and the castle purchase and exit scenarios.

## Assumptions Made

Feedback is scoped to gameplay UI. Developer overlays and continuous gameplay status displays are outside this pass. Live Relay and Vivox services require separate testing.

## Potential Gotchas

The branch shares an open PR with the compact dialogue and wheel work. When the team merges it, verify the integrated commits and use the prescribed Herdr cleanup.

## Immediate Next Steps

Review PR #123 in Unity. Listen to shared UI feedback in a group session using a live room and Vivox if needed for sound tuning.
