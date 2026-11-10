# Handoff: Franks Conveyor architecture revision

## Current State Summary

8 November 2026. User rejected first prototype on all visual/spatial/interaction grounds. Latest specific requirements: freight lift at FAR end, architectural house matching concept, airborne particles. Implemented another architecture pass; this has NOT been visually approved. Separate FranksConveyor scene in existing Herdr worktree only. No commit/push/merge.

## Handoff Chain

Continues from [prototype](2026-11-08-040724-franks-conveyor-prototype.md). That document covers mechanics and known limitations; this pass does not turn the prototype into a finished hour/network game.

## Important Context

Checkout: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout. Main checkout untouched. User wants reviewing geometry before more feature expansion. Reference is output/franks-conveyor/images/02.png: stone/timber farmhouse with intersecting gables, chimney, porch, lean-to; large farm on cliff with rune freight house far behind. Palette C/Ashen Night stays unchanged. Do not claim concept fidelity or visual approval merely because automated checks pass.

## Work Completed

- Main house roof now runs crosswise, with projecting west gable/window and entry dormer, shingle courses, chimney caps, stone plinth/quoins, window frames, heavy eaves beam/corbels, braced porch and woodshed.
- Freight complex moved +60m Z, cabin upper center (0,0,89.5), lower (0,-26,89.5). Both endpoint serialized world vectors moved along with geometry. Lower cavern, barn and conveyor roots moved together. Surface floor split around new shaft, former hole filled.
- Added far yard stone freight house, central paving, cliff parapet.
- Five local dust particle volumes, 180 particles maximum each, slow drift/fade; no global grading or exposure changes. URP particle material is dedicated to this scene.
- Updated validation points, review teleport positions and water recovery location. Updated morning instructions and decisions.
- New PlayPrototype menu/execute method from previous launch request opens scene for HUMAN play without automated movement.

## Critical Files

- Assets/Game/Editor/FranksConveyor/FranksConveyorBuilder.cs
- Assets/Game/Editor/FranksConveyor/FranksConveyorArchitecture.cs
- Assets/Game/Editor/FranksConveyor/FranksConveyorReview.cs
- Assets/Game/Scripts/FranksConveyor/ConveyorLevel.cs
- Assets/Game/Scenes/FranksConveyor.unity
- docs/game-design/Конвеер Фрэнка/Конвеер Фрэнка — утренний запуск.md
- output/franks-conveyor-build/

## Decisions Made

Lift far-end placement is user instruction. +60m is implementation choice and remains scale hypothesis. Roof composition follows existing supplied concept but dimensions/detail remain reviewable. Particles are neutral subtle dust, no unapproved magic accent colour. Only this scene is rebuilt through native Unity editor builder; original farm retained.

## Validation

Build: 1555 ProBuilder meshes, 11 floor probes, no missing scripts. 10/10 targeted EditMode tests pass at 13:10:32. Native exterior and yard images inspected. Full state-driven Play Mode repeat passed all 23 checks at 13:12:45, including lift down/up with passenger, both batches, escape and ritual, zero runtime exceptions. Actual play-arrival.png visually inspected: cross-gable composition and dust visible through project renderer. Editor automatically exited Play. Build has no C# compiler or shader errors. Unity AI assistant package produces unrelated remote-service errors outside gameplay; do not confuse those with scene diagnostics. git diff --check passed.

## Pending Work

User visual feedback on this iteration; still rough terrain and provisional interactive cubes/animals. Hub arrival dark-flat-view issue remains from predecessor. No network validation. Exact 4-player pacing and cooperative animal chores remain open.

## Immediate Next Steps

1. Collect user visual feedback on the current pass. Final play report and gameplay exterior capture have been checked.
2. Present actual images and concise scope to user. Leave editor in Edit Mode after automated check; do not start another unattended test while user is playing.
3. Follow visual feedback, not additional mechanics, for next iteration.

## Environment State

MCP stdio still reports zero editors; HTTP historically points at main, do not mutate it. Worktree editor was stopped/restarted with executeMethod Build to compile changes. Current log franks-conveyor-architecture.log. Request bridge under output/franks-conveyor-build; tests.request and play.request processed by native editor scripts. No scene YAML edits. Backups and unique mesh assets retained.

## Blockers/Open Questions

No permission blocker. Artistic approval is pending; particles may need density adjustment after actual gameplay review. Known limitations are in morning guide. Preserve unrelated previous shader, sheep and renderer asset changes.
