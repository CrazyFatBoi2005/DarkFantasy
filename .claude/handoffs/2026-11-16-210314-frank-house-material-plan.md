# Handoff: Frank’s house windows, sheep input, and the material plan

## Session Metadata
- Created: 2026-11-16 21:03:14
- Project: DarkFantasy, Herdr workspace wCG
- Branch: codex/frank-house-roof-texture

## Current State Summary

The house test scene now has six first-floor windows and four second-floor windows. Nine shutters block the regular windows; the 1.55 × 1.35 m office opening and its vertical ladder stay usable. E no longer releases the held sheep. Short Q releases with no launch; held Q throws. The three floors are documented at one scale, with exterior choices A/B/C and four interior material sketches. The user approved the aligned facade diagram and the enlarged porch. The scene now has a 5.6 × 2.5 m covered porch, three vertical window pairs and a retained ladder route. The user approved the two-view exterior master in `design/concepts/frank-house-exterior.png`. The test scene exterior now uses nine new 64×64 maps and the approved trim, plinth, shutters, hardware, porch and ladder details.

## Codebase Understanding

## Architecture Overview

FrankHouseFirstFloorSetup authors the three floors, doors, exterior finishes and navigation sources for the standalone test scene. The shared player handles release for the only current two-handed throwable, the house sheep. There is no scene-side replacement player or separate input path.

## Critical Files

| File | Purpose |
| --- | --- |
| `Assets/Game/Editor/FrankHouseFirstFloorSetup.cs` | Authoritative coordinates, shutter placement, layout assertions and capture |
| `Assets/Game/Scenes/Tests/FrankHouseFirstFloor.unity` | Playtest scene with nine shutters and the office escape route |
| `Assets/Game/Scripts/Items/ItemHands.cs` | Shared pickup, release, throw and legacy prompts |
| `docs/game-design/farm/house-material-concept.md` | Plan, material options and next verification |
| `docs/testing/frank-house-first-floor/material-plan.svg` | Scale diagram of the current scene |

## Work Completed

- Built and asserted the house layout in Unity 6000.5.10f1. The final save changed only the six exterior wall groups with windows; the full rebuild was also checked.
- Play Mode reproduced E dropping the sheep away from the ladder, then confirmed E holds at both positions, tap Q releases, and hold Q launches. Edit Mode ThrowTests passed 33/33. The multi-client path was not retested.
- Measured the shared Player prefab: unit root scale; 1.70-unit rig from sole to skull, 1.70-unit controller, 0.3601-unit capsule radius. Frank's authored height is 2.20. The rule PR is separate.
- Captured matched facade and carry comparisons. The current exterior master replaces the earlier pale stucco candidates: faded horizontal siding, dark oak trim, low stone plinth and slate. Both painted views were checked through the existing Unity Readable renderer at 398×224.

## Decisions Made

- Keep closed windows as a partial clue to occupied space; reserve the exterior climbing affordance for the open office window.
- Use the exact openings and floor measurements from the plan. Treat concept images as surface references, not geometry.
- Adopt 1 Unity world unit = 1 metre; preserve the shared player prefab.

## Immediate Next Steps

1. Review the house exterior in the saved Unity test scene before integrating it into the farm. Matched before/after shots and 224p/day/lantern views are in the house review folder. Scene assertions confirmed the same physics colliders and working openings; courtyard dressing and production scene lighting were not changed.
2. After team review, check integration of [house PR #57](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/57) (stacked on [#48](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/48)) and [world scale PR #59](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/59) (codex/world-metric-scale). Keep both Herdr worktrees until merged and until their local files are accounted for. Then follow AGENTS.md closeout.
3. Verify the selected approach in the production map separately; this change shipped to the house test scene only.

## Important Context

The 64×64 rule describes material tiles, not the camera resolution or world size. Keep palette C and the raised sill, and avoid turning all new windows into sightlines. The window layout does not change the exterior route from the ground with a sheep or the ability to return down the ladder.

## Environment State

Temporary Unity scripts, brief proof logs, and generated art originals are local only. Other output files in the house worktree were already untracked before this task. Respect the two-editor machine-wide limit and leave other sessions untouched.

## Related Resources

- `docs/game-design/farm/house-architecture-pass.md`
- `docs/testing/frank-house-first-floor/README.md`
- `docs/game-design/color-palette.md`
