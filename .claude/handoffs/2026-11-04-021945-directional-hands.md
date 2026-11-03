# Natural directional hands

## Current State Summary
Implemented natural side/back arm pose after user reported forward-facing palms. Two frame reviewers and independent source acceptance reviewer contributed; shipping small Hybrid/ProceduralRig changes.

## Important Context
Preserve long stride,0.3s blend, accepted inertia, previous model-space arm fix. Main has unrelated wardrobe/equipment changes; no scene/prefab/importer touched here. Herdr branch codex/natural-directional-hands. Previous canonical context docs/game-design/gloom-sprout-integration.md and animation-frame-review handoff. Planner phase issue remains deliberately unresolved.

## Work Completed
Hybrid separates ArmWeight(speed/grounded) from forward-only Weight(torso/legs). Samples native clean arm tables while strafing/backtracking, preserving relaxed elbow/palm orientation. ProceduralRig subtracts neutral stance-width vector from shoulder swing signal, smoothly reverses supplemental swing through backward diagonals, fades supplement by ArmWeight. Original torso/head spring gaitAmount retained after review; no global suppression from ArmWeight.

## Decisions Made
Reuse native natural hand orientation rather than hardcoded local wrist90deg. Do not force direction-specific leg clips or change foot targets. Keep carry/inertia/clearance after clean base and no added perframe graph evals/allocations.

## Validation
Actual60Hz clean sampler before/after: side/back palm plane changes from forwardish absZ~.99 to native lateral absX.88/.81; fingers down.53/.52→.84/.92; wrist max2.37cm/frame. Forward walk/run exactly unchanged; settled idle no accumulation. Actual8planner600frame traces show removed stance bias and no change forward/back foot driver. Runtime/Editor compiled, independent source review no confirmed P1/P2. Reports docs/validation/directional-palm-frame-review.md and directional-arm-motion-review.md. Artifacts output/palm-pose-review and output/directional-motion-review. Full gameplay/final mesh/carry/IK not tested.

## Immediate Next Steps
User visually checks side/back/diagonal walk/run, palms/elbows and transitions with/without held objects. If needed tune using final rig frames rather than independent wrist Euler offsets.

## Blockers
None; game visual acceptance remains with user.
