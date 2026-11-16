# Handoff: UHPA jump round two and ledge drops

## Session Metadata
- Working checkpoint updated 9 November2026, about01:35 local.
- Checkout: /Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-jump-v3
- Branch feature/uhpa-jump-v3; started clean at5082a53b.
- Research commit1410f5b0; implementation uncommitted. User authorizes local commits, NO PUSH, no questions.

## Handoff Chain
Continues from [round one](./2026-11-08-235648-uhpa-jump-v2-reference-quality.md). Current task: reference-grounded running split, standing arms, shallow .12s preparation, height-dependent drops on station11, film/inspect/full tests/commit.

## Current State Summary
Implementation and reference research are undergoing final verification. Full EditMode edit-full-03 passed 450/450 after the explicit terrain-query ownership fix. Candidate 10 had no active jump/drop bounds failures, no approach penetration, and one mannequin access-stair foot pop. HasTerrainProbeSample now prevents a missing profile from changing a future landing hit into a current support plane; its regression passes. Candidate 11 is being filmed and tested over the complete route. Full PlayMode has not run this round.

## Important Context
- Scratch root (all transient artifacts/tools/results): `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/jump-v3/`.
- Unity6000.5.10f1 CLI at /Applications/Unity/Hub/Editor/6000.5.10f1/Unity.app/Contents/MacOS/Unity. Main sole owner; onlyone project Unity job at once. User GUI editor belongs another checkout; leave it alone.
- User .12s delay and original .45L/.5L opening jump trajectories preserved. New tunables in BOTH Default and profile initializers/Capture.
- Film helper temporarily Assets/UHPAPlayground/Tests/PlayMode/Showcase/ZzJumpFilm.cs/.meta. Remove before full suites; never commit helper/media/output.
- Restore ProjectSettings/ProjectSettings.asset and output/uhpa/latest-matrix.txt after EVERY Unity run.

## Work Completed
- Research/spec committed: Epic running791–793s and actual drop808.8–809.65s; MoCap Online standing30–32s; London Parkour drop; Santello height-dependent biomechanics independently verified. Canonical docs/uhpa/specs/jump.md; scratch/research-20261109/reference-findings.md.
- FK running legs75° lead/-25° trail/70° knees, contralateral shoulders80°/-45°, forward elbow35° (independent projected Epic76°shoulder/27°elbow; uncertainty recorded).
- Standing dip .044L from .25*.12/.68; running .064L from .125*.12/.233. Supported extension is bounded by BOTH legs; standing arms drive then sweep down by apex. Cancellation preserves rendered pelvis extension.
- Moving/drop absorption maps impact height to existing .05–.35L budget over requested1.5L. Phase/stride retained; small recovery in cadence, deeper high-drop absorption.
- Station11 closed course, same3 actors and unchanged opening jumps. .5Lrun/1Lwalk/1.5Lrun. Access now canonical low stairs .25Lrise/.45Ltread (2/4/6 steps), walking continuously onto flat then accelerating before edge. Height/landing samples share physical course.
- JumpGaitTests extended; JumpLedgeSupportTests8 cases; JumpDropShowcaseTests tests full realcollidercourse/all3rigs, hip/sole/pose-pop/cadence/full loop.
- Edit-full-01:448/448; edit-full-02:449/449. Final rerun needed after newest drop-foot target.

## Decisions and Confirmed Fixes
- Late-swing landing previously planned full swing at preserved .9progress: ResumeLandingSwing retargets at remaining progress before freeze; no phase reset.
- Running launch247g foot spike: original support became swing foot during.12s; extending pelvis against it overreached otherplantedleg. Min extension ceiling ofbothlegs fixed;120Hzfootpeak60.9g, bothreach<=.98.
- Large ledge falsely became stair: StairRise updated to1.5L while oldgridvalid; guard now requires actual rise<=StepOverFraction. Exact.5L boundary is also unsupported unless valid next-tread support. Missing/staleprobes do not invent support; stop/back-away paths guarded.
- Air sole probes now preview pure gait on a statecopy at current root transform. Old lastfoot+roottranslation missed retreatingheels. No extra physics queries; one extra gaitkernel onlywhileairborne. Previous ETA retained inpreview, not exactcurrenthostinput; films are acceptance.
- FirstLand cadence6Hz came from frozen Air swingprofiles reinterpreted against newanchors. Clear stairhistory atEnterFlight and suppress Air swingprofilequeries; phase/stride/frequency unchanged. Candidate06+ cadence stable~1.68→1.67Hz.
- Mannequin ankle42.37°: bind-hint estimate differed from posed hinge. Additive GaitMath overload now matches hinge in BoundJumpFoot; filmed allrigactiveankles<=40.006°.
- Actualroute access-stair pop .390m: valid profile arrived before derived LiftoffTreadEnd; FootOutput used futurelandingplane underliftoff. It now accepts explicit profileValid; fullEdit449/449 passes.

## Latest Unverified Changes / Why Candidate09
Candidate08 had no sole/hip failures in any of9 body/drop groups, but whole-route continuity found:
1. Watcher access-stair2 footYpop .390m, fixed by explicitprofile flag (Edit449passes).
2. Watcher platform stop→restart horizontal pops .408/.376m; course now keeps walk velocity through access→drop segment (numeric speed continuity verified by code_map).
3. SlowWatcher1L drop feet held on lip until late flight, then bothfell .433m in oneframe. DropAirFoot now places landing stance half a measured sole length forward, bringing heels under/ahead of root during .12s release. Must verify film09/allrig metrics and fullroute.
Ordinary access-stair swing ankles can exceed the jump layer limit in inherited gait; active jump/drop phases are separately bounded. Do not misreport fullroute ankle guarantees.

## Critical Files
- Packages/com.uhpa.animation/Runtime/Gait/GaitJump.cs, GaitFootPlanning.cs, GaitPose.cs, GaitMath.cs, UHPATerrainProbes.cs, UHPAGaitData.cs, settings/profile.
- Packages/com.uhpa.animation/Tests/EditMode/JumpGaitTests.cs and JumpLedgeSupportTests.cs/.meta.
- Assets/UHPAPlayground/Runtime/Showcase/JumpDropCourse.cs/.meta; small Loop/Director additions. Loop has readonly GaitSettings accessor for actualprofile tests.
- Assets/UHPAPlayground/Tests/PlayMode/Showcase/JumpDropShowcaseTests.cs/.meta.

## Validation and Artifacts
- baseline-01 reproduces roundone. candidate01–08 hold intermediate films; main and film_tools opened comparisonboards and full20fps sheets. Candidate08 summary/all-bodies-diagnostic/all-approach-foot-pops.json identify latest problems.
- Main/film_tools both inspected running/standing reference comparisons: clear stride/opposite arms, no standing armhold, reduced crouch. Highdrop hands remain more compact than London and resumesrunning rather than its bilateralstop; source height/timing uncalibrated.
- Helper scratch/ZzJumpFilm.cs now records60Hz all3rig bones/physicalsole metrics until ALL3 third-drop landings+.8s recovery; Watcher side/rear PNG20fps, real yield aftereveryTick. Rear dropcamera higher for visibility; mediumlanding remains partlyoccluded rear, sideclear.
- Analyze: python3 scratch/analyze-film-v3.py scratch/candidate-09. It generates5comparisonboards/full20fps sheets/summary/before-after.

## Immediate Next Steps
1. Poll main exec81264 (film11 + JumpDropShowcaseTests), read film-11.xml/log; restore settings/matrix. Analyze and LOOK actualframes. Fix confirmed failures without weakening assertions.
2. Once focusedroute+film pass, removehelper/.meta. FullEditMode UHPA.Tests.EditMode; fullPlayMode assemblyNames UHPA.Tests.PlayMode;UHPA.Playground.Tests.PlayMode;UHPA.Playground.Showcase.Tests.PlayMode;UHPA.Playground.Performance.Tests.PlayMode.
3. Only allowed known Play failures: CrawlShowcaseTests zombie knee/shin; TerrainShowcaseTests station5mannequin hipsacceleration. No newfailures.
4. Update spec with FINAL before/after, testcounts, honestvisualcomparison/limits and artifactpaths. Rewrite thishandoff asfinal, validate via skill validator; explicitstageonlysource/tests/spec/handoff/metas; commitclearly, NO PUSH. Researchcommitalready1410f5b0.

## Environment State
- Active Unity job: main exec81264, candidate 11 + real route test. No other jobs/downloads.
- code_map owns no furtherwrites; film_tools/research/spec_verifier idle; noagentownsUnity.
- No infrastructure blocker/approval pending. User asleep: continue until implemented/filmed/inspected/tested/committed.

## Deferred Items
Rolls, calibrated mocap reconstruction, exactphysical equivalence of .12s input window, push/merge outside scope. Do not claim referenceparity or tests notrun.
