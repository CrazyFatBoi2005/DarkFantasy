# Handoff: Frank's Farm portal introduction

Continues from [the perched raven's eye effects](2026-11-26-091813-franks-conveyor-raven-eye-vfx.md). Work is in the Herdr checkout for [PR #127](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/127).

## Current State Summary

The user provided nine Raven sentences for the farm's opening and approved a mandatory, automatic briefing for all arriving players. Each sentence is a subtitle, without speech, interaction, or response options. The "Дом Фрэнка там." line shows the farmhouse. The next line returns to the Raven at the portal.

## Critical Files

- `Assets/Game/Data/FarmRavenArrival.json` contains the exact nine lines and the house cue.
- `Assets/Game/Scripts/FranksConveyor/RavenArrivalLook.Intro.cs` schedules the shared clock, subtitles and owner-camera framing.
- `Assets/Game/Scenes/FranksConveyor.unity` points the existing Raven at the script and the authored farmhouse shot.
- `Assets/Game/Editor/Tests/RavenArrivalTests.cs` covers the saved scene, automatic subtitles, focus, and return to gameplay.
- `docs/game-design/farm/level-design.md` records the accepted opening.
- `docs/validation/farm-raven-intro/raven-intro.jpg` shows the old arrival and the three live camera beats.

## Work Completed

Replaced the interactive arrival dialogue with automatic subtitles and reused the existing player focus. The shared timeline starts when each arriving client has rendered its world camera. The house is framed from the approach side with the same gameplay camera because trees obscure it from the portal. The body stays at its spawn and the camera returns to the Raven on the next line.

## Decisions Made

Use the existing Raven, subtitle style and input lock, and keep the text in the authored arrival asset. The portal shot and farmhouse shot are configured in FranksConveyor. A participant who connects during the arrival stage after the initial group sees the introduction from its first line without restarting the other players' sequence.

## Validation Performed

Standalone macOS solo and two graphical processes passed all nine automatic subtitles, the three camera views and control restoration. The widest recorded gap between host and client subtitle changes was 0.003 seconds in the passing take. The earlier trial showed the remote player's first line starting late during graphics initialization. The first-render readiness handshake fixed that in the repeated trial.

## Important Context

The tested entry point is the farm scene's own host, join and solo launch. Do not infer that the castle departure route already sends players to FranksConveyor. The test harness and Unity's generated import changes stay outside the PR.

## Pending Work

The team reviews PR #127. The near-house frame is shown from the real scene with a local render pose. The user can review it before the next stretch of the route is designed.

## Immediate Next Steps

1. Review PR #127 and its portal, house and return frames.
2. After merge is authorized and complete, verify integration and clean up this Herdr checkout.
