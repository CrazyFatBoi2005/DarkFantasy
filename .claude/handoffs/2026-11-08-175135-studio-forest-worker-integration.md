# Handoff: Scene Studio — forest approach and worker dialogue

## Session Metadata
- Created: 2026-11-08 17:51:35; updated during final integration.
- Project: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout
- Branch: codex/franks-farm-blockout; no commit/push/merge performed.
- Duration: approximately one hour including audits and Unity checks.

## Handoff Chain
- Continues from [portal arrival](2026-11-08-170805-portal-arrival-pass.md).
- Does not supersede Wayfinding VFX context; candidate sign remains separate.

## Current State Summary
User requested two teams: continue forest/portal/approach; reuse dialogue system and add old worker. Registered worktrees and Event Focus/UI chats had no choice runtime; user authorized implementation if none found. Both are now integrated in FranksConveyor through native Unity operations. Forest has measured forward/reverse walking. Dialogue logic passes tests/smoke; final UI occlusion correction completed and actual keyboard interaction observed. Read integration-progress.md and packet for latest final verification.

## Codebase Understanding
## Architecture Overview
Scene is an earlier local farm prototype, not multiplayer-complete. Full FranksConveyorBuilder.Build resets the scene and omits later portal/sign passes: DO NOT invoke it. Scoped production tools each own a separate root. Root alone controls Unity. Main scene-studio references are canonical, farm skill copy can be older.
## Critical Files
- Assets/Game/Editor/FranksConveyor/ForestApproachPass.cs — scoped forest terrain/planting installation, backup, Undo, guards.
- Assets/Game/Editor/FranksConveyor/ForestRouteReview.cs — explicit physical route measurement in existing Play Mode.
- Assets/Game/Scripts/Dialogue/ — graph/session/view/NPC/interactor, local prototype.
- Assets/Game/Editor/Dialogue/WorkerDialogueSceneInstaller.cs — static class WorkerDialogueInstaller; filename differs after fixing importer issue.
- Assets/Game/Editor/Dialogue/WorkerDialogueIntegration.cs — placement using actual barn floor bounds.
- Assets/Game/Editor/Dialogue/WorkerDialogueSmoke.cs and WorkerDialoguePreview.cs — explicit Play verification/preview.
- Assets/Game/Scripts/EventFocus/PlayerActionLocks.cs — scoped main import plus includeInactive lookup fix in farm only.
- docs/scene-studio/franks-farm-continuation/packet.json — root-owned work manifest.
- docs/game-design/Конвеер Фрэнка/dialogue-runtime.md — runtime usage and limitations.
## Key Patterns Discovered
Actual Unity process51838 opens farm worktree. Both Unity MCP servers were unavailable; CUA verified exact window and native editor request bridges performed operations. AssetDatabase imports/Undo/native SaveScene used; no scene YAML edits. Editor log is franks-conveyor-environment-final.log; historical Wayfinding shader errors were fixed before this task, do not count old entries as new failures.

## Work Completed
## Tasks Finished
- Audits and real agent ownership, independent source and visual reviews.
- Forest1.1 applied, exact33-vertex boundary stitch and planting against actual MeshCollider fixed after independent review.
- Worker placed at(-23.9,-25.98,98) against actual shifted barn floor. Capsule is a placeholder.
- Dialogue graph22nodes/73choices, phase/personal runtime flags, offered choices, explicit exit, independent input lease.
- Input guards added to mover, ItemHands, farm interaction/level keyboard, manual ragdoll keys, stealth input. Gravity and automatic recovery remain active.
-16 EditMode cases passed.19 Play smoke assertions passed.678 Play floor samples reported0 issues.
-Physical controller walk from portal(0,-94) to house approach(0,-12):23.293s real, reverse23.946s, walking4.093m/s, no sprint/jump.
## Files Modified
New sources listed above; scoped gameplay input files. FranksConveyor scene saved with forest/worker roots; generated mesh/material assets and scene backups retained. Many pre-existing untracked/dirty files belong to previous work, including palette, project settings, sheep and design docs. Do not attribute or revert them. No main checkout gameplay mutations in this task.
## Decisions Made
- Separate input leases reuse EventFocus system, not another competing lock.
- Worker conversation is optional/local and never pauses world or reveals daughter/wife twist.
- World-rendered dialogue UI is an implementation candidate preserving pixel rendering; final typography/style unapproved.
- No paid generation, no new NPC species/biography invented.

## Pending Work
## Immediate Next Steps
1. Read latest integration-progress.md, packet, output/worker-dialogue preview and reports; verify actual Unity Play/dirty state before writing Assets.
2. Prototype UI now passed framing and root physical Down/Enter/Esc/F checks. Keep final typography, NPC art and all-node/layout validation separate from those checks.
3. Next environment iteration: readable cliff/drop, pavement/earth transition, stronger forest enclosure. No final-art approval claimed.
## Blockers/Open Questions
NPC appearance/name, final font/presentation, network authority/listeners and persistent personal flags remain undecided. No need to ask again for basic dialogue implementation: user explicitly authorized it after unsuccessful search.
## Deferred Items
Wagon, pursuit obstacles/collisions, audio/wind verification, network2–4 sessions, host/client dialogue tests. Existing giant portal quest text remains intrusive and unchanged. Existing farm runtime conveyor still old roles; latest accepted design is two information groups, not mandatory four-player stations.

## Context for Resuming Agent
## Important Context
Read main .agents/skills/scene-studio/SKILL.md and enriched references. Approved palette C/AshenNight unchanged. Portal public infrastructure, fully magical sign, darkerblue direction. Historical skill dry-run lessmagic/mechanical portal was synthetic and NOT canon. No full scene rebuild. No main/pig-artifact wholesale merge. Any new branch via Herdr.
## Assumptions Made
Current route timing uses automated real controller walking, not human wayfinding. Vegetation remains noncolliding visual candidate. Dialogue runtime local-only; presence of Netcode elsewhere does not certify network support.
## Potential Gotchas
Installer originally omitted from Unity compile response file despite source existing; renaming source+meta to WorkerDialogueSceneInstaller.cs with preserved GUID resolved. Do not silently regenerate GUID. Early test run0cases was NOT pass evidence; final XML16cases is. Two inactive-hierarchy regressions were fixed with includeInactive true; main copy has not received this farm fix. UI logic smoke passed while visual preview failed: always inspect actual Game screenshot.

## Verification
See output/scene-studio-review/editmode-results.xml, output/worker-dialogue/smoke-result.txt, output/forest-route/walk-report.txt, output/forest-approach/validate-report.txt. Five forest PNGs are real ScreenCapture from Play; no same-camera-before frame. Independent visual review files in packet artifacts identify limitations. Failed UI previews preserved; they are not accepted screenshots.

## Final verification update
Final v0.5 Play smoke repeated18:02:08:19 assertions passed. Intro and repeat4-choice panels fully visible in real Game captures; root physically selected second reply, closed withEsc and reopenedF. Foreground object still visually large outside panel; shader fixes panel occlusion only. No further source changes after successful final compile/Play. Status and lease closure recorded in packet.
