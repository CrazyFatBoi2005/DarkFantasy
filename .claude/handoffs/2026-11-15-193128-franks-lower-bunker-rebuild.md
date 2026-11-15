# Handoff: FranksConveyor — перестройка нижнего уровня

## Session Metadata

- Created: 2026-11-15 19:31 Asia/Almaty
- Project: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-farm-lower-rebuild
- Branch: codex/farm-lower-rebuild from origin/main 3ff10f9a

## Handoff Chain

Continues from [farm playtest repairs](2026-11-15-182013-franks-farm-playtest-pr.md). PR #5 is a separate upper-farm change; it contains the wagon and yard cleanup. Main user's active Unity checkout was not edited.

## Current State Summary

The user's screenshot showed the caretaker at the back of a room with intersecting dark rock surfaces and a uniform concrete-like lintel. The lower level was visually rebuilt across the whole existing route. A branch holds the scene, materials, and 12 matched pairs from actual Play Mode. Visual acceptance by the user is still pending. The user also asked whether dithering was disabled. Both scene versions use Readable grain 0.85 while rendering the live co-op player camera at 224 world lines. URP camera dithering was already off in the baseline. F10 was exercised using an actual input event.

## Codebase Understanding

## Architecture Overview

The approved lower route and role split are authored under the lower bunker root. Keep lift and cargo gameplay separate from its stonework. The old optional worker barn is a separate scene root with active gameplay references; it received an enclosed visual approach.

## Critical Files

- Assets/Game/Scenes/FranksConveyor.unity — authored topology, active collider set, materials and new lower decoration groups.
- Assets/Game/Art/LowerBunkerRebuild — project-local textures, tiled materials and meshes.
- Assets/Game/Scripts/Rendering/ReadablePixelCanvas.cs — per-camera grain, set during world rendering and cleared afterward.
- Assets/Game/Scripts/Rendering/FranksConveyorVisualStudy.cs — current F10 look cycle.
- docs/levels/franks-lower-bunker-art.md — zone changes and evidence.

## Key Patterns Discovered

Batch camera images without post were used only for diagnosis. Evidence is a solo host using the real player camera and its post stack. The older LowerBunkerTraversalProof looks up the parked scene Player root; the co-op lobby uses a spawned player instead.

## Work Completed

## Tasks Finished

- [x] Added independent materials for masonry, flags, oak and metal; kept the Ashen Night grading unchanged.
- [x] Rebuilt the visual connections and added zone-specific practical details throughout the lower level. Removed five obstructing cavern rock renderers without changing their colliders.
- [x] Measured all original collider invariants and checked 12 live before/after camera poses.
- [x] 23/23 targeted EditMode checks passed. The same solo capsule probe passed the lift, corridor, both rooms and the work deck before and after, and stopped at exactly the same pre-existing stair tread in both scenes.

## Files Modified

Only the Unity scene, lower-local art assets, documentation and comparison media belong to the change.

## Decisions Made

Preserve the user-approved floor plan, sightlines and room functions. Make doors, consoles and staffed work positions readable with local lights; leave the unused volume of the bunker dark. Do not rewrite the main render to correct materials. No new Meshy expenditure.

## Pending Work

## Immediate Next Steps

1. Review the matched Unity images and play the lower shift to assess art acceptance.
2. Validate in a two-person session if an issue depends on roles, player head tracking or network progression.

## Blockers/Open Questions

The exact look the user calls “дизеринг” may refer to an ordered pattern instead of the existing Readable grain. The latter was measured active; no global change was applied.

## Deferred Items

No new NPC animation, quest programming or lower multiplayer gameplay was designed in this art change.

## Context for Resuming Agent

## Important Context

User wanted the existing geometry and atmosphere references, with the hand-painted low-poly language of their skeleton, a damp old bunker, safe glass toward the caretaker, localized amber and sparse colder magic. Do not reuse these references as a prompt for photorealistic surfaces.

## Potential Gotchas

If the worktree has untracked capture scripts, import settings or font regeneration, exclude them from shipping. The rollback scene outside Assets is under output/lower-rebuild and is separate from the authored scene.

## Environment State

- Unity 6000.5.10f1; screenshots captured on macOS using the solo lobby on test port 17973.
- Never reset or push the user's original divergent local main. Upper PR #5 remains independent.
- EditMode results and Play settings log are under output/lower-rebuild.

## Related Resources

- docs/game-design/color-palette.md
- docs/levels/franks-lower-bunker-art.md
- docs/team/playtest-media/franks-conveyor-2026-11-15/lower-rebuild/
