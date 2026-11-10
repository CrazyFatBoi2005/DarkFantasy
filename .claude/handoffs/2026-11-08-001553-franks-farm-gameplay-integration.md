# Handoff: FranksFarm revision 3 — gameplay assets and scene fixes

## Session Metadata

Date: 2026-11-08, Asia/Almaty. Herdr checkout: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout. Branch: codex/franks-farm-blockout. No commit/push/merge.

## Handoff Chain

Continues from 2026-11-07-235802-franks-farm-architecture-v2.md. Revision 3 supersedes its placeholder sheep/player and ground status.

## Current State Summary

User requested seven changes: scripted sheep prefab reuse, fix ground/floor overlap, front steps, floating furniture fixes, more unwelcoming dark-fantasy exterior, fuller surroundings, actual player and render. Native incremental upgrade addresses these while preserving the scene and backup. Full quest/Frank systems remain out of this pass.

## Important Context

All writes belong in the existing Herdr worktree. Main checkout and its ReadablePixelLab editor must remain untouched. Task editor PID 96112; use current processes to verify if resumed. Unity MCP reports no instances, so editor C# request-file polling is used. Native Unity scene/prefab saves only, no YAML authoring. Do not run old rebuild on the current scene without preserving manual edits.

## Architecture Overview

FranksFarmArchitecture partial class: original v2 generator and v3 incremental upgrade. New reusable sheep prefab exported from SheepWalkaroundLab's existing wandering actor. New Watcher player prefab exported from active Player in ReadablePixelLab with internal references preserved and external lab references cleared. Dedicated SheepFlockHabitat supplies world-center and rectangular bounds, while SheepWanderAgent retains lab coordinator support.

## Critical Files

- Assets/Game/Editor/FranksFarm/FranksFarmUpgrade.cs — native incremental upgrade, validation and capture.
- Assets/Game/Editor/FranksFarm/FranksFarmPlayReview.cs — explicit file-triggered Play Mode and EditMode verification.
- Assets/Game/Scripts/SheepFlockHabitat.cs — farm flock adapter.
- Assets/Game/Scripts/Tests/SheepWanderAgent.cs — backwards-compatible habitat support.
- Assets/Game/Editor/Tests/FranksFarmIntegrationTests.cs — saved prefab/player integration and pen bounds.
- docs/levels/franks-farm-blockout.md — full current architecture record.

## Work Completed

Thirty scripted sheep replace fifty placeholders. Actual Watcher and 224-line rendering included. House raised .54 m with steps at front/back; terrain cut around foundations, duplicate courtyard ground removed. Props fixed. Exterior receives damp stone, barred shutters, bone wards and denser working-farm/forest dressing. Prior scene backed up natively.

## Files Modified

New prefabs/scripts/assets/scene/handoffs are untracked in this task branch. Only preexisting runtime script changed is SheepWanderAgent. Unity may reorder ProjectSettings scripting symbols; inspect and restore that unrelated automatic change. Source scenes and shared art unchanged.

## Decisions Made

Reuse source components rather than remake actors. Scene-owned flock bounds avoid origin assumptions and lab render/hotkey side effects. Thirty sheep fit spacing better than the old fifty blocks. Existing player retains disabled legacy FirstPersonController exactly as source; active mover is PlayerZombieMover. New exterior props do not block route.

## Validation

Native player-sized capsule: front steps, stairs, gallery to key, return and rear exit pass. Play review: 30/30 sheep moved >2cm, Readable renderer true, world target 398x224, zero runtime errors. Actual Game View screenshots saved. EditMode 7/8 passed: both new farm tests, four movement tests and saved Watcher test pass. Existing ReadableRendererTests.UnknownSurfaceHidesOriginalColourAndRespectsOcclusion fails dark RGB sum (5 vs <=3), including a rerun in an empty isolated scene. Renderer code/assets were not changed; do not claim all tests passed or attribute failure to moonlight. Rendering test issue remains outside this scene pass.

## Immediate Next Steps

1. Read output/franks-farm-v3/tests-report.txt and play-report.txt for latest verification before claims.
2. Review current scene with user; no further feature work should be inferred from acknowledgement alone.
3. Integrate quest/noise/Frank features from their separate briefs later.

## Assumptions Made

ReadablePixelLab active Player and SheepWalkaroundLab wandering sheep are the user's intended existing assets, supported by project docs and native scene inspection. Tests confirm their saved references. No network gameplay has been added.

## Potential Gotchas

Original Build regenerates revision 2, not 3; UpgradeFarm applies once afterward. It refuses duplicate marker root. FinishV3 is idempotent. Broken table originally lost FBX rest rotation; do not overwrite orientation with yaw alone. Terrain overlap occurred both under house and yard. Pixel renderer requires Play Mode for presentation canvas; native edit captures alone do not show final pixels.

## Environment State

Task Unity remains open on FranksFarm. File requests in output/franks-farm-v3: finish.request, tests.request, play.request. Do not enqueue simultaneously; allow compilation and completion before next request. Play review enters/exits play automatically. No special credentials/env vars needed. Main Unity command line may contain secrets; never dump process args.

## Related Resources

Latest images: output/franks-farm-v3/play-facade.png, play-kitchen.png, play-sheep.png. Native build log is franks-v2-review.log (historic name). Full scene/route validation uses FinishV3 after loading FranksFarm.
