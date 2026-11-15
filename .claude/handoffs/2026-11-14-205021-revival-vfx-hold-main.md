# Handoff: Revival VFX and shared hold indicator on main

## Current State Summary
User explicitly confirmed direct work on main and approved solid ready / dim dashed unavailable rings on 14 November 2026. Implementation is in the existing main checkout C:/Users/zakor/.codex/worktrees/e767/Dark fantasy. No commit or push. Task remains doing until native validation and game recordings succeed.

## Important Context
Original chat workspace is another branch with many unrelated dirty files. Do not switch, reset or edit that checkout. Main was originally sparse (team board); expanded it to access game sources. Preserved the two existing changed task cards, player-map-polish and revival-vfx-and-hold-ui. Herdr is not installed. Current local main and origin/main were verified against GitHub at 76fe9c48757d124cfb735963e848d84664e03c7b. Main has its own first Library import in progress; another editor is open on the original workspace and another task may be using other Unity instances. Do not close them or mutate their scenes.

## Work Completed
- Shared IHoldActionSource / HoldActionState / HoldActionPresentation plus a single procedural uGUI ring per player, registered at runtime; no prefab or scene YAML edits.
- Revival source previews a carried foreign dead skull before pressing, checks placement with existing rules, reads replicated action progress, and detects confirmed skull installation. CanStartRevive uses replicated part views, not the authority-only state table, for client readiness.
- Existing Feed/Pump/Brush 2.5-second F actions use the same HUD. Instant actions do not advertise holds. Release and focus loss reset progress; completion is latched until release. Active action wins over an idle preview.
- Revival threads reveal smoothly and tighten; late cancellation blends skull back to live grip while reusing ash 08. Five seconds, health donation on success, camera freedom and palette remain existing rules.
- Added HoldActionTests and a native lab/farm review runner; runner includes actual helper/side captures, second F action, free look and arm-height checks; it compiles but has not run.
- Canonical documentation and task updated with actual incomplete validation status.

## Decisions Made
User's main instruction overrides the task card's older separate-branch sentence. Ready is solid; unavailable is dim dashed. HUD never invents action progress. Preserve existing revival implementation and improve specific discontinuities. No farm networking, new ability design, audio import, automatic commit or publication.

## Critical Files
- docs/team/tasks/nxvermind/revival-vfx-and-hold-ui.md
- docs/game-design/hold-action-ui.md
- Assets/Game/Scripts/UI/HoldActionState.cs
- Assets/Game/Scripts/UI/HoldActionIndicator.cs
- Assets/Game/Scripts/UI/HoldActionRingGraphic.cs
- Assets/Game/Scripts/Skeleton/SkeletonReviveHoldSource.cs
- Assets/Game/Scripts/Skeleton/SkeletonWorld.Revive.cs
- Assets/Game/Scripts/Skeleton/SkeletonPartView.cs
- Assets/Game/Scripts/Skeleton/SkeletonReviveVisual.cs
- Assets/Game/Scripts/FranksConveyor/ConveyorPlayerInteraction.cs
- Assets/Game/Editor/Tests/HoldActionTests.cs
- Assets/Game/Editor/RevivalTaskReview.cs
- output/revival-vfx/game-runtime-compile.log
- output/revival-vfx/editor-compile.log
- output/revival-vfx/unity-editmode.log

## Validation Performed
Preliminary compilation of current main game runtime with installed Unity Roslyn and reference DLLs from the original checkout passed, compiler exit 0 (existing warnings). Targeted HoldActionTests and initial RevivalTaskReview also compiled, exit 0. This does not prove native tests, scene import or visual quality. The final readiness fix, overlay lifecycle/crosshair adjustments and review-runner additions were recompiled successfully. 12/12 HoldActionTests also passed under managed .NET outside Unity (managed-tests.json); no native test result is available. Native Unity main launched with valid Personal license, PID 16264, -runTests filtering HoldActionTests, SkeletonAssemblyTests, FarmPartyCheckpointTests and FranksConveyorTests. First Library/domain initialization is very slow; log reached initial asset refresh, no test XML yet. LFS game resources were fetched; a scoped Assets/Packages checkout is running or just completed. Check actual files (Watcher.fbx should be 182268 bytes, not a 131-byte pointer).

## Blockers and Open Questions
No product decision is pending. Native checks, lab/farm recording and actual visual review are outstanding. Main's first import and asset restore have consumed substantial time. Do not call the feature finished or mark task done from offline compilation alone. User approved the plan, not a finished feature; feature-review-and-fix acceptance trigger has not fired.

## Immediate Next Steps
1. Check output/revival-vfx/unity-editmode.log and editmode-tests.xml; monitor PID 16264 and UPM Logs/upm.log. Finish LFS checkout for game assets if needed.
2. Finish and compile RevivalTaskReview, using native APIs only for temporary test objects. Source staging under C:/Users/zakor/.codex/visualizations/2026/11/14/01a1daa5-c77c-7d13-a050-354527b5b656/revival-stage is not the canonical implementation; inspect main before copying so later fixes are not overwritten.
3. After native tests pass and the test editor exits, launch main with -executeMethod DarkFantasy.EditorTools.RevivalTaskReview.RunLab, then RunFarm, separate logs. Do not start another editor on the same project. Existing RevivePoseProbe.Run separately checks free look and articulated pose but exits editor and has historical /tmp image paths; adapt paths before using it on Windows.
4. Check actual screenshots and create short first-person and side videos from frames using a local encoder. Verify preview, blocked placement, tap, cancel, ash, restart, health transfer, smooth docking/lowering, another long action, instant interaction and target loss.
5. Update docs/task/handoff with actual results, validate this document, and report remaining limits. No commit or push without explicit request.

## Latest verification and environment state
Updated after the earlier steps above: all game LFS resources and all 73 package-cache directories were restored; no Packages or ProjectSettings changes were found. Multiple own batch editors were stopped only after failing to advance past initialization. Latest clean batch PID 25328 was stopped, so the review driver ended without XML and did not launch lab/farm. No automatic watcher remains. Last interactive launch on this exact main checkout is PID 4936, log output/revival-vfx/unity-interactive.log; inspect whether it finally initialized before restarting anything. Do not close other Unity instances. UI recovery is exhausted for now: Sky list_windows timed out twice, then again after reset; first-party cua.getState also reported native list_apps timeout and no available apps. No UI input was sent, no scene was saved, no Native EditMode/Play Mode or game recording succeeded. New script meta files were not observed yet; let Unity generate them before any eventual commit.

The task remains doing. Native validation and visual acceptance are concrete remaining work, not an approval gate for the implemented code. No need to ask the user again about main, the ring design or routine in-scope fixes. Saved source code is canonical in main, not in the earlier visualization staging folder. A new unrelated task-card edit (necromancer-hints-art.md) appeared during work; preserve it along with player-map-polish.md.

Immediate next action is to inspect interactive Unity main startup. If it remains blocked, diagnose that environment without representing the feature as verified. Once available, run HoldActionTests, SkeletonAssemblyTests, FarmPartyCheckpointTests and FranksConveyorTests in native EditMode, then lab/farm Play checks and inspect the actual images. The downloaded checksum-verified imageio-ffmpeg 0.6.0 encoder is under output/revival-vfx/tools for later MP4 export; it is not a Unity dependency. After a finished feature is accepted by the user, apply the project's feature-review-and-fix workflow.
