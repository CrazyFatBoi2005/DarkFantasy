# Handoff: Конвеер Фрэнка — separate playable prototype

## Session Metadata

8 November 2026, Asia/Almaty. Checkout `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout`, branch `codex/franks-farm-blockout`. Main checkout untouched; no commit, push or merge.

## Handoff Chain

Continues from [concept presentation](2026-11-08-032112-franks-conveyor-concept.md). User now explicitly authorized implementation in a separate scene and autonomous work with all questions deferred to a Markdown file for morning.

## Current State Summary

Created `Assets/Game/Scenes/FranksConveyor.unity`, separate from FranksFarm. New cliff plateau farm, smaller furnished through-house, forest portal, lower cavern pier/pens, freight room, workers barn and safe castle ritual room. Native builder and runtime prototype are in new FranksConveyor folders. Full local flow implemented; NOT networked four-player acceptance, NOT an hour of finished content. Final EditMode tests 10/10 pass. Full Play Mode check passed all 23 checks at 04:08:54, including zero runtime exceptions. Carry position was lowered/moved right to keep the route visible; final rerun passed at 04:14:49.

## Important Context

Minimum user ask: schematic new location, working lifts, rewritten house/farm matching cliff concept, developed animal list with external canonical references, issues/questions recorded. Preserve old scene. Worktree Unity MCP unavailable; available HTTP Unity MCP points to MAIN checkout and must not be mutated for this work. Use native task editor request bridge. CUA also resolves main editor; do not click it for this task. Requests are processed by editor C# in task checkout, no raw scene YAML edits.

## Architecture Overview

- `ConveyorLevel`: local phase flow, chores, day/night, target carrying, key/door, mic/V noise, temporary chase, hub ritual.
- `ConveyorSorting`: array of 8 arrivals, first batch 0–4, night 5–7. Description, platform/dock, manifest validation, release. Reject keeps animal. Target must use service latch.
- `RuneFreightLift`: 26m travel, call both landings, both stationary gates plus cabin gates, passenger capture, temporary disabling/restoring controller/mover and both pose owners. Explicit CancelTrip snaps to nearest landing and restores passengers.
- `ConveyorInteraction` and separate `ConveyorPlayerInteraction` (must have matching file names): raycast F, hold for chores, station arrow controls in level.
- `BarnQuoits`: real Rigidbody token toss with cycling power, board and scoring.
- `FranksConveyorBuilder`: rebuilds only new scene, saves unique backup, dedicated art/material/mesh/font assets, native scene save, validation and camera shots. 710 ProBuilder meshes in latest build.
- `FranksConveyorReview`: EditMode request plus automated state-driven Play Mode walkthrough with captures. It teleports between stages and calls actions; does not prove novice comprehension or walk every route.

## Critical Files

- `Assets/Game/Editor/FranksConveyor/FranksConveyorBuilder.cs`
- `Assets/Game/Editor/FranksConveyor/FranksConveyorReview.cs`
- `Assets/Game/Editor/Tests/FranksConveyorTests.cs`
- `Assets/Game/Scripts/FranksConveyor/`
- `Assets/Game/Scenes/FranksConveyor.unity`
- `Assets/Game/Art/FranksConveyor/`
- `docs/game-design/Конвеер Фрэнка/Конвеер Фрэнка — утренний запуск.md`
- `docs/game-design/Конвеер Фрэнка/Конвеер Фрэнка — вопросы к утру.md`
- `docs/game-design/Конвеер Фрэнка/Конвеер Фрэнка — бестиарий.md`
- `output/franks-conveyor-build/`

## Work Completed

24×18 house, large yard with three sheep pens and vegetables/awning/cart, cliff rock forms, forest trail. 5.8m pier 26m below, five pens 11m apart with 8m depth (3m spacing), worker barn and booth. Existing Watcher/Readable renderer and sheep prefab reused. Target uses existing SheepV4HumanEyes material; ritual restores normal material. Farm tasks currently timed holds; four local sorting stations; night return, key at bedroom, mic opt-in M/V test, mandatory chase after exit, portal and jar. Physical barn token game. Bell is a generated temporary audio cue shared by both deliveries.

Besiary separates own confirmed lore, 12 D&D references from official sources, 10 original proposed creatures, future husbandry/teamplay and production risks. Morning questions document captures major systemic holes; guide explains exact controls and limitations. README/decisions updated with authorization, not implied removal of RPG or campaign reduction.

## Decisions Made

Single-player review can visit all stations. No pretend networking. F avoids colliding with existing E item controls. First batch 5, night 3, strict pen mapping are prototype fixtures. Rune cage temporarily suppresses creature dangers. Wrong manifest is recoverable. Falling returns to pier; capture returns to house back with key items. House still requires key on FRONT exit at night. Explicit early-noise and mandatory late wake implemented as provisional rule, question remains open.

## Validation

Latest EditMode: 10 passed, zero failed, output/editmode-results.xml and tests-report.txt. Nine floor probes pass, no missing scripts at build. Earlier complete flow passed all state transitions but failed diagnostics on elevator transport: WatcherUhpaLocomotion reenabled legacy pose after mover disabled. Fixed by disabling that pose owner first, then legacy, restoring both on landing. Play Mode passed all 23 checks at 04:08:54; carry adjustment rerun also passed at 04:14:49. Native scene images visually reviewed; camera warm-up issue corrected with repeated render plus delayed capture request. Final git diff --check passed. Handoff validator scored 98/100, no secrets.

## Potential Gotchas

1. Do NOT edit scripts during Play: reload lock delays imports; review code skips while compiling, complicating completion. End/restart only task editor if necessary. Main editor untouched.
2. Requesting build while external source has not refreshed may execute old assembly once and then compile. Confirm DLL timestamp/compile log; request again after reload, or restart task editor with executeMethod.
3. Never overwrite numbered mesh assets with CopySerialized across rebuilds: PB references became cross-wired. Use unique PB mesh assets; preserve backups. Current builder does so.
4. TextMesh text was mirrored and rendered through walls. Replaced with world TMP and dedicated static font `ConveyorLabels.asset`. Shared LiberationSans fallback was accidentally populated during first build, then restored exactly from HEAD after task editor closed. Current builder owns its own glyph atlas, does not mutate shared fonts.
5. ScreenCapture is delayed: no teleport in same frame as screenshot. Review phases now separated, completion phase 100 avoids collision with phase 11 arrival wait.
6. CancelTrip lifecycle test invokes explicit cancellation because ordinary edit-mode MonoBehaviours do not run play lifecycle on destruction.
7. Exterior screenshot is a review camera using pipeline default; play-* images are actual game view through project renderer.

## Pending Work

Final Play Mode passed after carry adjustment. Hub screenshot still faces a dark flat surface despite successful state transitions; investigate camera/geometry at hub arrival before claiming the hub visually reviewed. Core farm/lift/underground visuals were reviewed. Do not silently expand to four-player networking without a proper network integration/test pass. Next substantive work: player feedback on space, clear creature/pen rules, physical manifest, real cooperative chores, Frank character/AI, sound and narrative introduction.

## Immediate Next Steps

1. User morning review: open FranksConveyor in this worktree and follow the morning guide; collect spatial/role feedback.
2. Investigate hub arrival camera/geometry: play-hub.png shows a dark flat surface, so successful state assertions do not verify this view. Inspect actual camera world pose and geometry.
3. Integrate physical manifest and real cooperative husbandry, then add networking with four-player tests. Prioritize user answers over provisional rules.

## Blockers/Open Questions

No permission blocker. Product questions deferred as requested. No verified network session. Actual mic hardware not tested, only opt-in implementation and threshold rules. Full hour pacing, fairness of forced wake, D&D species adaptation and final art need user discussion/playtest.

## Assumptions Made

Current scene is a reviewable local slice. Reuse approved C palette through existing renderer; daytime light differs from previous night scene intentionally. No broad project settings or source scenes changed this turn. Procedural creatures, Frank, fish and ritual are temporary visuals.

## Environment State

Task editor launched with `-executeMethod DarkFantasy.EditorTools.FranksConveyorBuilder.Build`. Latest log `franks-conveyor-carry-review.log`; determine PID from exact task project path, never kill main. Requests in output/franks-conveyor-build: build.request, capture.request, tests.request, play.request. Play review exits automatically. Files in old output/franks-conveyor are previous concept presentation bundle, not latest implementation docs. Existing prior ReadableTone, SheepWanderAgent, PC_RPAsset changes belong to older scene work and remain preserved.
