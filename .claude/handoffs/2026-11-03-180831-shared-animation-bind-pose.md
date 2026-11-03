# Handoff: shared animation bind pose and visible patrol

## Current State Summary

User reported inverted get-up (back to floor instead of belly) and could not find patrol. Fixed import rest basis for all15 native clips, restored base prefab bind locals, moved patrol to a dedicated platform in front of spawn with a gait marker. Herdr branch codex/recovery-facing-patrol-visibility.

## Important Context

Previous imports used each FBX model's first animated Transform pose as avatar rest, so prone start became neutral and upright end became belly-up. This is import/reference-pose error, not a request to rotate all clips 180 degrees. Keep native weights/fingers/topology and existing procedural IK, look, ragdoll and timing. Main has unrelated dirty PortalFloor/HeldItem/packages/settings/design changes; preserve them. User leaves long/manual gameplay tests to themselves.

## Work Completed

GloomSproutMotionSetup.BuildBindSkeleton derives native rest-world matrices from rendererWorld * inverse(bindpose), converts parent-relative, propagates unweighted helpers using parent-bind * original localTRS. ConfigureImports uses that same skeleton for all15 clips, with root name adapted. Source .meta skeletons updated from the Unity-verified canonical result. GloomSproutSetup.BuildBase restores native bind locals; persistent GloomSprout.prefab updated without changing mesh/weights. Added source-pose regression to GloomSproutTests.

Patrol now on Patrol_Platform_Walk_Run directly ahead of spawn: platform(-1,.15,-8.2),size(8,.3,3), route(-4,.32,-8.2) to(2,.32,-8.2). Original Sprint_Runway preserved. PlatformPatrol displays current gait/90-degree turn marker. Existing half-pass walk/run transition and facing turns unchanged.

## Decisions Made

Use actual skin bind pose as one canonical native avatar reference. Do not treat each animated start as reference, flip root blindly, replace source weights or alter gameplay recovery duration. Unweighted end bones retain local offsets, not stale world-space positions from animated parents. Move patrol into initial view and label it rather than requiring user to find far corner.

## Validation Performed

Isolated minimal Unity project under output/orientation-probe samples4 native clips without entering game Play. Before: Stand_Up2 ends torsoFront.y +.983 and hips.y1.468. Shared bind after: starts front.y-.958, ends+.049 and hips.y.495. Confirmed same result on actual copied edited GloomSprout.prefab. Report docs/validation/gloom-animation-orientation.txt. Runtime/editor compile via Unity bundled Roslyn passed, existing deprecations only. Scene IDs unique. Source review found no P1/P2 issue. New NUnit regression compiled, not run. No full ragdoll/visual gameplay acceptance; user owns that.

## Immediate Next Steps

1. User reopens saved DarkFantasy_Test outside Play, allows all changed animation imports to finish, then starts Play.
2. Check prone get-up after cannon impact and general walk/run appearance.
3. Patrol platform is ahead of default spawn, with SHAG/BEG/turn labels above actor. Verify complete route and terrain support manually.

## Blockers And Open Questions

No implementation blocker. Stand_Up4 has its own authored sideways/leaning pose; do not confuse it with arbitrary root inversion. Source pose check validates bind correction, not every recovery blend frame. Current native Editor UI cannot reliably be clicked via CUA; no forced reload of unsaved scenes performed. Prior patrol handoff coordinates on far Sprint_Runway are superseded.
