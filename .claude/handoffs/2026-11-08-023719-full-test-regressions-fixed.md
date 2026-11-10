# Handoff: full-test regressions fixed

Continues from: [artifact integration](2026-11-08-020956-artifact-system-main-integrated.md).

## Current State Summary
User asked to fix all11 baseline failures with subagents, preserve current work, and rerun the full tests. All11 fixed. Fourteen reviewed files transferred to main; full EditMode963=961passed0failed2previously skipped. Main compilation finished without errors. Final PlayMode on matching corrected runtime passed247/247, exit0; first baseline PlayMode also passed247/247. Task complete.

## Important Context
Main /Users/1nternetdirector/Unity/DarkFantasy is intentionally dirty, with existing accepted gameplay integrations. No commit/push. All work used Herdr: codex/full-test-regressions (aggregate), codex/fix-recovery-tests, codex/fix-grip-spring-tests. Workers copied actual main Assets/Packages/ProjectSettings, not stale HEAD. Only explicit14 C# files transferred; all7030 other baseline files unchanged at integration and independent audit. Main editor remained on ReadablePixelLab, no scene switch/play test in user editor.

## Decisions Made
Preserve approved Gloom Sprout default model, authored GripProfiles, palm/fingers-down intent, strict recovery angle and real obstacle rejection. No tolerances weakened, no new Ignore attributes. Two existing slope tests remain intentionally skipped. Fix stale test contracts and genuine implementation defects separately; no visual/model/physics retuning to satisfy outdated assumptions.

## Work Completed
Runtime recovery bug fixed in SpringChain/ProceduralRig: sampling idle settles latest queued stance after poseShifts and suppression reset, immediately before Tick. Ordinary dynamic reset unchanged. Direct error26.68 degrees and queued-target49.887 degrees reproduced before fix; final23-case target suite passes. LabHealthySceneSetup now rejects any loaded dirty scene before batch open/create; OpenWithoutSavePrompt shares path and enables safe GUI tests. Active/inactive dirty cases covered.
Lantern tests assert authored profile pose plus3 legacy cases. Meshy integration tests validate accepted Gloom mesh/material/bone mapping. Gloom arm hang uses shoulder-to-wrist with same-.85 cutoff, separate downward fingers and prior palm/recovery assertions; valid spring axis fixture preserves accumulation test. Stone fixtures isolate real actors/platform, re-aim at exposed head after recovery and explicitly test wall rejection. No runtime StoneCannon change.
Additional full-run instability fixed in EventFocus and Noise/Equipment tests: explicit RecompileScripts(false) edit-mode barrier handles queued PlayerSettings compile before Play; irrelevant VoiceRuntime disabled before synthetic networking; empty offline scenes and guaranteed cleanup. No log suppression.

## Architecture Overview
No new gameplay subsystem. SpringChain.ResetMotion optional settlePoseShift defaults false; only recovery sampler uses true at correct ordering point. Healthy editor menu retains interactive save/cancel prompt; automated entry scans all loaded dirty scenes. Changes otherwise belong to regression fixtures.

## Files Modified
Exact14 paths and before/after SHA256: output/full-test-fixes/changed-files.json. Two runtime files, one editor tool and11 test files. Related runtime guide/testing report and this handoff receive only status documentation. Existing scene/prefab/material/meta/settings content is preserved.

## Validation Performed
Baseline full EditMode956=943passed11failed2skipped. Final full EditMode963=961passed0failed2skipped, exit0, final-editmode.xml. Seven added cases. Targeted38 grip/spring tests passed before extra fingers-direction assertion; final full includes it. Recovery final23/23 includes queued-target red→green regression. Noise/Equipment isolation6/6. First full PlayMode247/247; final matching-runtime PlayMode247/247passed0failed0skipped, exit0,425.15seconds. Runtime290 hashes matched aggregate before and after the run. Main refresh/compilation ready with zero console errors. Independent transfer audit confirmed14 exact files,7030 untouched originals, diff--check clean and no temporary debug probes.

## Critical Files
- output/full-test-fixes/main-baseline.json —7044 original hashes.
- output/full-test-fixes/main-dirty-backup.tar.gz —original modified/untracked source backup.
- output/full-test-fixes/changed-files.json —14 authorized source changes.
- output/full-test-fixes/preservation-check.json —integrity verification.
- docs/testing/full-suite-2026-11-08.md —canonical completion report.
- output/full-test-fixes/final-editmode.xml and final-playmode.xml —both full final suites.
- output/full-test-fixes/recovery/REPORT.md —runtime cause and target evidence.
- output/full-test-fixes/grip-spring/REPORT.md —accepted-contract and isolation evidence.

## Potential Gotchas
Do not edit source during Unity tests. Recompile can also be queued by PlayerSettings changes even without source edits; earlier assumption that all interrupted Play transitions meant user edits was false. Explicit framework RecompileScripts boundary is reload-safe; a plain wait loop is not equivalent. Scene tests must isolate automatic voice/network session services. Do not copy generated test scenes/assets/settings back to main. Normal reset semantics must stay dynamic; recovery sampling alone settles stance.

## Blockers and Open Questions
No remaining failure in final EditMode. Two ignored slope tests are existing separate work. Both final full test runs completed; no outstanding verification for this task. Existing artifact farm balance/art/cross-body integration questions remain unchanged and outside this task.

## Immediate Next Steps
1. Use docs/testing/full-suite-2026-11-08.md and output/full-test-fixes for exact results/reproduction.
2. The two skipped slope tests remain a separate known task; do not infer approval to change slope gameplay from this fix.
3. Commit/push only on request. Existing feature, worker and validation worktrees remain for traceability.

## Active Processes
All task-owned Unity batches exited0. User main and other user editors untouched; main remains on ReadablePixelLab. Worker sources are frozen; runtime290-file hashes matched aggregate before and after the final run.

## Assumptions Made
Full validation includes both EditMode and PlayMode. The11 failures requested do not authorize reviving the2 separately parked slope tests or altering accepted artwork/poses. Transfer to main is authorized by the current request and preceding integration instruction.
