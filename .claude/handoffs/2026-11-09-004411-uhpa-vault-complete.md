# Handoff: UHPA procedural vault

## Session Metadata

- Updated: 9 November 2026.
- Checkout: `/Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-vault`.
- Branch: `feature/uhpa-vault`; base before this task `a7f54ef5`.
- Earlier blocked/in-progress drafts are archived in the scratch artifact directory; this document supersedes their next steps.

## Current State Summary

The one-hand procedural speed vault and station 12 are implemented and filmed. Main inspected final Watcher side and three-quarter-behind sheets for all three walls. Targeted EditMode passed 15/15; all UHPA EditMode passed 444/444 (package 419, playground 25). The strict station test completed 18/18 passages across three bodies in both directions. All four UHPA PlayMode assemblies completed: 298/300 passed, with only the two allowed existing failures. Implementation, films and verification are complete; this handoff accompanies the delivery commit. Nothing was pushed.

## Architecture Overview

New `GaitVault.cs` owns remaining-stance planning, a real-gravity hips arc, same-side takeoff/hand contact, lateral leg tuck, sequential landing and spring pose return. New `UHPAVaultQuery.cs` uses batched front/top/back/landing/headroom rays. The existing mantle palm and knee output channel carries IK; `MantleCycle.KneeBend` is called unchanged. The showcase owns a straight kinematic root route. The spec documents the geometry, sources, parameter provenance and host limitations.

## Critical Files

| File | Purpose |
| --- | --- |
| `Packages/com.uhpa.animation/Runtime/Gait/GaitVault.cs` | New vault planner, pose and contact limits. |
| `Packages/com.uhpa.animation/Runtime/Gait/UHPAVaultQuery.cs` | New two-stage coarse obstacle eligibility query. |
| `Packages/com.uhpa.animation/Runtime/Gait/UHPAGaitProfile.cs` | Serialized defaults actually used by showcase. |
| `Packages/com.uhpa.animation/Runtime/Gait/UHPAGaitSettings.cs` | Settings defaults and validation. |
| `Packages/com.uhpa.animation/Tests/EditMode/VaultTests.cs` | Clearance, trajectory, phase, scale/rate and continuity checks. |
| `Assets/UHPAPlayground/Tests/PlayMode/Showcase/VaultShowcaseTests.cs` | Actual solved bones, floor soles, ankles, palm frames and both directions. |
| `docs/uhpa/specs/vault.md` | Canonical design, sources, measured results and limitations. |
| `docs/uhpa/gait-showcase.md` | Station 12 navigation and test-route documentation. |

## Files Modified

New runtime/query files and tests; small additive integration in gait cycle/data, settings/profile and showcase director/loop/camera/setup. Terrain body count is 36. `MantleCycle.cs` and station 10 behavior are unchanged. No motion-source edit was needed. The saved scene was rebuilt through setup; normalized comparison of 476 YAML objects proved content identical, so original internal IDs were retained. Temporary film/rebuild tools have been removed from Assets.

## Decisions Made

- Same-side final takeoff foot and plant hand, both feet airborne before palm, legs to the other side, sequential landing. Supported by American Parkour and the Australian Parkour Association, linked in the spec.
- Real gravity and measured limb geometry; hips are a COM proxy. Pose angles, collision-radius fractions and transition settings are exposed hypotheses, not claimed biomechanical constants or original GASP thresholds.
- Landing height comes from rig neutral height capped by both legs' reachable forward step. This avoids accumulating crouch between vaults and synthetic-rig landing overstretch.
- Reject unreachable contacts; preserve knee hinge and anatomical foot order. A minimum load duration derived from the 23 g project budget removes near-zero-time takeoffs.
- All strict wall/floor tolerances remain 0.002 L. Actual ankle-target error is limited to 0.005 L; knee turn below 30°, hip flexion at most 120.01°, ankles within profile limits plus 0.1°.

## Verification

Targeted final iteration T: 15/15 EditMode, 2/2 PlayMode (station and film). Full EditMode: 444/444, zero skipped (419 package + 25 playground). Full PlayMode: 298/300, zero skipped (265/265 package/host + 33/35 showcase/performance). The only failures are the known zombie crawl knee/shin floor check and station 5 mannequin hips acceleration (38.52 g against 35 g). All strengthened vault assertions pass.

At 60 Hz all three bodies finish six passages, with zero misses/resets/nonfinite state. Wall penetration rounds to 0.00000 L and floor sole error to 0.00001 L. Watcher peak hips acceleration 11.8 g, knee turn 21.8°, hip flexion 116°; mannequin 20.5 g / 17.7° / 112.4°; slow Watcher 10.2 g / 20.7° / 116°. No crossed feet. Ankle dorsiflexion 39° and plantarflexion 45°. Baseline Watcher completed only 2/3 outbound, wall penetration 0.22072 L, hips 27.1 g and knee turn 53.6°.

Films show a readable side vault with palm contact and continuous running exit. Compared with GASP mocap, the body rolls more, holds the tuck longer and has a more stylized free-arm reach. Do not claim frame-for-frame parity or generic collision safety.

## Immediate Next Steps

The requested implementation, visual inspection, regression checks and commit are complete. No follow-up implementation is required for this scope. To review interactively, open TerrainShowcase and press V (or brackets) for station 12. Any later motion change needs fresh films and appropriate tests; existing evidence describes the final tested source. Do not push unless the user separately requests it.

## Important Context

The user explicitly authorized autonomous completion and a branch commit, but no push. Preserve parallel mantle/jump work. Scratch tools/media/generated output must never be staged. The previous sandbox blockers are resolved. Do not stop or inspect credentials for the unrelated healthy-lab editor. No outstanding product decision requires user input.

## Assumptions Made

Static rectangular walls, stable support floors, and straight captured-speed host movement. Query rays are coarse eligibility, not complete swept body/landing support. No dynamic-obstacle replanning, alternative vault styles or general gameplay controller collision integration is included.

## Potential Gotchas

The showcase uses profile initializers, not Settings.Default. Stale terrain-foot probe results are suppressed through the vault/exit blend. The EditMode knee geometry oracle is unconstrained; actual PlayMode IK checks verify the required three rigs. Films must yield after every director.Tick or skinned poses render stale. Restore ProjectSettings/ProjectSettings.asset and output/uhpa/latest-matrix.txt after Unity runs.

## Active Processes

No vault Unity process or external job remains. Main collected successful package/host session 65867, showcase/performance session 16192 with exactly the two allowed failures, and successful playground EditMode session 95557. Audit/research workers finished. Generated untracked regression assets were archived under scratch and removed from the checkout; required tracked test-output settings were restored.

## Related Resources

Artifact root: `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/vault/`.

- Runs: final-full-edit-20261109.xml/.log, final-playground-edit-20261109.xml/.log, final-full-play-20261109.xml/.log, final-showcase-performance-play-20261109.xml/.log, iteration-t-edit.xml/.log and iteration-t-film.xml/.log, under the runs directory.
- Inspected sheets: final-quarter-15fps-20261109.png and final-side-15fps-20261109.png.
- Films: final-quarter-30fps-20261109.mp4 and final-side-30fps-20261109.mp4; raw 30 fps frames in iteration-t-film.
- Scene evidence: scene-rebuild-20261109.log under runs, scene-semantic-20261109-004300.py/.json/.diff, TerrainShowcase-rebuilt-20261109.unity.
- Final film tool archived as ZzVaultFilm-final-20261109.cs; not in Assets or committed.
- Reference sheets vault.png/overview.png; original user video remains in Downloads.
