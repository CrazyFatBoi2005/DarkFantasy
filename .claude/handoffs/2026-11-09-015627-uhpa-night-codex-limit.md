# Handoff: UHPA night run (mantle fixes, jump and vault merged, Codex usage limit)

## Session Metadata
- Created: 2026-11-09 01:56:27
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/codex-uhpa-foundation
- Branch: feature/uhpa-foundation (HEAD 318e9ca8, deployed by fast-forward to feature/uhpa-healthy-lab; nothing pushed since 3539a5ba)
- Session duration: about 7 hours (evening of 2026-11-08 into the night)

### Recent Commits (for context)
  - 318e9ca8 merge: procedural speed vault and showcase station 12 (feature/uhpa-vault)
  - de91a5c5 feat(uhpa): add procedural speed vault and showcase station 12
  - 5082a53b merge: jump propulsion, flight and landing from references (feature/uhpa-jump-v2)
  - 0083d290 fix(uhpa): improve jump propulsion, flight and landing continuity
  - 2e2cd3f2 docs(uhpa): analyze standing and running jump references

## Handoff Chain

- **Continues from**: [2026-11-08-160603-uhpa-jump-mantle-backward-parallel.md](./2026-11-08-160603-uhpa-jump-mantle-backward-parallel.md)
  - Previous title: UHPA jump, mantle, backward walking, parallel subagent branches
- **Supersedes**: None

## Current State Summary

The lead (Claude) directed Codex `gpt-6-astra` xhigh subagents overnight on traversal quality. The target is the user's UE5 Game Animation Sample reference (`/Users/mike/Downloads/animation-samples-launch-header-01-3017858c41a0.mp4`).

Merged into foundation and deployed:
- mantle hip flexion limit (6c1be478);
- mantle knee-hinge leg-pop fix (a7f54ef5);
- jump round 1 (5082a53b);
- speed vault v1 with station 12 (318e9ca8).

Merged suites: UHPA EditMode 439/439; PlayMode 298/300, with only the two known failures.

Three follow-up Codex runs (mantle-v4, jump-v3, vault-v2) were cut off by the Codex usage limit, which resets **2026-11-13 18:30**. Their partial work is saved as unverified `wip(uhpa)` commits on their own branches; it has not been merged.

## Codebase Understanding

### Architecture Overview

- Mantle: `MantleCycle.cs` plus `UHPAMantleQuery.cs`. The knee bends about a hinge axis from the bind pose (`MantleCycle.KneeBend`, `UHPAMantleOutput.KneeHingeWeight`). Hip flexion is capped at 120° and the planner falls back to knee-first.
- Jump: `GaitJump.cs`, with phases sourced in `docs/uhpa/specs/jump.md`.
- Vault: `GaitVault.cs` plus `UHPAVaultQuery.cs` and `docs/uhpa/specs/vault.md`; showcase station 12, key `V`.

### Critical Files

| File | Purpose | Relevance |
|------|---------|-----------|
| Packages/com.uhpa.animation/Runtime/Gait/MantleCycle.cs | mantle cycle | user still rates it "ultra bad"; mantle-v4 WIP rewrites it |
| Packages/com.uhpa.animation/Runtime/Gait/GaitJump.cs | jump layer | round 2 WIP on feature/uhpa-jump-v3 |
| Packages/com.uhpa.animation/Runtime/Gait/GaitVault.cs | speed vault | round 2 WIP on feature/uhpa-vault-v2 |
| docs/uhpa/specs/climb.md (mantle-v4 branch) | climb design with sources | basis for the mantle rewrite |

### Key Patterns Discovered

- Codex for Unity work must run as `codex exec -m <model> -c model_reasoning_effort=<e> -s danger-full-access -C <worktree> -o <result> - < prompt`. The companion plugin's `task --write` forces the workspace-write sandbox, which blocks Unity licensing IPC, the linked worktree's git index and downloads.
- Prompt files: `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/prompts/` (`common.md` plus per-task files).
- Merges of parallel branches conflict only additively in `UHPAGaitSettings.cs` and `UHPAGaitProfile.cs`; keeping both sides is safe.

## Work Completed

### Tasks Finished

- [x] Mantle over-flexion fix merged (6c1be478).
- [x] Mantle leg pop / knee flip fix merged (a7f54ef5): knee movement per frame dropped from 0.56–0.69 L to ≤0.19 L.
- [x] Jump round 1 merged (5082a53b).
  - References: Epic GASP https://www.youtube.com/watch?v=mhVp_cC9MLc&t=790 and MoCap Online https://www.youtube.com/watch?v=CEP-UXbXjN4.
  - Running foot peak dropped from 92 g to 17 g; ankle max is 40°.
- [x] Speed vault v1 merged (318e9ca8): 18/18 crossings, 0 penetration.
- [x] Each merge reviewed by its contact sheets.

### Files Modified

| File | Changes | Rationale |
|------|---------|-----------|
| UHPAGaitSettings.cs / UHPAGaitProfile.cs | additive conflict resolved (jump + vault fields) | merge of jump-v2 and vault |

### Decisions Made

| Decision | Options Considered | Rationale |
|----------|-------------------|-----------|
| All subagents on Codex models, effort by difficulty; lead only directs and reviews | Opus subagents | user: Opus at xhigh is too expensive |
| Subagents must find motion references and ready mechanics online and build to them | inventing | user request 2026-11-08 |
| Merge vault v1 despite its look | hold it back | functional and test-clean; round 2 queued for the silhouette |
| Do not switch to Opus when Codex hit its limit | Opus | user's cost decision; waiting for the user |

## Pending Work

### Immediate Next Steps

1. Ask the user how to continue before the Codex limit resets on 2026-11-13 18:30: buy Codex credits, wait, or allow cheaper Claude subagents.
2. When work resumes, continue each WIP branch by pointing a Codex run at its `wip(uhpa)` commit, using the prompts in the scratch `prompts/` folder:
   - `feature/uhpa-mantle-v4` d9cdebea-amended: new `MantleContacts`, `MantleClearance`, `MantleWallContact`, `MantleFootClearance` and `MantleHandClearance`, collision tests, and `climb.md`;
   - `feature/uhpa-jump-v3` 65896d06: running split flight, drop landings, references in commit 1410f5b0;
   - `feature/uhpa-vault-v2` e48bb1fa: less roll, no double-arm raise, reference-measured values.
3. Review each by its contact sheets against the reference, merge, run the suites and deploy.

### Blockers/Open Questions

- [ ] Codex usage limit until 2026-11-13 18:30.
- [ ] Mantle all-knee-first trade-off: the user expected "foot onto the step first"; not yet answered.
- [ ] Known failures: zombie crawl knee; mannequin station 5 hips peak 38.5 g against a 35 g limit.

### Deferred Items

- Phase B remainder: step-to above 0.45 L, obstacles, uneven ground, walls §6a, `UHPATerrainFeedback`.
- Phase C on Watcher.
- The mantle lead leg is always the left.
- Mannequin skips on station 8.
- Clean up merged Herdr worktrees: mantle, mantle-v2, mantle-v3, mantle-pop, jump-v2, vault, backward-walk, crawl-terrain, sideways-stairs, crawl-stairs.

## Context for Resuming Agent

### Important Context

- Reply to the user in Russian only and explain jargon in parentheses.
- No videos to the user; verify by frames yourself before telling them it's ready.
- Never push without the user asking.
- WIP commits are unverified: do not merge them before filming and testing.

### Assumptions Made

- The WIP branches compile; this was not verified after the cut-off.

### Potential Gotchas

- The film tools (`Zz*Film.cs`) must not be committed. Generated test scenes under `Assets/UHPAPlayground/Tests/Generated/` must not be committed either; they slipped into the mantle WIP and were removed.

## Environment State

### Tools/Services Used

- Unity 6000.5.10f1 batchmode; Codex CLI 0.166.0; Herdr worktrees.

### Active Processes

- None (MCP for Unity server and Herdr server may still run from the session).

### Environment Variables

- None required.

## Related Resources

- Reference sheets: `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/ref/`.
- Memory: `subagents-codex-astra.md`, `research-best-approach-first.md`.
