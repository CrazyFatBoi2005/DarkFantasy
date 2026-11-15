# Handoff: UHPA vault v3 — final implementation

## Current State Summary
Implemented the user-requested low hands-free hurdle, preserved full-speed middle vault, and height-based high-wall approach braking/recovery. Assigned checkout/branch `feature/uhpa-vault-v3`, starting HEAD `2926b841`. Final candidate is u. All18 filmed strict crossings and targeted47 EditMode tests pass. Full EditMode554/554; full PlayMode301/303 with only the two declared known crawl/terrain failures. No new failures. Exact results are in the canonical spec. Commit locally only; no push is authorized.

## Important Context
User required autonomous completion, research first, measured proportions and profile settings, side/rear films, no mantle-file edits and no new failures beyond the two named crawl/terrain failures. Applied brainstorming, game-design-theory, unity-editor-ops, unity-scripting and session-handoff. Explicit user instructions superseded stale skill approval/MCP-only constraints. No CodeGraph exists. Root owns all changes; research/exploration/verification agents were read-only. Settings/output are restored after every Unity run. Media, film tools and generated test scenes must stay uncommitted.

## Architecture Overview
The existing batched vault query classifies low geometry using `VaultCycle.IsHurdle`; existing traversal ownership handles supported takeoff, ballistic hips and sequential landing. New `GaitHurdle.cs` isolates proportional policy and geometry. Lead/trail use running-jump profile settings; measured capsule envelopes determine extra folding/abduction. Shared hinge planes/span/sole rules apply to validation and final output. No palms/roll/yaw on hurdles. High-wall speed policy changes real showcase route speed before capture and holds it during traversal, then recovers. Cached Burst delegates handle expensive candidate/host body checks without per-frame allocations or ad-hoc Physics.

## Decisions Made
- Eligibility .60 of standing hip-to-floor proxy, bounded below by segment reach. Paper-to-rig landmark mapping is an inference, not exact calibration.
- Reference .72 takeoff proportion scales with actual dimensionless speed/1.03. This through-origin scaling is an engineering hypothesis, not the paper regression.
- High slowdown onset .65H toward .85 at chest/shoulder height, over two gait support contacts. These are authored policy values, not measured high-vault biomechanics.
- Hurdle rise uses the existing running-jump .50L budget; hand-vault keeps1.40L. Original hand-vault candidates get priority before extra-lift fallbacks.
- Thin-bar toe span cannot be used as a hard root-flight duration cap. Early candidates with that cap failed and were discarded. Full sampled geometry is authoritative.
- Final hurdle clearance samples120Hz including60Hz host grid; no collision tolerance was relaxed. No-hand plans report zero palm timestamps.

## Assumptions Made
Static solid showcase walls approximate the task; no arbitrary moving/concave full-mesh guarantee. Human athlete footage provides pose order only because camera/slow-motion calibration is unknown. The procedural result is more upright and lands farther than the thin-bar reference; no mocap match or user visual acceptance is claimed.

## Critical Files
- `Packages/com.uhpa.animation/Runtime/Gait/GaitHurdle.cs`: eligibility, approach policy, foot target and abduction.
- `Packages/com.uhpa.animation/Runtime/Gait/GaitVault.cs`: state/candidate/host capture and output integration.
- `Assets/UHPAPlayground/Runtime/Showcase/GaitShowcaseLoop.cs`: actual route-speed adaptation.
- `Packages/com.uhpa.animation/Tests/EditMode/VaultTests.cs` and `VaultQuerySafetyTests.cs`: proportional rules/native path/lookahead expectations.
- `Assets/UHPAPlayground/Tests/PlayMode/Showcase/VaultShowcaseTests.cs`: all18 crossings, no low palms, high braking/middle speed/recovery.
- `docs/uhpa/specs/vault.md`: canonical sources/settings/measurements/verification/visual limits.
- `docs/uhpa/notes/phase-b-terrain.md`: short completed milestone.

## Files Modified
Also small additive integration edits in GaitFootPlanning, GaitJump, UHPAGaitMotionSource, UHPAGaitProfile, UHPAGaitSettings, UHPATraversalPlanner and UHPAVaultQuery. New GaitHurdle Unity meta included. No mantle files/director arrays/scenes changed. JumpDropShowcaseTests has no obsolete palm expectation, so remains unchanged.

## Verification and Artifacts
Scratch root: `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/vault-v3/`.
Final films `u-film/watcher`, `u-film/mannequin`, `u-film/slow`:30fps PNGs,60Hz telemetry,15fps side/rear contact sheets. All six sheets opened. `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/vault-v3/research/watcher-athlete-six-phases.png` compares actual athlete phases. `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/vault-v3/runs/u.xml` focused2/2; `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/vault-v3/runs/u-edit.xml` targeted47/47. Baseline files use `runs/baseline.*` and `baseline/`. Full-suite files use `runs/full-edit-final.*` and `runs/full-play-final.*`.
All18 final crossings complete, no resets/nonfinite/misses, printed wall penetration0.00000L. Low palm weights/frames0. High speed ratios Watcher.8906/mannequin.8501/slow.8907; middle minimum.9999; recovered1.0. Default13Watcher Tick max21.3416ms,p99 7.5676ms (excludes rendering/PNG). Hips peaks baseline→final10.8→18.2/14.1→17.3/18.0→11.6g. Full details and honest reference discrepancies in spec.

## Potential Gotchas
Do not rerun scratch edit scripts: they are already applied and include obsolete iterations. Do not reintroduce diagnostic counters/environment logging. Native body validation must preserve host-captured offsets; palm-return validation still checks managed branch continuity. Gate capture during both braking AND recovery or return middle captures below full speed. `FaceRay` must use shared extended Lookahead, not duplicate the old formula. Unity tests must not share a project lock. Film helper is removed from Assets before full suites; never commit Zz tools/media/output/generated scenes.

## Immediate Next Steps
Lead may review/integrate this local branch and decide whether further artistic tuning of upright trunk/deeper recovery crouch is desired. Read the canonical spec and inspect the final comparison/contact sheets before changing approved mechanics. No push/merge/deploy is requested. If resuming development, reconcile git state and actual Unity job state first.

## Active Processes / Ownership
Root completed final suites and cleanup; no Unity job against this checkout remains. Generated test scenes/output moved to scratch/final-generated-20261109. Tracked settings/matrix restored. Final local commit status is reported to the user. All child research/audit tasks have completed. No external jobs or downloaded executables were launched.
