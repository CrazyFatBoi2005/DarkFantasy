# Handoff: artifact gameplay verified

## Current State Summary
Completed user request to verify artifacts in game with subagents and fix confirmed issues. Five verified files integrated into dirty main; previous changes preserved. Main Unity compiled and returned idle without console errors. Final full graphical EditMode983/983 passed, no skips; six standalone host/client scenarios all passed, all12processes exit0. No commit/push performed.

## Important Context
Main is /Users/1nternetdirector/Unity/DarkFantasy on procedural-locomotion. Worktrees codex/artifact-gameplay-check and codex/artifact-gameplay-regression were created through Herdr from snapshots including existing dirty work. Do not revert prior artifact, slope, recovery or other work. Changes were copied by explicit5-file hash manifest, no scenes/settings/assets transferred. Main stayed on ReadablePixelLab.

## Handoff Chain
Continues from [slope verification](2026-11-08-034214-slope-tests-restored.md) and [artifact integration](2026-11-08-020956-artifact-system-main-integrated.md). This handoff supersedes earlier artifact gameplay coverage and EditMode counts, not prior design decisions.

## Architecture Overview
NetworkArtifact LiveExecution reuses actor/mode/aim across preparation/channel ticks. Rejected concurrent requests must not overwrite that context or insert new event receipts. Guards now reject Active/busy before mutation. ArtifactInput processes in LateUpdate170 after head camera150 and before ItemHands175 so same-frame aim follows rendered view.

## Critical Files
- `Assets/Game/Scripts/Artifacts/Network/NetworkArtifact.cs` — context guards.
- `Assets/Game/Scripts/Artifacts/ArtifactInput.cs` — input scheduling.
- `Assets/Game/Scripts/Artifacts/ArtifactNetworkProbe.cs` — six opt-in standalone scenarios.
- `Assets/Game/Editor/Tests/ArtifactActivationTests.cs` — four behavioral regressions.
- `Assets/Game/Editor/Tests/ArtifactInputTests.cs` — two actual-frame input regressions.
- `docs/testing/artifact-gameplay-2026-11-08.md` — canonical report and reproduction commands.

## Work Completed
Reproduced4activation regressions and90degree same-frame aim error before fixes. Independent audit reviewed guards and acceptance assertions. Standalone confirms self/ally/enemy disassembly, shared/split resources/cooldowns, self inheritance/overrides, refusal without spending, cooldown expiry, exhaustion and infinity. Real input covers LMB/F/release/Epriority/action locks. Full graphical EditMode983/983 and main compilation clean.

## Files Modified
The five source files listed above, artifact runtime guide, new testing report and this handoff. Prior source snapshot7047files; before docs update7042unchanged, only5expected changes. Evidence and backup retained under output/artifact-gameplay-check. No generated lab assets copied from builder.

## Decisions Made
Preserved accepted design and numeric tuning. Fixed runtime context mutation and frame scheduling only. Probe configuration occurs before networking starts so fingerprint checks still apply. Authoritative effect positions are checked at emission; client prediction is not treated as exact server position. Probe presses respect existing25ms network rate gate.

## Immediate Next Steps
Task complete. For future changes use the current report and preserve dirty main. Run full EditMode graphically for native input tests; rebuild standalone before claiming new gameplay results. Commit/push only on user request.

## Blockers/Open Questions
None for this request. No assertion of exhaustive gameplay or visual playtesting beyond listed scenarios. Final full PlayMode was not rerun this turn; prior247/247 slope result is historical, while current standalone gameplay matrix is fresh.

## Assumptions Made
Ally/enemy relations remain configured by ArtifactTarget teams. F is only the lab self binding; production per-character binding defaults are unchanged. Sample values remain lab configuration, not accepted game balance.

## Potential Gotchas
Native cursor capture is unavailable in macOS batch. Full new EditMode must use graphical Unity -runTests without -batchmode, and without -quit; no Ignore/Explicit or production cursor bypass was added. Targeted batch failures are environmental diagnostics and retained as history. Avoid editing sources during Unity test/build runs. Use no raw whole Editor logs or process args because licensing credentials may be present.

## Environment State
Unity6000.5.10f1. Main instance DarkFantasy@c4cfbd70b011593e remains open on ReadablePixelLab. All task-owned standalone/test editors finished. Fresh /tmp/ArtifactLab.app contains final runtime. Port7797 used sequentially; no extra environment variables required.

## Related Resources
- `output/artifact-gameplay-check/full-editmode.xml`
- `output/artifact-gameplay-check/standalone-results.json`
- `output/artifact-gameplay-check/changed-files.json`
- `output/artifact-gameplay-check/preservation-check.json`
- `output/artifact-gameplay-check/main-dirty-backup.tar.gz`
