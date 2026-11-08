# Handoff: UHPA jump reference research and unverified landing correction

## Session Metadata
- Created: 2026-11-08 23:10 local
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-jump-v2
- Branch: feature/uhpa-jump-v2
- HEAD: a7f54ef5; started clean. No commits or pushes in this session.

## Current State Summary
The full reference-quality jump task is incomplete. Research and local video analysis were completed as far as access permits; a narrowly scoped landing-pose defect was corrected and seven regression cases added. Unity cannot start tests/rendering under the current sandbox. Git metadata resides outside writable roots, blocking commits. The patch is uncompiled and visually unverified; do not merge or label accepted without completing validation.

## Important Context
The user explicitly authorized edits/tests/commits on this existing branch and autonomous work without further questions. Temporary files belong only in the provided scratch folder. Do not change mantle/vault work or push. Preserve the established 0.12 s controller delay and showcase jump heights unless evidence and current task support a change. No film tool was copied into Assets; no scene/profile/generated assets were edited.

## Work Completed
- Checked actual state: clean feature/uhpa-jump-v2 at start, Unity version 6000.5.10f1, no CodeGraph directory, no available MCP Unity instances.
- Read the prior handoff with staleness check; it describes another branch and is historical context only.
- Inspected supplied local reference overview and newly extracted launch/landing sheets. Research agent inspected 20 fps sheets; main agent inspected 60 fps launch/landing sheets. Complete standing preparation is absent; running recovery is cut off.
- Added reference URLs, phase times, biomechanics and limitations to docs/uhpa/specs/jump.md. A verification agent checked the primary landing/CMJ source means.
- Corrected AirFoot's interpretation of grounded zero vertical velocity: during Land, extension is one, preventing restored apex tuck/split in touchdown anchors. No new constants or tuning.
- Added seven JumpGaitTests cases checking rig-relative touchdown anchors/ankles at 30/60/120 Hz and both drive signs. Not executed.
- git diff --check passed. Unity baseline and final EditMode attempts exited 1 before compilation. PlayMode hung during licensing/OS access and was interrupted via exec session stdin (exit 130).

## Decisions Made
Keep the change limited to a demonstrable phase-semantics defect. Broader propulsion/arms/ankle tuning cannot satisfy mandatory visual verification in this environment. Quantities in spec before/after table are formula evaluations, not observed motion or acceleration measurements.

## Critical Files
- Packages/com.uhpa.animation/Runtime/Gait/GaitJump.cs — Land-phase full extension correction.
- Packages/com.uhpa.animation/Tests/EditMode/JumpGaitTests.cs — touchdown regression coverage.
- docs/uhpa/specs/jump.md — research and exact remaining work.

## Immediate Next Steps
1. Restore a session with working Unity licensing/UPM IPC and access to this worktree's Git metadata; verify actual process/worktree state again.
2. Review patch and run EditMode before treating it as valid. Obtain complete standing/running footage; missing coverage is explicit in spec.
3. Adapt scratch film tool output to fresh scratch directories, add rear three-quarter view alongside side view, preserve yield return null after every Tick. Capture baseline/candidate at >=20 fps and inspect phase-aligned sheets.
4. Address prelaunch extension, continuous asymmetric arm drive, bounded plantarflexion/landing roll, absorption and recovery using sourced or derived profile settings. Extend measurable tests for those changes.
5. Remove film tool from Assets before full suites. Run all UHPA EditMode and PlayMode; only the two user-listed crawl/mannequin terrain failures are accepted. Restore generated settings/matrix, verify diff, commit without push.

## Blockers and Limitations
- Unity licensing IPC fails; UPM throws listen EPERM for its socket before compilation. No test XML or Watcher film exists.
- Shell network DNS unavailable; new official footage was located via web but not downloaded or viewed.
- Git index path is /Users/mike/Dark Fantasy/.git/worktrees/feature-uhpa-jump-v2, outside sandbox writable roots. Checkout failed with index.lock Operation not permitted. Requested generated files were verified unchanged with git diff --quiet.
- No measured before/after hips/foot acceleration or ankle/hip bounds; user-provided baseline figures were not reproduced.

## Environment State
Scratch: /private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/jump-v2/
Artifacts: research-new/reference-notes.md, four research-new PNG sheets, baseline-edit.log, baseline-play.log, final-edit.log. Original ZzJumpFilm.cs remains in scratch.
Jobs: baseline EditMode exec session 45871 exited 1; final EditMode 11746 exited 1; PlayMode 43518 interrupted and exited 130. No live task jobs remain; licensing helper lifetime could not be inspected (process-list sandbox restriction). Research and source-review agents completed. No relevant environment variables were changed.

## Related Resources
- Prior context: .claude/handoffs/2026-11-08-160603-uhpa-jump-mantle-backward-parallel.md
- Canonical findings and source URLs: docs/uhpa/specs/jump.md
