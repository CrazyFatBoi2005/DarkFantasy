# Handoff: continuous locomotion

## Current State Summary

User said previous arm smoothing did not fix severe arm/leg jerks. Found actual remaining quantization: actor poseFps12/18 and independent four-cell swing grid. Changed current actors and defaults to live poseFps0 and bypassed the swing grid in live mode. Herdr codex/continuous-locomotion.

## Important Context

Previous clean-base smoothing, arm clearance and native shared bind-pose fixes remain. User prioritizes smooth animation now; prior stepped PSX pose-clock settings are superseded for current actors. Keep procedural foot support/IK, root movement and game controls. Preserve unrelated dirty main HeldItem/PortalFloor/settings/packages/design work. Long/manual gameplay tests remain user-owned.

## Work Completed

FootPlanner has ContinuousSwing; AdvanceSwing uses actual SwingProgress when true and preserves old four cells when false. ProceduralRig selects it when poseFps<=0. Default poseFps now0. NetPlayer and four explicit DarkFantasy_Test rigs set0, so their existing shared pose clock samples animation, hips and foot targets each frame. Added LiveFootSwingPublishesMoreThanFourArcPoses regression and canonical notes in docs/game-design/gloom-sprout-integration.md.

## Decisions Made

Remove source quantization instead of adding another arm-only filter. Stance feet remain fixed world contacts and swing still follows the terrain-aware arc. Legacy stepped mode is opt-in via positive poseFps. Continuous swing does not add per-sample ground probes; authored graph evaluation now follows live clock as requested.

## Validation Performed

Minimal isolated Unity mathematical-planner probe at60Hz passed: old mode4 distinct positions per swing, live26. Probe project output/live-gait-probe, result.txt; LIVE_GAIT_CHECK_PASSED. This is not gameplay/render acceptance. Runtime/Editor sources compile using bundled Roslyn and current refs with existing warnings. New regression compiled; equivalent public planner loop executed in probe, NUnit not run. No long game session or graphics test.

## Immediate Next Steps

1. User reopens saved DarkFantasy_Test outside Play to load poseFps0 on existing objects, then starts Play.
2. Assess near-platform patrol for smooth hands and feet through both gaits and turns.
3. If further jerks remain, measure phase/pose discontinuities or actual frame pacing rather than reapplying arm-only damping.

## Blockers And Open Questions

No blocker. Source probe proves grid removal, not final subjective quality or runtime performance. Continuous graph sampling has higher evaluation frequency than old clock. Positive poseFps intentionally restores legacy stepped behavior. Prior handoff claims retaining current stepped clock are superseded by this user-directed fix.
