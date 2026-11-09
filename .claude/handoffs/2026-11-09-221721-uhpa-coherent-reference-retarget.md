# Handoff: UHPA coherent source retarget — physical mantle still incomplete

## Session Metadata
- Created: 2026-11-09 22:17:21
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-mantle-ref
- Branch: feature/uhpa-mantle-ref
- Session duration: sustained autonomous motion extraction/retarget; DO NOT STOP at this checkpoint.

## Handoff Chain
- Continues from [fast timing checkpoint](2026-11-09-195905-uhpa-fast-mantle.md), which continues the original source checkpoint. This document overrides their pending steps/owners/results.
- Supersedes earlier scalar torso-cap infeasibility, whole-shoe source-fraction interpretation, and unverified walking trial claims.

## Current State Summary
NOT COMPLETE. Latest cohesive six-stage retarget is implemented and statically compiled, but actual film225022 still fails timing/physics. All source channels, actual foot orientation and native shoulder origins are coherent. Sourcefreeze RELEASED after230112 POSTcapstageprobe; no Unity job live as of pipeline notification. fast_runtime diagnoses exact high806→808 body/hinge discontinuity and final-sampled low trunk-cap overshoot. fast_tests may replace ONLY two obsolete lower-box world-hip invariance assertions; physical limits stay unchanged. Pipeline exclusively owns next small stage probe, no film/fullsuite queued. entry_hand_audit evaluates direct dense source-world entry with capture offset faded by measured apex using UPDATED shoulder poses. verify_fast_sources independently audits analytic LimitHipPole ray error; fast_reference_measurements investigates FIRST-contact clock.

## Work Completed
## Tasks Finished
- User-required pre-speed WIP preserved FIRST:093bf969.
- Commits since:683944fb docs fast evidence/checkpoint;5557e36f boxed wholeState NUnit equality (fixed confirmedMonoJIT crash);53d3ace2 lossless packet padding524→508;69a2234c optionalnative shoulder targets/native tests;609b94fb narrowed walking protection (verified).
- Never pushed/merged. No rawBVH, Generated orZz committed.
- Fast timing/profile: MantleLowClimbSeconds1 /High1.5; separateapproach; nonuniformC1 source clock; capturedkey/sourceevent exactness including pureclip exacteventanchors. Canonical defaultgeometry constructed once beforecustomdurationretime. Exactstandingpredicate inverted afterfinalcurve; remaining sourcefollowthrough afterStandingTime. One-sided PREhand Hermite endpoint derivative preservesapproachC1/profile invariance withoutbigPlanratecache. Alltiming/native tests nowPASS.
- Boxed GaitCycleTests.ReusedMotionSourceMatchesFreshSource fixed LARGEState genericNUnit outarg copy Mono assertion. Any UHPAGaitState helper MUST in/ref, includingZz; staticcsc doesnotcatchthisJITfailure.
- InitialRIGHTflatankledepth nowcanonical source−.048721762550425L(I7)/−.091604780216633L(I15), notmarkerfraction containment. Forefootactualpositivepatch; heeloverhangallowedALLheights, LEFT/recenter/standingFULLsoleinside. Actualcoveragecache consistency<=4.6e−6L. Three newsourceankletests/nativepass. No footD/bodyFK/clavicle gameplaywiring yet atlastconfirmedstabledepthsnapshot.
- Native shoulder support DONE+COMMITTED69a2234c: UHPALimbAuxiliaryTargetMode byte14 usespadding, Shoulder mode reusesMiddlePosition/Weight losslessly, mode0legacy; optionalRole.Left/RightShoulder swing BEFOREarmIK, noRolefallback; totalproceduralblendONCE. BodyData optionalbytebackedHas shoulderpivotrefs+NeckReference(Headfallback). Packet508/limb96 unchanged. Nativegraph/packet/solver29/29 including11newShoulderTargetTests PASS.
- Walking regression DONE+COMMITTED609b94fb: exactfoundation policy forordinaryproportions; originalWIPprotection/cappedcatchup ONLY a>b AND actualankle-to-toelever>b. No body names/tunedratio, labeledscopehypothesis. Toe/shinratiosW~.70,M~.54,Z1.32–1.40. OriginalAnkleRoll2 intact; focusedslope/roll8/8 PASS. ActualTerrain anklesall<=45.1deg against46; testnowfailsONLYallowedknownstation5mannequinhips38.524555g>35. Artifactfast-roll-terrain-20261109-220627.

## Architecture Overview
Reference data: HOLD I7/I15, CC BY4.0, pinnedf80b04d384d4ec8922c88deada878c88597a3cf9, performerJonathanFoster, Vicon. Mirroredrightlead. SourceL.89921,dt.008342. I7540–960,h/L1.042471674; I15NOW676–1140,h/L1.472836939,spatialorigin750. Main10keys+boundaries richcanonicalJSON containsrotations/positions/angles. BodyPosePlan32-cap fixed table; DO NOTgrow it for ARM-only prelude samples. SourceTables staticderiveddata okay.

## Critical Files
| File | Purpose/owner |
|---|---|
| Packages/com.uhpa.animation/Runtime/Gait/MantleReference.cs | fast_runtime sourcechannels, clock, pose/proportionretarget |
| Packages/com.uhpa.animation/Runtime/Gait/MantleCycle.cs | fast_runtime state/actualfoot/frame/referenceIK |
| Packages/com.uhpa.animation/Runtime/Gait/UHPAGaitMotionSource.cs | fast_runtime trueentrywrist andposewiring |
| Packages/com.uhpa.animation/Runtime/Animation/UHPAPoseInput.cs +UHPAAnimationJob.cs +Runtime/Baked/UHPABodyData.cs | clavicle_job nativefeatureDONE/committed, reusehelperAPI |
| Packages/com.uhpa.animation/Tests/EditMode/MantleTests.cs | fast_tests source/timing/native andstrictphysicaltests |
| Assets/UHPAPlayground/Tests/PlayMode/Showcase/MantleReferenceCollisionTests.cs | fast_pipeline strictallactualoracle |
| docs/uhpa/specs/climb.md | root sourcemeasurements/status, currentlymodified |

## Files Modified
Uncommittedfasttiming/runtime/reference/depthtests/oracle; seegitstatus. Nativejob/pose/bodydata andwalking/coretestfixes committed asabove. Rootdocs latestupdated. TemporaryZz mayexistonlywhilepipelineactive, nevercommit. Sourcegaitwallsalreadymergedfoundation peruser; NEVERmergeourselves, keepGaitPose/MotionSource/Showcase editsminimal.

## Decisions Made
- No posture/clearance candidate search. ExistingIK +analyticcontactgeometry/timeinversion/recordedposeproportionretarget only. Offlinecurvefitting/adaptiveextraction isdatareduction, NOTposeconstraintsearch.
- DoNOTfix new first-contact1.9–2s failure byreducingHighdefault, ignoringearliestobservedpoint, orlooseningtests. Truegoalcurrentlyillegal; repairpath/datafirst.
- Failedstatelessknee-limit forbidden-gapfold NOTIMPLEMENTED. Itcaused.919L jumps inCPU replay despitehiplimit. CurrentLimitHipPole hasknownwrongone-plane boundary (false−60ray/omitted−120); firstfixproperreferencebodygeometry so no kneeclampstacking. SourcebodyFK firstRtouch rawhips94.77–110.85/knees120–124; resolveslegfold ifbodyguardsdon'tundoit.
- FullsourceFKroot alone madeWatchershortarmsunreachable. Missingrecordedclavicle motion~.12L restoresfeasibility withcorrecttargettrunkcap. Root/workerindependentlyprovedall3WatcherfullFK+clavicle armfits<=.9914 withunchanged.005L margin and86.6789physicaltrunkcap.
- ScalarSourcePitch+spineHinge was WRONGobservable: pivotatSpine, notHips. Requiredhinges37.467745/47.287068/25.751851deg giveACTUALtargetNeck−Hips54.048862/65.009167/85.409131deg (all<86.678909). Earlier metadata91deg wasnotphysicalposefailure. DenseSourceTrunkmaxI788.018@808,I1588.545@927 knownbutNOcapincreaseisneeded.

## Immediate Next Steps
1. Runtime six stages now implemented: measured FootD/clavicle/actual ankle, optional native shoulder matching virtual shoulder, full-XYZ floor→flight anchoring, raw ankle source-leg-FK body correspondence, both-arm analytic circles with actual target neck/hip cap, source-sign near-annulus branches, residual freefoot last. Dedicated30 high arm-prelude keys repair sparse source interpolation. Old entry angular warp and old LimitHipPole remain unchanged; neither is accepted.
2. Focused225758 actually named `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/mantle-ref/runs/fast-focused-boxed-20261109-224758.xml`:65/71. Failures: obsolete lowerbox hipY equality2; ACTUALlow trunk1.52050674>1.51284242rad;3physicalcases (sole penetration.01648/.01522m vs.00271; Pulllegreach1.297). Pullunit rawhip drops1.310535→1.038804 at t.43825/sourceHigh810, hipsacc120.8g. FullXYZ launch correction ALREADYpresent, missingY theory disproved. Diagnose stage-by-stage before patch. FilmMhigh TrailOff.435975→LeadOff.4420981 changes rawhip−.028983→+.060017L/hinge20.408→40.308° in~16ms. Runtime owns hand-height fix. Final actual cap now caches three measured bind trunk segments36B inPlan and applies exact signed-circle projection including small negative corrections; static+actualstrictcap2PASS. No PoseInput growth/cap loosen. POSTcap5/5PASS at230112 includes lowercontract2/stage1; low825 raw1.52050662→hinge−.011200913→actual1.5128324rad.
3. Latest all9film `fast-film-20261109-225022`:24MP4640×480/15fps, six actual sheets, six exact-source comparisons, newfoot-audit. Root independently inspected all6actual+3side comparisons; improvedW/Mknee but low legs sinkriser/top, Zombie folds/clips, highentryhang. Actual firstcontact→standing W1.117/1.217/1.917; M1.150/1.283/1.950; Z1.067/1.533/1.833s. Highhipsacc W31.53/M31.01/Z60.36g>21. Zlowkneestep.607L/86°, midfootstep.584L; Mhighleg1.3204. Actual/output footrotation0°error all9. Collection1/1 is DIAGNOSTIC, not physical acceptance.
4. New trueinputprobe `fast-entry-probe-20261109-225255`: mode1shoulderweight1, requested/native/actualshoulder≤1.66e−5L,wristIK≤1.94e−5L; goalpalm signedbox W−.11689/M−.16652/Z−.23853L. Entry target path remainscause. Source sparseprelude fixed but angularwarp stillbad. Two previousCPU candidates clear all6higharms: directdenseworld capturehorizontaloffsetfade bymeasuredHandApex, or sourcedepthaffine; MUSTre-evaluate withcurrentcohesivebody/newshoulders. Never use firstinactiveMID plan metadata for HIGHepisode; active-onlystate metadata authoritative.
5. Correct FIRSTcontact clock onlyafterlegalentry. Current1.5s uses stableHandPlant795, while sourcefirstcontact~770–780 (I7~575–585 vsstable600), hence observed1.8–1.95s. Do not hide bylowerdefault/ignoringearlytouch. Referenceworker preparinggroundedfirst-event schedule.
6. Once physical repairs passfocusedtests/actualoracle, repeatall9side/rearfilms≥15fps and inspect, FINALfull2Edit+4Playassemblies suites, knownCrawl+TerrainMhips only,cleanup/finalcommitsCodexcoauthor,no push/merge. No final acceptance yet.

## Blockers/Open Questions
- ActualmantleFAILS; latestdepthfilm212456 highobserved1.95/2.0/1.90 vs scheduled1.5, dueillegalENTRYhandgoals. Mhighhips31.49g,Zlow29.82g>21; Wlow/midkneesteps.933/.657L; Zlow/midrightsupportlost/footerrors.152/.040L; material/ankleclippingremains. AllpositiveforefootpatchesvaliddoesNOTmeananimationaccepted.
- Hand skin Zombie planted.15–.2L inoldposes, independentlyCPUskinningmatchesBakeMesh(true)≤3.3e−5L. Skinforearmweightsdistalhand andwrist84–109deg deformthroughbox. Sourcegrip/quaternion/pole/bodycounterfactualspartialonly; NOmeshrepair/raisedproxyimplemented. Newproperbody/claviclemayhelp; verifyfulloriginalskinsbeforeassetdecision. Scratchrigid-handpreviewmustremainOFF inacceptance.
- CurrentLimitHipPole wronggeometryknown; don'thidebylettingitflip. SourcebodyFK/corecurve shouldremovemajorinvalidposturebeforeanyminimalanalyticlimitercorrection.

## Important Context
ScratchONLY /private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/mantle-ref. Downloadsownsubfolder. Unity6000.5.10f1 atuserpath; pipelineONLYruns. AfterrunrestoreProjectSettings/ProjectSettings.asset +output/uhpa/latest-matrix.txt. DoNOTtouchothercheckoutUnity, printfullprocesscommands,secrets,inspectproxyaccounts. Noquestions. Currentexplicitworktreeoverridesmonorepobranchrules. NoRawBVH/Zz/Generatedcommits.

### Actualentryprobe findings (authoritative)
Baselinefast-entry-probe-20261109-215703: actualinputGoalWRIST/PALM themselvescrossfinitebox, actualIKfollowswithin1.88e−5L; ShoulderFKactual-v-virtual<=1.66e−5L; rotError0, reach<.992. W/M/Zfirstgoal=firstObservedframe360/378/399. Maxgoalpalmpen.08059/.15338/.20944L. Zf392targetwrist.256LINSIDEface,.1802LbelowTop; RAWSOURCEsame716wrist.983L OUTSIDE. ThusnoIK/shoulder mismatch, no externalpositiondoublefade (codebypasseslerpwithReferenceEntryWrist).
Expandedprobe220935 exactC0/C1 replay≤1.66e−5L. GeodesicC0→C1insteadpartialproduct REJECTED(sameclips). FixedFINALshoulderC1insteadCURRENTshoulderimprovesbutstillREJECTEDpalmpen.055/.103/.171; wristsM.117/Z.175. No sourcepatchforthosecandidates. Mainnextcause provenSOURCE SPARSITY asabove. SourceMetaPalm alsoillegal, so removingReferenceEntryWristoverrideisnotfix. ExistingmetricswristTargetError measuresMETApalm, nottrueinput; useexpandedtrueinputCSV.
FirstsourceinteractionbracketI7~575–585,I15~770–780, stablekeys600/795NOTexactfirstphysicaltouch; skeletonpreviewnopublishedpalmskin/force. I15f750wristsstill.425/.306Loutside movingfast, notstationaryedge. Auditfast-timing/firsthand-source-contact-audit-20261109.md. Targetfirstobservedsource716isdefect, notauthenticsourcecontact.

## Assumptions Made
Allcaptureestimatedmarkers/propbounds retaineduncertainty; sourceboxTop isconservativecornerenvelope, notsurveyedhorizontalplane. Bodyretargetinterp/weightenvelopesexplicitlyhypotheses. Clavicle nativepositiontargets useminimalFromTo swing (originexact), fullclavicletwistNOTclaimed. Safety/physicsboundsunchanged.

## Potential Gotchas
Completedagents needfollowup_task, send_messagealonequeueswithoutwaking; causedstalls. KeepworkerthroughUnityverification. AllnewhelperlargeStateargsin/ref. Returning/boxingStateokay, NUnitgenericvalueoutargcrashes. Don'trerunextract.py overrichcanonicalJSON (dropsquats). exactsourceMP4=BVHframe*.008342 nearest30fps, GIFpercentWRONG. BoneRole onlyruntime,no bonenames. SourceShoulderprimitive(q)local=inv(ChestDelta)*CollarDelta inGLOBALbindframe.

## Environment State
### Tools/Services Used
Unitybatchsingleownerfast_pipeline; directshell+sourcegenerationinscratch; no computeruse required. CommitterMike autoidentityexpected,usercoauthorCodexprovided.
### Active Processes
Atlastmessageexpandedentryprobe220935 completed/released (PID82114finished); Native29/29 andactualTerrainonlyknownMhipscomplete. Verifyfast_pipelinebeforeanynewUnity. Runtimeauthorizednowimplement6stages, no newclavicleJob editsneeded. entry_hand_audit activeextractingArmPrelude. fast_reference_measurements dataresearchcomplete/read-onlyavailable. fast_tests native/ankle testsphasecompletedmayneedfollowup. hand_reference_audit walkingDONEverifiedmayneedfollowup.
### Environment Variables
ZZ_OUT,ZZ_FILM,ZZ_ENFORCE; ZZ_HAND_SKIN_PREVIEW muststaydisabledacceptance. UHPA_ROLL_TRACE_OUT fororiginaltelemetry; entryprobeoutputprefix scratchowned.

## Related Resources
- docs/uhpa/specs/climb.md (rootupdatedlatestmeasurements,uncommitted)
- scratchfast-film-roll-20261109-212456:24verified15fpsclips,6sheets+6sourcecomparisons+metrics (rootinspectedALL6actualsheets)
- scratchfast-timing/source-clavicle-localmotion-20261109.{json,cs.txt,md}:32sourceframes; exactoriginreconstruction1.6e−15L
- scratchfast-timing/source-foot-quaternions-20261109.* andsource-ankle-coordinates-20261109.*; exactsameM/frame0
- scratchtarget-trunk-observable-20261109.json/.py andfast-timing/independent-target-trunk-proof-20261109.json
- /private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/mantle-ref/runs/fast-full-edit-20261109-205657.xml:573/568,3physical+packetfixed+Terrainfixed
- /private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/mantle-ref/runs/fast-full-play-20261109-201706.xml:303/299,2mantle+knownCrawl+thennewTerrainnowfixed
- /private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/mantle-ref/runs/fast-isolated-edit-20261109-220430.xml:29/29nativebaseline
- https://github.com/rai-opensource/hold
- https://github.com/rai-opensource/hold/blob/f80b04d384d4ec8922c88deada878c88597a3cf9/LICENSE

## Latest verified stage — 23:01
Synthetic HumanoidTestRig (not showcase mannequin): raw FootKey and BODY hips continuous at RIGHTOff. Hands raises hip+.2545m before and afterOff, stretching both groundedlegs to~1.257. Immediately afterOff, FreeR inherits thatraisedhip and jumps sole+.25478m. Runtime investigating exactper-armnear/far/cap intervals; no liftoff/contact disabling accepted. Stageprobe5/5PASS is diagnostics plus strictcap/lowercontracts, NOT physical acceptance. Pipeline idle/exclusiveowner; nextprobe willbatch per-armunitcoefficients and actualZombieentryAddPose→Sample/capture transforms afterhelperSTABLE/rootauthorization. No other livejobs.
