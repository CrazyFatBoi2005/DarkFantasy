# Hybrid frame review — 2026-11-04

Read-only production review, deterministic isolated Unity60Hz public FootPlanner probe and actual native Walking/Running pose CSV. No full gameplay test.

## Confirmed planner presentation phase discontinuity

Probe uses actual neutral Gloom metrics measured by native reviewer, serialized stride factors0.98/1.1, source movement speed scaled0.7×cadence2.6/4.5, PlantBias0.14/stride, crossMargin0.2/0.15, swingDuty0.7, ceiling0.6, flat floor, wrongness0/1. Runs1200frames, excludes first60frames from maxima.

All8cases show up to0.5-cycle AuthoredGaitPhase jumps. Example stride0.98/walk2.6/wrong0:50 jumps above0.12cycles over1139frames,1089 stalled frames. Running same rig/wrong1:120 jumps,927stalls. CSV contains per-frame phase/step/bank/swing flags; before/result.txt lists all cases. Foot world targets are updated by separate continuous swing so source clip pose can stall/jump even while feet continue smoothly.

The simple fix of removing Clamp01 from fraction is REJECTED: it removes stalls but increases large jumps (walk50→115, run wrong085→191), maximum still≈0.47cycles. All planner step indices/banks/swing flags remain identical, so this is presentation discontinuity. Emergency replants may increment actual foot identity without consuming the ordinary bank; identity correction intentionally introduces halfcycle changes. A safe improvement should inertialize displayed source phase/pose across these corrections while leaving planner foot targets/timing intact. Do not unconditionally free-run phase or remove foot identity correction.

## Knee pole threshold

ApplyLeg has a hard switch at dot(authoredPole,facing)>0.2; crossing changes bend direction by potentially78degrees. Actual native60Hz frames do not cross: Walking left/right minima0.774/0.712; Running0.20523/0.37213. Running left is close, but there is no confirmed current native-frame knee pop at this boundary. A continuous weighting is preventative only unless full hybrid capture shows crossing.

## Toe roll endpoint

Swing toe-roll blend uses sin(pi*progress), with nonzero first derivative at lift/landing. Even with smooth foot position it can give angular velocity onset/stop. Squared sine envelope retains peak and endpoint0 with zero derivative, a small source-supported contact refinement. No measured final foot-yaw artifact is claimed.

## Upper-body smoothing

Only upper bones are filtered0.09s; legs sample immediately before IK. Large phase jumps can thus present different timing in arms vs knee poles. Avoid solving by simply extending global filter further: it adds phase lag to normal arm swings. Native reviewer found an actual179degree RightLowerArm axial discontinuity in Walking, despite smooth wrist translation; this is a separate actual source defect and should be corrected at sampling/import level.

## Artifacts

probe/Assets/Editor/Probe.cs is reproducible actual-metrics public planner harness. before/*.csv baseline; probe/*.csv rejected unclamped candidate. These outputs are disposable and uncommitted. Production source unchanged by this review.
