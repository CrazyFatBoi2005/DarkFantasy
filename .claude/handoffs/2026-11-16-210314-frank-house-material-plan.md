# Handoff: Frank’s house windows, sheep input, and the material plan

## Session Metadata
- Created: 2026-11-16 21:03:14
- Project: DarkFantasy, Herdr workspace wCG
- Branch: codex/frank-house-roof-texture

## Current State Summary

The house test scene now has six first-floor windows and four second-floor windows. Nine transparent glazed panes block traversal through the regular windows; the 1.55 × 1.35 m office opening and its vertical ladder stay usable. E no longer releases the held sheep. Short Q releases with no launch; held Q throws. The three floors are documented at one scale, with exterior choices A/B/C and four interior material sketches. The user approved the aligned facade diagram and the enlarged porch. The scene now has a 5.6 × 2.5 m covered porch, three vertical window pairs and a retained ladder route. The user approved the two-view exterior master in `design/concepts/frank-house-exterior.png`. The test scene exterior now uses nine new 64×64 maps and the approved trim, plinth, shutters, hardware, porch and ladder details.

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

- 2026-11-17: replaced the carrying ring and short hook in the preview with a supported wall bracket: a bolted vertical strap, horizontal arm, curved brace, short hanger and an exterior scroll. The real lamp body, flame and wick light are reused. Unity captured an oblique side view and matched route images from the committed PR scene because the local scene on disk contains an older saved layout; the local scene was left intact. Production placement still awaits review.

- 2026-11-17: replaced the rejected lamp proxies in the route review with the existing ring-lantern model hung on a simple iron hook, and the existing candle/holder placed beside the key. Both use their existing Fire profiles with short point lights at the wick. The masked spot is retained only for the stove aperture. Readable Renderer capture and 24 animated porch frames verified; working scene, portable prefabs and game logic were left unchanged. The project style guide now records natural light, established magic or a nearby candle as the preferred ways to draw attention to a prop.

- 2026-11-17: user required an explainable source for every light and flagged that the first route stills omitted game pixelization and dither. Recorded the rule in `docs/game-design/color-palette.md`. Recaptured five pairs with the Player prefab's Readable Renderer, native 398×224 world, and PixelPresent ordered dither (0.85, 40 steps); the capture confirms a pixel difference with the dither toggled. B uses visible wall lanterns and the existing stove, with a non-emissive key proxy. The route is still a review copy; player traversal and audio remain untested.

- 2026-11-17: drafted the room-by-room house light and sound plan and rendered five matched A/B frames on a temporary copy. B keeps the stove light, lowers the room fill and adds isolated cues at the porch threshold, hall return, stair treads/landing and key shelf. Same furniture proxies in both passes, original scene unchanged. See `docs/game-design/farm/house-light-and-sound.md`; Play Mode traversal and audio are still pending. The independent global-light work was assigned by the user to another session.

- 2026-11-17: user selected B (faceted volumetric puffs), then requested a framed firebox and constrained light. Saved selected smoke and existing torch fire in the house. Added one framed hinged grate with latch and one short Spot light with a 64×64 aperture mask, without shadow maps or a lighting bake. Isolated Play Mode checked three lit flames, the active masked light and 17 live smoke particles rising; house geometry, all door checks and original networking IDs passed. The grate is visual only, audio and GPU profiling are pending. PR #57 remains open; the existing worktree is still in use.

- 2026-11-17: rendered a VFX review with the shared torch profile behind a stove grate, one warm local light, and two chimney candidates: A thin billboard trail, B faceted mesh puffs. Unity rendered 60 distinct frames per track. The reproducible capture is `Assets/Game/Editor/FrankHearthVfxReview.cs`; the working scene is unchanged. PR #57 holds GIF comparisons, with sound direction in the VFX audio brief.

- 2026-11-17: replaced the stove and chimney's shared rubble masonry with the separate `HouseStoveBrick64` point-filtered tile. Unity verified the material and captured matched room/roof shots. The saved scene differs only in seven material references; the basement, roof and play geometry are untouched. The open editor's unsaved scene was preserved.

- 2026-11-17: closed the north and east sides of the ground-floor basement stair corner and added the stone stove and chimney. The saved house passed the Unity corner, stairs, roof, window and door assertions. The stove was made shallower and the flue was moved back to preserve both door approaches. Matched shots are under `docs/testing/frank-house-first-floor/stair-*.png`; change submitted to house PR #57. The actively open editor had unsaved changes, so they were preserved and the authored scene was verified using an additive copy.

- Drafted a lore-based furnishing brief for every room and an Object List with 20 furnishing groups and five separate story/gameplay entries. Mapped both to the existing scene layout. No concept images, paid Meshy jobs or Unity edits were made in this pass.

- Built and asserted the house layout in Unity 6000.5.10f1. The final save changed only the six exterior wall groups with windows; the full rebuild was also checked.
- Play Mode reproduced E dropping the sheep away from the ladder, then confirmed E holds at both positions, tap Q releases, and hold Q launches. Edit Mode ThrowTests passed 33/33. The multi-client path was not retested.
- Measured the shared Player prefab: unit root scale; 1.70-unit rig from sole to skull, 1.70-unit controller, 0.3601-unit capsule radius. Frank's authored height is 2.20. The rule PR is separate.
- Captured matched facade and carry comparisons. The current exterior master replaces the earlier pale stucco candidates: faded horizontal siding, dark oak trim, low stone plinth and slate. Both painted views were checked through the existing Unity Readable renderer at 398×224.

## Decisions Made

- Keep regular windows glazed and reserve exterior climbing for the unglazed office window.
- Use the exact openings and floor measurements from the plan. Treat concept images as surface references, not geometry.
- Adopt 1 Unity world unit = 1 metre; preserve the shared player prefab.

## Immediate Next Steps

Review the five house lighting pairs and validate readability in motion before transferring the prototype. Start furniture art with the room silhouette anchors and keep a clear path from the hall through the living room to the upper stairs.

Smoke B is selected and installed. If requested, profile the aperture light on the target device, or compare a baked static fill plus live flicker. A full multiplayer pass and audio are still outstanding.

1. Block out the main furniture volumes, especially in the office and at the two stair approaches. The first concept batch is furniture groups F01, F02, F03, F11, F13 and F17 in the Object List. Approve the masters before any paid Meshy jobs. Preserve the open office window, landing and sheep throw route.
2. After team review, check integration of [house PR #57](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/57) (stacked on [#48](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/48)) and [world scale PR #59](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/59) (codex/world-metric-scale). Keep both Herdr worktrees until merged and until their local files are accounted for. Then follow AGENTS.md closeout.
3. Verify the selected approach in the production map separately; this change shipped to the house test scene only.

## Important Context

The 64×64 rule describes material tiles, not the camera resolution or world size. Keep palette C and the raised sill, and avoid turning all new windows into sightlines. The window layout does not change the exterior route from the ground with a sheep or the ability to return down the ladder.

The early farm lore presents the wife's departure; the newer basement plan places her body there. Keep the letter as what she wrote and the basement as what players discover. The time and cause of her death, culpability and the daughter's fate remain open. Repaired furniture as a recurring motif and proposed uses for the spare rooms are draft interior ideas.

## Environment State

Temporary Unity scripts, brief proof logs, and generated art originals are local only. Other output files in the house worktree were already untracked before this task. Respect the two-editor machine-wide limit and leave other sessions untouched.

## Related Resources

- `docs/game-design/farm/house-room-design.md`
- `docs/game-design/farm/house-object-list.md`

- `docs/game-design/farm/house-architecture-pass.md`
- `docs/testing/frank-house-first-floor/README.md`
- `docs/game-design/color-palette.md`
