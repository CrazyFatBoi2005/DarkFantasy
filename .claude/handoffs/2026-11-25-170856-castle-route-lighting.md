# Handoff: Castle tutorial route lighting

## Session Metadata

- Date is 2026-11-25.
- DarkFantasy Herdr branch is `codex/castle-tutorial-controls`.
- Review is [draft PR 109](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/109) against `main`.

## Current State Summary

The user asked to restore visible dithering in the bottomless moat and reveal the castle tutorial section by section with light and an ignition sound. The route now uses wall and standing torches in the four training lanes, the meeting hall, the orb room and the exit. The moat uses a slightly raised cool tone on the existing unlit surfaces.

## Codebase Understanding

## Critical Files

| File | Responsibility |
|---|---|
| `Assets/Game/Scripts/Castle/CastleRouteFlame.cs` | Local-viewer radius, ignition, hold and fade-out. |
| `Assets/Game/Editor/Castle/CastleTutorialBuilder.Lighting.cs` | Places fixtures from obstacle and room geometry. |
| `Assets/Game/Art/LightSources/Torch/CastleRouteTorch.prefab` | Shared fixture, warm light, flame and spatial AudioSource. |
| `Assets/Game/Art/Hub/CastleSurfaces/Moat.mat` | Unlit tone used by the abyss walls and visual masks. |

## Architecture Overview

The builder places fixture instances in both scenes. The local player controls which lights and audio sources are active. The moat uses the common pixel presentation pass.

## Work Completed

- Replaced the 64 old fixed training lights in each scene with 60 shared fixture instances. Both the game scene and the standalone lab use the same prefab.
- Kept the existing Watcher gaze light and the magical device, niche, table and orb lights.
- Added a 0.46 s original mono ignition. The audio travels from the corresponding fixture, plays once per reveal and ends while the flame stays lit.
- Captured the game scene from the regular player camera. The abyss comparison shows the actual output at the two material colors, with a magnified crop of the floor-free portion.

## Pending Work

## Immediate Next Steps

1. Review the screenshots and check the ignition level during a hands-on run.
2. If the approved lighting needs adjustment, move fixtures and their reveal points in the scene and keep the builder authoring positions aligned.
3. Keep the Herdr checkout available until the PR merges. Verify the pushed target includes the final branch work, then follow the repository closeout instructions.

## Context for Resuming Agent

## Important Context

- The flame has a physical position. `Reveal Offset` and `Reveal Radius` allow that flame to turn on earlier when the player needs advance notice, especially the landing and the target.
- The source of player dithering is the shared render configuration. Pure black falls below the shader's dither ramp. The tested cool material tone retains it without making a wall edge visible.
- Only the local viewer drives the presentation. A two-client run did not form part of this validation.
- Screenshot automation entered through the real Lobby and used teleports between viewpoints after recording the earlier scene. The traversal tests use the ordinary tutorial controls in the standalone lab.

## Environment State

- Unity 6000.5.10f1. The temporary verification project is `/private/tmp/df-castle-main-m3iU9h`. Capture scripts in that copy are review-only.
- The earlier live tutorial was opened from a different temporary project. Check Unity editor processes before launching another editor.

## Related Resources

- [Castle build plan](../../assets-review/portalfloor-buildplan.md)
- [Route light comparison](../../docs/validation/castle/route-lights-before-after.jpg)
- [Ignition comparison](../../docs/validation/castle/route-torch-reveal.jpg)
- [Abyss dithering](../../docs/validation/castle/abyss-dither.png)
