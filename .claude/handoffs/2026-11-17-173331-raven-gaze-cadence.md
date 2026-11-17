# Handoff: Calm raven gaze

## Session Metadata

- Created: 2026-11-17
- Branch: `codex/raven-gaze-cadence`, [PR #82](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/82)
- Continues from: [Raven aura and neck](./2026-11-17-154341-raven-aura-fit.md)

## Current State Summary

The user found the repeated fast head swings distracting and asked for longer pauses and natural variation. The raven now holds each idle pose for 2–4 seconds. The server samples fresh small offsets on all three axes around the actual player instead of alternating between predetermined tilt sides. It can re-aim sooner if the player moves substantially or the subject changes, so it still looks at its interlocutor. The shared gaze remains sampled at 8 fps.

## Important Context

FranksConveyor already uses the shared V19 arrival prefab and existing solo dialogue. No model, aura, animations, placement or scene changes are needed. The 2–4 s range is a first tuning, pending player feedback. Run the start-to-dialogue check in a separate Unity graphics invocation from temporary screenshot harnesses, because the editor can retain state when domain reload is disabled.

## Work Completed

- Reused the host-driven gaze and the existing rotation angles.
- Recorded eight-second stationary-player captures from the same farm camera before and after the change. The evidence sheet contains native samples and the measured events above two degrees.
- Added a regression check that a stationary player's raven still changes poses, and holds the pose within the configured range before changing again.

## Decisions Made

Keep the perch stationary. Interpret random position in this request as varied head pose around the player's position. Early follow reuses the same offset; it does not pick a new roll.

## Immediate Next Steps

1. Review the matched gaze comparison and playtest the proposed timing.
2. After an authorized merge, preserve unrelated local changes before updating the open main checkout.

## Files Modified

- `Assets/Game/Scripts/FranksConveyor/RavenArrivalLook.cs`
- `Assets/Game/Editor/Tests/RavenArrivalTests.cs`
- `docs/superpowers/specs/2026-11-17-raven-v19-performance.md`
- `docs/game-design/references/raven-v19-prefab/gaze-cadence-comparison.png`

## Pending Work

- Two-client session playback and standalone builds were outside this solo farm check.
