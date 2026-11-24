# Handoff: Fence style presets and stone wall

## Session Metadata

- Created: 2026-11-24 (Asia/Almaty)
- Project: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-fence-style-presets
- Branch: codex/fence-style-presets
- PR: https://github.com/CrazyFatBoi2005/DarkFantasy/pull/97
- Continues from: 2026-11-24-041445-franks-conveyor-junction-migration.md

## Current State Summary

The user requested that the existing fence builder support other fence types, starting with stone. FenceRoute now discovers FenceBank assets in its style menu. Choosing a different bank and rebuilding retains the previous control points and branch anchors.

## Work Completed

- Added the style picker and default wooden style for newly created routes.
- Allowed banks with a single section variant.
- Added an optional upright fitting mode for solid sections. A span stays horizontal on sloped ground and reaches both endpoints. Shared posts cover the adjacent section tops.
- Added a new stone style with two beveled, staggered limestone section meshes, solid colliders, and a shared masonry post.

## Decisions Made

- A route chooses one style bank. Additional styles reuse the existing section and post prefab interface.
- Reuse the farm's limestone and foundation materials. The stone style has its own prefabs and collision. Existing wood graphics and checked-in scenes are preserved.
- Preserve all route positions and connections on switching the bank. Rebuilding remains explicit.

## Critical Files

- Assets/Game/Editor/Environment/Fences/FenceRouteEditor.cs
- Assets/Game/Scripts/Environment/Fences/FenceBank.cs
- Assets/Game/Scripts/Environment/Fences/FenceSequence.cs
- Assets/Game/Editor/Tests/FenceRouteIntegrationTests.cs
- Assets/Game/Editor/Tests/FenceSequenceTests.cs
- Assets/Game/Art/StoneFences/StoneWall.asset
- docs/testing/fence-style-presets/

## Pending Work

- Await team review of PR #97. Merge requires separate authorization.

## Immediate Next Steps

1. Review the stone style and matched comparison at PR #97.
2. If the PR merges, verify the branch is in main and perform Herdr cleanup.

## Important Context

- Previous PR #93 is merged into main at 4725fcfb7. The new worktree uses that integrated version of FenceRoute.
- A maximum of two Editor processes, including batch mode, applies across the machine. The test launcher waits until a slot is free.
- The temporary Unity generator and raw validation outputs live in /tmp/df-stone-fences.Ik19zT.

## Validation

Unity 6000.5.10f1 passed 15/15 targeted Edit Mode tests. The Unity capture switched a T junction on a slope from wood to stone in a disposable scene. A second capture temporarily applied the stone bank to the livestock yard route in FranksConveyor. The farm preview rebuilt 42 posts and 41 spans. No checked-in scene was changed.

## Environment State

PR #97 contains the implementation, reusable stone assets and three Unity captures. The original project checkout has unrelated work and is not used to author this feature.

## Potential Gotchas

The style change applies after Rebuild fence. Flat and sloped masonry use the same generated group lifecycle and scene ground allow-list as the wooden style.
