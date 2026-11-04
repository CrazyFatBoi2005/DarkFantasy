# Relaxed idle arms

## Current State Summary
User accepted side running then clarified idle defect is arms/elbows/palms. Implemented relaxed native standing arm reference and consistent recovery idle. Changes uncommitted; no commit/push/merge authorized under new project feature-review rules.

## Important Context
New AGENTS requires automatic feature-review-and-fix on acceptance. Skill read and applied to accepted lateral gait: no new confirmed in-scope defects, prior source/frame checks retained. Preserve side gait, long stride,0.3s transition and inertia. Main has extensive unrelated dirty equipment/wardrobe/fog/UI work; only explicit locomotion/test/docs files changed here. Worktree codex/relaxed-idle-arms.

## Work Completed
HybridLocomotionPose captures relaxed idle arm targets from pure native Walking bake, selecting coherent upper/lower/hand orientations by hanging wrist/soft elbow/lateral palm. Grounded idle uses target; moving tables unchanged. Rig exposes idleElbowDegrees preference. Recovery idle sampler now uses authored clean base with immediate idle/filter and clears residual momentum, standing arms consistent. Added focused GloomSproutTests regression.

## Decisions Made
Fix requested arms only, preserve body/legs. Prefer native model-space arm orientation over arbitrary wrist Euler angles or old Mixamo zombie idle. Selection only during existing constructor bake, no extra perframe graph samples/allocations.

## Validation
Isolated real Gloom60Hz sampler: palm lateral absX.103/.032→.969/.941, fingersdown.526/.516→.985/.923; actual selected elbows~37degrees. All moving pose components unchanged within1.5e−6. Immediate standing vs settled idle≤1.1e−5. Runtime/Editor C# compile with existing obsolete warnings. Regression compiled, NUnit not executed; equivalent geometry measured by probe. No full game/carry/clearance/complete recovery check. Canonical docs/game-design/gloom-sprout-integration.md; detailed docs/validation/relaxed-idle-arm-review.md; output/idle-arm-probe.

## Immediate Next Steps
Manually inspect standing arms and stop-to-idle/recovery transitions in test scene, including held item. User acceptance triggers automatic review workflow; avoid rerunning completed review for unchanged acknowledged side gait. Keep changes uncommitted unless explicitly authorized.

## Blockers
None. Subjective full-game pose acceptance remains with user.
