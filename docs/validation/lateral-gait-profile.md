# Lateral foot gait profile — 2026-11-04

## Accepted behavior and implementation

The user approved a separate side gait: lead foot opens the step, following foot gathers without crossing. `FootPlanner.LateralWeight` defaults to0 and is supplied by ProceduralRig's smoothed directional profile. All existing forward/back code paths remain unchanged when the weight is0.

When the profile becomes dominant, the next step is led by the foot on the travel side, only while both feet are planted; an active swing is never reordered or repositioned. Side steps wait for a planted support but do not use the fore/aft torso-cross gate. The following foot targets one stance width behind the leading support instead of another full future travel lead. Desired and fallback probe points are bounded to preserve at least0.65stance-width left/right separation at full lateral weight. Correction is blended before the existing surface probe and swing arc; current foot positions are never directly teleported by entering the profile. Emergency replants use the same constrained target path. Terrain probing, drop limits, normal handling, swing timing and generic reach handling are retained.

## Actual frame validation

The actual updated FootPlanner source was run in an isolated Unity6000.5.10f1 project with measured Gloom proportions (LegLength0.493244m, stance width0.248114m), current stride0.98, continuous swing, wrongness1, flat floor. Four directions × walk/run cadences2.6/4.5,600frames at60Hz; first61frames excluded from steady statistics. Baseline has LateralWeight0, after has1only for side directions. Each CSV records exact foot positions, swing states, step index and lateral separation. This is actual planner output, not a rendered mesh or full gameplay run.

| Case | Crossed frames before→after | Crossed landings before→after | Min gap after | Max adjacent foot-target motion before→after |
|---|---:|---:|---:|---:|
| Right walk |155→0|13/26→0/36|0.248m|0.137→0.105m|
| Right run |154→0|22/44→0/64|0.248m|0.235→0.180m|
| Left walk |128→0|13/25→0/41|0.248m|0.137→0.105m|
| Left run |120→0|21/43→0/71|0.248m|0.235→0.174m|

First swinging foot is now right for right travel and left for left travel. Maximum horizontal hip-anchor-to-target reach is not increased: right walk0.380→0.343m, right run0.378→0.377m, left run0.378→0.378m. Forward and back traces are bit-identical before/after, including target positions, states, step indices and frame motions.

Four720frame running fixtures exercise forward→side entry, right→left reversal through forward,45°diagonal entry, and125°back-diagonal entry, with the same directional weight and smooth backward profile supplied by the parent. All four have zero crossed frames. Full side entry minimum gap0.248m; reversal minimum0.183m;45°diagonal minimum0.035m; back-diagonal minimum0.229m. All report zero crossings while fully lateral. No active foot position is reset by profile switching.

## Evidence and limits

Reproduction project and complete CSVs: `output/lateral-gait-profile/probe/`; `Assets/Editor/Probe.cs` and `summary.txt` define scenarios/results. Run the isolated project with `-executeMethod Probe.Run`; success marker `LATERAL_GAIT_REVIEW_DONE`.

Side gait now has more lead/gather steps at the same speed (run70–79steps/10s vs48–49before). That is an intentional noncrossing shuffle, not a claim of final visual cadence tuning. Some source target movements remain sizable on high-speed frames; final IK/mesh behavior and subjective naturalness are not tested here. Surface probe logic is preserved but slopes, ledges, network correction, root teleports, carry, final pelvis/IK and complete visual acceptance were not exercised by this flat-floor probe. Parent separately owns arms/torso and source compilation.

A cadence-only0.75distance-accumulation experiment was rejected: run step counts changed little (left79→76/10s) while maximum horizontal target reach increased about0.378→0.386m. Final production keeps original physical cadence input; visual cadence remains an explicit manual acceptance item.
