# Handoff: Ферма Фрэнка — материалы лифта и нижнего уровня

## Session Metadata

- Created: 2026-11-16 18:59 Asia/Almaty
- Project: `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-frank-lift-lower-texturing`
- Branch: `codex/frank-lift-lower-texturing`, based on main `5d7782c6`.

## Handoff Chain

- Continues from [the earlier bunker art pass](2026-11-15-193128-franks-lower-bunker-rebuild.md).
- Prior movement regression: [lift and rest wall](2026-11-16-033711-farm-lift-and-rest-wall.md).

## Current State Summary

The user edits the backyard in their own main while this worktree handles sublevel art. The current pass uses new color maps in three dedicated existing materials; the scene, collision, game logic, and global lighting and grading are unchanged. The asset base color was prepared locally from project sources; the live Blender connector was unavailable. There was no Meshy usage.

## Codebase Understanding

The farm's material instances are already assigned to distinct zones. Keeping their GUIDs and changing their base maps allows scene edits to merge without a Unity scene conflict. The lift and lower corridor share one masonry material; the cabin, gates and lift shell reuse a UV atlas. The shaft roof and floor magic retain their existing materials. The server lift replicates a trip start and duration and currently maps them to a linear cabin displacement; this pass does not adjust that behavior.

## Files Modified

- `Assets/Game/Art/FarmSublevelTextureR1/`: two 128×128 tiled color maps and one 256×256 cabin atlas.
- Existing materials `Bunker corridor masonry.mat`, `Worn flags.mat` and `StoneLift_PaintedStone.mat`.
- [Plan and evidence](../../docs/levels/franks-lift-and-lower-review.md).

## Decisions Made

Keep the user-approved dark bunker plan and floor magic. Use a consistent hewn stone surface from the shaft into the corridor and retain existing localized amber light. Leave working and sorting geometry untouched until a two-player replay exposes actual problems.

## Pending Work

## Immediate Next Steps

1. Replay the ride with two clients, an in-hand item and loose cargo; prototype acceleration and docking on the same replicated clock only after documenting the baseline.
2. Walk the full lower route and try the booth stair from a lateral approach. The earlier traversal stopped at that tread; the current texture capture only verifies views, not traversal.
3. Test the accepted split-station information rules, rejected manifest return, and the post-acceptance shutter from both player positions.

## Validation

Matched comparison frames use the existing first-person camera and 224-line world render. The in-shaft camera is staged at a reference elevation for material review; it does not validate motion or multiplayer. No scene changes are included in the texture branch. EditMode: 10/10 targeted tests in RuneFreightLiftCargoTests and FarmArrivalRegressionTests.

## Important Context

Keep this branch free of changes to the scene file so the user can continue editing the yard. The proposed lift easing needs separate engineering and a two-player verification.

## Environment State

Unity 6000.5.10f1. The user’s active Unity instance and their main checkout were not modified. Generated font updates and the temporary capture scripts are excluded.
