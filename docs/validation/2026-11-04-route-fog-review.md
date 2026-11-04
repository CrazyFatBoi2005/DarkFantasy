# Approved fog feature — automatic review

Scope: approved route fog, independent per-camera state, editor authoring/lifecycle, transparent emitter and trajectory integration, hot path and regression coverage. Routine fixes authorized by project AGENTS.md and feature-review-and-fix skill. No commit/push/branch merge performed in this review.

## Confirmed issues and fixes

- Route corridor edge: continuity selection could replace an inside projection (0.09 m inside a 0.1 m corridor) with a nearby sampled endpoint at 0.114 m, falsely reporting departure. Limit continuity candidates to the actual corridor. FogState values and interpolation tuning are unchanged.
- Preview/prefab isolation: ExecuteAlways registered preview-scene FogRoute and FogController instances globally. A preview controller with density .9 replaced the world controller's .2, and a preview route was selected by a world observer. Exclude preview/invalid scenes from registration and route-registry restoration. Ordinary game-scene registration remains covered.

Projection now reads total cached path length once per query, rather than rechecking the transform/sample cache inside each segment loop. This is a static removal of redundant work, not a measured frame-time claim. No render-pass or shader tuning changes.

## Evidence

Before fixes: all three focused regressions failed with the original implementation. Report output/route-fog/review-before.xml.
After fixes: 76 total / 76 passed / 0 failed in scoped EditMode suite (FogRouteTests; FogRenderTests; Ascii), including actual graphics tests. Report output/route-fog/review-after.xml. No C# or shader errors in the run. Final-ASCII particle linear-light signals remain 26.45/24.37 against wall/sky, trajectory near/far signal remains123.13/3.33. Existing occlusion, reversal, off-route freeze, priority and per-camera checks pass.

No new standalone build or GPU profiling was run for this review. Prior standalone motion/resolution/toggle evidence remains in output/route-fog/runtime; the new boundary case is validated by the focused geometry test and preview isolation by real Unity preview scenes. No remaining confirmed in-scope findings after final diff review. Main unrelated work preserved; fixes left as local edits.
