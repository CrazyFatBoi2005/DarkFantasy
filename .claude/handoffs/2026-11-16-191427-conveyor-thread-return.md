# Handoff: Conveyor thread return

## Current State Summary

First lower bunker slice implemented on Herdr workspace wCD, branch codex/conveyor-thread-return from origin/main at d09c61de. Shared player prefab and scene geometry are intact. The main checkout contains unrelated work and was not edited. Runtime acceptance remains pending.

## Important Context

The design source is the main checkout's docs/game-design/thread-return-spec.md (11 Nov, including the overriding approved ash and ally revive rules). It was absent from origin/main. The user explicitly selected staying in skull form after landing in solo. Approvals cover body ash, individual return and initial level work. Do not replace the common player prefab or the team's checkpoint rules.

## Work Completed

Integrated lower hazard handling into ConveyorLevel and the existing SkeletonWorld snapshot relay. Reuse original death, skull physics, input, and thread material. Preserve actual visited support history; recheck static floor and occupancy at placement. Added one EditMode test of static clear landing versus occupied and moving support. Updated the game design index and linked the slice documentation.

## Decisions Made

- The first region is the lower bunker bypass, anchored to the existing current route rather than the retired straight pier.
- In sole-player mode the skull can move after landing; body revival remains the existing ally mechanic.
- Individual returns leave the world state in place. Team checkpoint restore cancels pending individual placements and clears visits.
- Existing player prefab is shared; only the farm level installs the lost-skull handler.

## Critical Files

- Assets/Game/Scripts/FranksConveyor/ConveyorLevel.ThreadReturn.cs
- Assets/Game/Scripts/FranksConveyor/ConveyorLevel.Checkpoints.cs
- Assets/Game/Scripts/Skeleton/SkeletonWorld.cs
- Assets/Game/Scripts/Skeleton/SkeletonPartView.cs
- Assets/Game/Scripts/Skeleton/SkeletonBody.cs
- Assets/Game/Editor/Tests/FranksConveyorTests.cs
- docs/game-design/conveyor-thread-return.md

## Validation Performed

Runtime sources compiled with the Unity 6000.5.10f1 C# compiler and installed assembly references. git diff --check passed. Unity scene, test runner, visual effect and two-client proof require an editor slot. Two distinct live projects occupy the slots; do not close another checkout's editor. The proof must exercise the real farm lobby prefab.

## Blockers and Open Questions

Check collision geometry around all four anchors, the bounds above water, access by a skull, timing for a remote owner, and the occupied-landing case. No confirmed reserved emergency area if every visited landing is blocked. Missing VFX/audio acceptance and visual evidence keep the PR in draft. Carried-skull release, required cargo return and full upper level coverage remain separate follow-up work.

## Immediate Next Steps

1. Once a slot is available, run FranksConveyorTests and the real-scene fall and repeat-fall proof. Test remote owner and simultaneous landings when a second slot is available.
2. Check that the skull can progress beyond the lower bypass in solo, and attach labeled visual evidence from the game to the draft PR before requesting review.
3. Extend authored coverage to the yard/coast and other hazards after the lower section is validated. Convert inline route bounds to clearly visible scene anchors when expanding coverage.
4. Herdr cleanup waits for verified integration into pushed main. Do not remove this worktree or the remote branch while the draft is open.

## Follow-up: editable scene authoring

The user approved editable scene objects as the common contract for future locations and asked to move the four existing supports and fall volume into FranksConveyor and update PR #54. The contract is recorded in [thread-return-authoring.md](../../docs/game-design/thread-return-authoring.md). Each support is a trigger box with child landing transforms; fall volumes are separate trigger boxes. The narrow runtime safety checks stay in place, including rejecting landings inside a fall volume.

The follow-up runtime and editor sources compiled. Unity 6000.5.10f1 serialized the fall box, four support boxes and their twelve landing markers into the real FranksConveyor scene; an editor physics query found at least one usable static floor on all four supports. The migration was a one-time editor action. Preserve unrelated importer changes in this checkout. The PR remains a draft for visual and co-op verification.

## Follow-up: arrival water and simultaneous landings

The reported repro was immediately after spawn: jump the arrival fence and descend into the sea. The shipped draft originally only marked the lower bunker, and also gated death on a previously visited support with a free landing. The scene now has a separately authored arrival water route and an arrival support inside the fence. Death fires when the body enters a fall box; selection then uses only supports from the same route, with its first support as fallback. Exact markers are tried before offsets of 0.45 m within the support. Same-tick landings reserve separation before physics catches up.

The real FranksConveyor solo lobby was verified in Play Mode: spawned the real host player, placed it directly in arrival water without visiting an anchor, observed AshDead and the active return, then a detached landed skull at (-3.50, -5.80, -101.05). The test scripted the water entry and used batch rendering; it did not verify the visible effect or two remote peers.
