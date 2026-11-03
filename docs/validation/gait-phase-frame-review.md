# Gait phase frame review — 2026-11-04

## Scope and evidence

Read-only production review plus deterministic isolated Unity60Hz public FootPlanner runs. Actual neutral Gloom rig metrics measured by the native-frame reviewer: Height1.7000002, LegLength0.4932438, Thigh0.2190022, Shin0.1519703, StanceWidth0.2481138, AnkleHeight0.1030890, HipToJointDrop0.04211092. Eight20-second traces combine current rig stride factors0.98/1.1, cadences2.6/4.5, wrongness0/1; flat floor, current0.14m forward plant and cross-margin settings. First60frames excluded from aggregate maxima. This is a public planner harness, not final game-pose/contact acceptance.

## Confirmed issue, not fixed

AuthoredGaitPhase can stall and jump by0.5cycle during deferred/emergency replants. Example0.98/walk2.6/wrong0:50jumps above0.12cycle and1089 stalled frames in1139measuredframes; run4.5/wrong1:120jumps and927stalls. Foot swing targets continue through their separate continuous swing. Deferred distance banking and actual-foot-identity corrections participate in the presentation rephase; do not remove identity tracking blindly.

## Rejected changes

Removing Clamp01 from the presentation fraction leaves planner step/bank/swing outputs identical, but increases large phase jumps: walk50→115, run/wrong085→191. Maximum remains roughly0.47cycle. Not applied to production.

A presentation-only GaitPosePhase prototype absorbs jumps above0.12cycle into a circular correction, then critically damps that correction. Slow variant reduces maximum shown delta from0.5 to0.03–0.122cycle, but mean phase discrepancy from raw remains0.183–0.243cycle and a halfcycle error needs0.483s to settle below0.01cycle. Faster variant reduces maximum to0.059–0.140cycle, mean discrepancy0.099–0.200cycle, settling0.217s. Ordinary continuous input has exactly zero phase lag. Nevertheless these phase discrepancies can oppose actual foot identity; no full hybrid pose/contact metric demonstrated a net visual win. Prototype is NOT shipped; retained only in output/frame-review-hybrid/prototype.

## Other findings

Actual native60Hz knee-pole direction never crosses the current hard dot>0.2 threshold: Walking minima left/right0.774/0.712, Running0.20523/0.37213. The hard branch is a potential discontinuity, especially close on Running left, but no current native crossing was observed. No production knee change recommended from this evidence alone.

Swing toe-roll uses sin(pi*p), whose derivative is nonzero at contact; squared sine is a possible angular-contact refinement but has no final-pose acceptance here.

## Follow-up

Capture final hybrid bone poses together with planner foot events and source phase, including delayed and same-foot replants. Evaluate seam continuity, knee velocities and source/contact identity before selecting a phase repair. Preserve accepted longer stride,0.3s tempo blend and stop/turn inertia.

Disposable reproduction artifacts: output/frame-review-hybrid/probe/Assets/Editor/Probe.cs and Compare.cs; before/*.csv baseline; probe/comparison*.txt variants. No production runtime source changed by this review.
