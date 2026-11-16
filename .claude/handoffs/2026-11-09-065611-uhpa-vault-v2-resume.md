# Handoff: UHPA speed vault round 2 — verified implementation

## Session Metadata

- Updated 9 November 2026. Checkout: `/Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-vault-v2`.
- Branch: `feature/uhpa-vault-v2`. The verified fix commit replaces the unverified WIP; nothing is pushed. Identify it by the fix(uhpa) commit subject in this branch.
- Continues from [the interrupted draft](2026-11-09-013257-uhpa-vault-v2.md). This document supersedes its implementation and next steps.

## Current State Summary

Final runtime candidate ad is compiled, filmed and visually inspected on Watcher, mannequin and slow Watcher. The strict station test passes all 18 crossings with no measurable wall penetration. Targeted EditMode passes 31/31; final full EditMode passes 482/482. Full PlayMode passes 298/300, with exactly the two user-declared crawl/terrain baseline failures and no new failures. Implementation, films, tests and cleanup are complete. Reference analysis, provenance, exact measurements and remaining visual differences are in `docs/uhpa/specs/vault.md`.

## Important Context

The user authorizes autonomous completion and local commits, with no questions, push or foundation merge. Keep the assigned branch. Use the scratch root below for temporary files. Never commit media, film tools, generated test assets or output. Restore ProjectSettings/ProjectSettings.asset and output/uhpa/latest-matrix.txt after every Unity run. Do not stop unrelated Unity projects. Unity version is 6000.5.10f1. There is no CodeGraph index.

## Decisions Made

- SFU measurements constrain pelvis roll to 50 degrees and yaw to 10 degrees. Removed the extra reach roll, double raised-arm preparation, artistic flight-foot pitch and unsupported backward lean. Existing chest counter-yaw remains 0.8 of pelvis yaw; the head compensates trunk rotation.
- The lead swing reaches its peak near palm/hip passage and immediately extends. It preserves captured running position and velocity. Low walls can peak before the trail's full fold to leave enough landing recovery; no simultaneous fixed tuck plateau is imposed.
- The measured ankle seed is adapted to rig reach and actual sole geometry. Corrected pelvis, legs and soles are checked at 120 Hz, preserving the knee-turn, foot-order and displacement budgets. Geometry-derived edge waypoints are used only when ordinary swing clearance fails.
- Palm support is capped at 5/30 seconds. Airborne arm recovery is separate and uses the earliest clear return. A tapered forearm handles fallback palms thinner than the proximal capsule.
- Vault-only elbow-plane interpolation uses an angle around the wrist axis, with captured approach/return references to unwrap the signed-angle branch. Planner and runtime share the helper. Non-vault arms are unchanged.
- Station 12 suppresses ordinary terrain-foot hits while armed and throughout vault/exit, preventing a pre-capture snap onto the wall top.

## Critical Files

- `Packages/com.uhpa.animation/Runtime/Gait/GaitVault.cs`
- `Packages/com.uhpa.animation/Runtime/Gait/UHPAGaitSettings.cs`
- `Packages/com.uhpa.animation/Runtime/Gait/UHPAGaitProfile.cs`
- `Packages/com.uhpa.animation/Runtime/Gait/UHPAGaitMotionSource.cs`
- `Packages/com.uhpa.animation/Tests/EditMode/VaultTests.cs`
- `Packages/com.uhpa.animation/Tests/EditMode/VaultGeometryTests.cs`
- `Assets/UHPAPlayground/Runtime/Showcase/GaitShowcaseLoop.cs`
- `Assets/UHPAPlayground/Tests/PlayMode/Showcase/VaultShowcaseTests.cs`
- `docs/uhpa/specs/vault.md`

## Verification

- Controlled round-1 baseline: 18/18 passages; Watcher roll 109.96 degrees, palm support .091/.225/.230 seconds across low/hip/chest walls. Hips peaks 11.8/20.5/10.2 g for Watcher/mannequin/slow.
- Final strict station: 18/18; wall penetration 0.00000 L at printed precision; no missed crossings, resets or non-finite output. Hips peaks 10.8/14.1/18.0 g; knee turns 25.5/18.7/25.0 degrees; hip flexion 116.0/112.6/116.0 degrees. Existing collision, floor, ankle, reach and gait checks pass.
- Watcher outbound roll is 49.57 degrees; highest takeoff wrist is .3865 L below the head. Palm support is .076/.167/.164 seconds. Hip-midpoint crossing knees are 102/23, 93/91 and 94/93 degrees; hips/top ratios are 1.540/1.299/1.298.
- Final targeted EditMode: 31/31. Full EditMode: 482/482. Full PlayMode: 298/300; only the zombie crawl knee/shin floor failure and station 5 mannequin hips acceleration failure (38.5246 g versus 35 g). The strict vault test passes inside the full suite.
- All three final films passed, with 30 fps PNGs, 60 Hz telemetry and inspected 15 fps side/quarter sheets. Six GASP/London phase comparisons were inspected. Primary landing/run-out cells are explicitly unavailable after its camera cut.
- Independent source review found no remaining confirmed defect in the final patch. All 28 retained vault settings agree between profile and defaults/capture/validation.

## Visual Limits and Open Questions

The inversion and double-arm raise are removed. Hip/chest crossings have paired lateral bent legs and continuous running exits. The result is not frame-exact: fold is broader/shallower, free-arm counterbalance is lower, and low-wall palm support ends earlier. Slow-Watcher acceleration rises from 10.2 to 18.0 g, within the unchanged 23 g project budget. The inherited minimum fold factor 0.5 remains an explicitly labelled timing-fit hypothesis. True COM/wall height and independent primary-camera 3D Euler angles are not recoverable from the available reference.

## Immediate Next Steps

No implementation work or verification remains for this round. The lead can inspect the final sheets and local fix commit, then perform any integration on the lead's branch. Do not push or merge foundation from this worktree. If a further silhouette refinement is requested, start from the recorded visual limits and preserve the verified collision/anatomical bounds.

## Active Processes / Ownership

No live Unity jobs or workers. Full-suite runner session 67270 completed; all artifacts are on disk. The long quiet PlayMode interval was the damage matrix (313 seconds), not a hang. Film helpers and untracked generated scenes were removed. Untracked full-suite reports were moved into scratch; required tracked settings/output were restored. Main owns the final local commit. No unrelated Unity project was stopped.

## Related Resources

Scratch root: `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/vault-v2/`.

The spec lists exact final artifact names. Final prefixes are verified-watcher-film-20261109, verified-mannequin-film-20261109 and verified-slow-film-20261109. Phase comparisons are in phase-comparison-verified-20261109. Full-suite XML/log prefixes are runs/final-20261109-edit and runs/final-20261109-play. Film helper backup is ZzVaultFilm-verified-20261109.cs in scratch only. Earlier final-* and resume-* films are superseded. Generated full-suite reports are archived under full-suite-generated-output-20261109 in scratch.

Research sources: supplied GASP video; SFU/NUS 0017 SpeedVault001 BVH; official London Parkour side/standard tutorials; Epic/GASPALS traversal documentation. Reference curves and rigs were analysed only, never imported into the runtime. The runner refuses output overwrites and restores the required tracked files after each Unity run.

## Potential Gotchas / Assumptions Made

Profile initializers drive the showcase; modifying Settings.Default alone is insufficient. Planning checks temporal samples, not continuous swept-volume collision. Existing query and straight-root host limitations are documented in the spec. Do not treat the 23 g regression budget as a human physiological measurement. Preserve the original collision/anatomical checks and the absence of gait resets.
