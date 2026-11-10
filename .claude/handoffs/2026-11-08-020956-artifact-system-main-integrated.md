# Handoff: Artifact system integrated into main

Continues from the [implementation handoff](/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-artifact-system-plan/.claude/handoffs/2026-11-08-013247-artifact-system-implemented.md).

## Current State Summary
User requested fixing the camera test, full recheck with subagents, and transfer into main while preserving current work. Completed implementation fixes, full baseline comparison, integration, main compilation/tests and repeated standalone host/client check. Main remains dirty as before, with the new feature added; no commit/push/branch merge.

## Important Context
Main: /Users/1nternetdirector/Unity/DarkFantasy, procedural-locomotion. Integration source: Herdr codex/artifact-system-plan. Dedicated baseline checkout: codex/artifact-main-baseline-check. Other artifact/cross-body chat worktree was not touched. User scenes/settings and all pre-existing changes must remain intact. Do not wholesale copy old worktree docs over main: farm/noise/grip/skeleton sections were merged carefully.

## Decisions Made
Previously accepted artifact behavior retained: LMB primary, separate configurable self-use (F only in lab), inherited profiles with independent self effects/cost, shared or split charges/cooldowns, unlimited/recharge/reuse variants. Invalid required target refuses without cost; committed use pays. Self-use applies directly to actor even when ordinary delivery uses a projectile. Optional-target projectile can apply a point effect on an ordinary surface. Skull/arms detach, legs stay. Prototype values are not farm balance.

## Work Completed
Focus failure was wall-time waiting before actual camera frames; test now advances actual capped gameplay time and waits for LateUpdate. Runtime camera code unchanged, strict angle/braking/carry/resume assertions retained. A forced source recompile during an early full run caused a separate invalid null-player result; final run froze source and passed all33 focus tests. Independent artifact review found/fixed self projectile and optional-null impact defects, with3 regressions. Transferred137 selected paths including2 previously omitted root metas, four shared runtime files and focus test. Four docs merged without deleting main knowledge. UHPA bone mapping integration retained.

## Architecture Overview
ArtifactDefinition + per-instance core/activation state + authoritative NetworkArtifact/NetworkArtifactCarry. Target resolver, execution builder, network projectile/effect jobs, SkeletonWorld command and impulse/noise effects. Lab builder produces10 presets and dedicated network prefab catalog. See canonical runtime guide for actual components and limits.

## Validation Performed
Baseline exact main snapshot6607 files:915 tests=902passed11failed2skipped. Main-equivalent feature:956=943passed11failed2skipped. Failed test name sets match exactly, so no new test failures; all41 added tests pass. Focus33/33. Main editor selected logic/delivery/focus tests72/72, persisted XML (MCP job tracker lost tracking across reload and reported timeout; actual Unity XML passed). Main compile/NGO ILPP succeeded. Standalone rebuilt and2 separate game processes exited0 with ARTIFACT_HOST_PASS/ARTIFACT_CLIENT_PASS. Full suite includes true transport host/client/late join. Handoff and diff checks performed separately.

## Critical Files
- docs/game-design/artifact-system-runtime.md — canonical setup, behavior, verification, limits.
- output/artifact-main-integration/REPORT.md — full test results and exact pre-existing failures.
- output/artifact-main-integration/main-before.tar.gz —191 existing dirty/untracked files backed up before transfer.
- output/artifact-main-integration/source-snapshot.json —6607 baseline hashes.
- output/artifact-main-integration/integrated-files.json — explicit transfer file hashes.
- output/artifact-main-integration/preservation-check.json — final integrity verification.
- Assets/Game/Scenes/Tests/ArtifactLab.unity — main laboratory; build menu Dark Fantasy/Artifacts/Build Lab.

## Potential Gotchas
Unity test runner saved3 flickering-light intensity values in active ReadablePixelLab and NGO auto-added3 prefabs to DefaultNetworkPrefabs. Only those2 autosaved files were restored from exact original backup; prior user changes preserved. Active scene not switched for tests. Lab uses dedicated catalog. Historical failed full-recheck log is superseded by full-main-equivalent comparison. Do not interpret a failed MCP job-tracker initialization as failed tests when completed XML is available.

## Blockers and Open Questions
No blocker to using artifacts in main. Repository baseline retains11 unrelated failing tests (light-source grips3, Meshy2, RecoveryLiveIdle, StoneCannon, StoneScenePhysics, GloomSprout2, HealthySceneSafety) and2 deliberately skipped slope tests. No unrelated gameplay changes made to force them green. Farm model/balance, final art/audio, Frank/sheep rules, persistent world saves and cross-body control integration remain outside this change.

## Immediate Next Steps
1. Open ArtifactLab in main for user playtesting; LMB primary, F self, T trusted event and Y recharge on host/offline.
2. If user accepts implemented feature, follow project automatic feature review instructions in context; this turn already independently reviewed/rechecked it and fixed findings.
3. If addressing the11 baseline failures, start from REPORT and matching pre-feature evidence instead of treating them as artifact regressions.
4. Commit/push only if requested. Keep worktrees for traceability until integration is committed/merged/pushed according to project policy.

## Active Processes
Temporary Unity batch editors and standalone test processes finished. User editor remains on main ReadablePixelLab; other users' editors untouched. /tmp/ArtifactLab.app is the rechecked standalone build.

## Assumptions Made
Integration meant adding implementation and lab to the existing main working copy without changing current scene content or committing. Full coverage meant rerunning full available EditMode suite and relevant actual multiplayer scenarios, not asserting absence of untested bugs or fixing unrelated locomotion/design systems.
