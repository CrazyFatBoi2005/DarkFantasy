# Handoff: UHPA wall clearance and near-hand brace

## Session Metadata
- Created: 2026-11-09 18:15 Asia/Almaty; checkpoint during active implementation.
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-walls
- Branch: feature/uhpa-walls; base b91b11c9; initially clean. User explicitly requires this branch, local commits, no push.

## Current State Summary
Completed and committed locally as ef67a1f3 (feat(uhpa): keep limbs clear of walls and brace on hard stops). Final full UHPA EditMode517/517; full PlayMode301/303 with only the two explicitly allowed pre-existing failures. Permanent three-rig station test and final film pass. Final side/rear sheets opened and compared with actual references. Temporary film/bootstrap scripts removed; generated test output archived to scratch. No push or merge. This handoff is the final continuity record; no task-owned process remains.

## Important Context
Work autonomously; do not ask questions. Write only this worktree and supplied scratch directory. Main hero is Watcher; preserve mannequin and slow Watcher. No mantle file edits. Other branches run in parallel. No pushes. Never commit Zz film tools, generated test scenes, frames/media or output/uhpa. Scratch root: /private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/walls. Current user instructions override old handoff preferences.

## Architecture Overview
The new UHPAWallProbes collector uses existing shared UHPASurfaceQueryBatch horizontal requests. No independent Physics calls. UHPAWallSample contains Feet/Chest/Hands plane sets. Tall foot planes require a matching chest-height face to avoid treating future stair risers as walls. Cardinal rays plus ahead/behind side probes cover finite wall caps. WallAvoidance pure functions constrain complete soles at planning/final output; source adapter constrains hands after shoulder transform. A once-per-host stop detector latches qualifying approach velocity, excludes other limb-owning modes, and plants a near palm with bent elbow, backward trunk recoil and return. Profile initializers supply wall settings.

## Critical Files
- `Packages/com.uhpa.animation/Runtime/Gait/WallAvoidance.cs`: pure plane rules, brace and hand adaptation.
- `Packages/com.uhpa.animation/Runtime/Gait/UHPAWallProbes.cs`: batched sensing.
- `Packages/com.uhpa.animation/Runtime/Gait/UHPAWallData.cs`: blittable samples/state.
- `Assets/UHPAPlayground/Runtime/Showcase/WallCourse.cs`: measured-rig wall bounds and route.
- `Assets/UHPAPlayground/Tests/PlayMode/Showcase/WallShowcaseTests.cs`: evaluated bone/sole/palm geometry.
- `Packages/com.uhpa.animation/Tests/EditMode/WallAvoidanceTests.cs`: pure rule tests.

## Files Modified
Small hooks in GaitCycle, GaitFootPlanning, GaitPose, UHPAGaitMotionSource, settings/profile/data. Showcase director/loop append station13 (index12), wall collection and batch sizing. Existing terrain/jump-drop tests now derive actor count from station count. Research/design recorded in terrain spec §6a. New file metas imported by Unity.

## Decisions Made
- Preserve controller root ownership; package constrains limbs and reacts to actual stops.
- Foot clearance .05L and free hand .03L are task hypotheses. Brace full contact .4s plus .08 reach/.12 release. Walk .2Froude braces; slow Watcher .072 does not (.15 threshold).
- Use actual reference photos (NHS/South Tees) for palm/finger/elbow silhouette. Fall-arrest papers support sequence, not exact walking-wall timing. Research and independent verification agents checked claims.
- Avoid global swing suppression; local available lateral room reduces constrained arm excursion.

## Verification
Scratch baseline-01 contains 20fps side/rear PNGs, contact sheets opened, CSV for all3 rigs. Minimum sole clearance L: Watcher -.00170, mannequin .00765, slow Watcher -.09306. Minimum wrist L: .01400/.00168/.00113. No brace before. All39-actor baseline Tick max86.70ms, p99 warm32.88ms; competing Unity runs exist, so do not claim budget met.
Final edit-final-01.xml: full UHPA EditMode517/517 passed, duration77.6s. Final focused final-watcher.xml passed2/2. Final evaluated soles .04999/.05000/.04998L, wrists .10076/.14347/.13055L. Normal/mannequin full contact .400s, slow none; max planted plane error .00001L, volar dot1. Default13-body director.Tick max17.193ms/p997.261ms; final39-body film max48.839ms. Source photos and every final sheet opened; excessive folding in the first iteration was fixed.

## Immediate Next Steps
1. Integrator may review ef67a1f3 and merge through the team's workflow; the user requested no push from this branch. Parallel station order is lead-owned; walls was appended at index12 without reordering existing stations.
2. For visual review open TerrainShowcase, select station13, press R to replay the approach. Default has one Watcher; ConfigureWatcherOnly(false) enables normal Watcher/mannequin/slow Watcher.
3. No implementation work or failed new tests remain. Future validation may cover arbitrary moving/concave wall geometry or full hand meshes; current proof covers sampled static planes, evaluated sole landmarks, wrists and calibrated palms.

Final opened sheets: scratch/final-watcher/side-brace-sheet.png, rear-brace-sheet.png, side-pass-20fps.png, rear-corridor-20fps.png and reference-and-watcher.png. Final metrics.csv includes all3 lanes. The root holds at the front wall indefinitely instead of teleporting; R restarts it.

Full test evidence in scratch: edit-final-01.xml (517/517,77.6s), play-final-01.xml (301/303,498.1s), final-watcher.xml (2/2). Known failures: zombie crawl left knee/shin at frame90 (−.002590m vs −.001390m tolerance); station5 mannequin hips acceleration38.5246g vs35g. No new failures. A temporary batch-only bootstrap used Unity AI Assistant RelayService.SuppressAutoStart to avoid an unrelated relay-process strict-log error; it did not suppress test errors and is removed. Source retained only in scratch.

## Assumptions Made
World Y up, static wall planes, host capsule stops the root. Side press-up photos establish pose only; no matching wall-impact mocap obtained. All geometry uses measured body/limb dimensions. Source evidence is linked in spec; no downloads executed.

## Potential Gotchas
Every Unity batch run modifies ProjectSettings and matrix: restore both after process exits. The scratch film yields null after every director.Tick. Right corridor renderer is hidden for diagnostic cameras so limbs can be seen; colliders stay. Dynamic scene generation appends walls without editing saved scene YAML. Do not run Unity twice against this worktree. Parallel unrelated editor/test instances are active; do not touch them. Never inspect proxy accounts or print command lines containing authentication flags.

## Active Processes
- None. Root-owned full PlayMode exec session68086 completed (exit2 solely for the two known test failures).
- Research/verification agents finished; showcase agent finished scratch patches. Scratch scripts are prepared source patches, not downloaded code.

## Related Resources
- `docs/uhpa/specs/terrain-phase-b.md` §6a: research and design.
- `docs/uhpa/notes/phase-b-terrain.md`: final measurements and test results.
- Scratch research/research-report.md and NHS/SouthTees images; baseline-01 and after-01 film directories.
