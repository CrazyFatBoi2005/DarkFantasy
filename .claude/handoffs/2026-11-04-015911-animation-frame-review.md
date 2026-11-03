# Animation frame review

## Current State Summary
User requested several agents review animation frame-by-frame and improve it. Three focused reviewers plus navigator analyzed native clips, upper body, and procedural rhythm. Shipping proven arm model-space blend/filter correction only.

## Important Context
User accepted longer stride,0.3s walk/run blend and current stop/turn inertia. Preserve those. Concurrent wardrobe/equipment work is dirty in main; no scene/prefab/importer changes in this task. Herdr worktree codex/frame-animation-review based2f4de7a. Relevant canonical doc docs/game-design/gloom-sprout-integration.md, prior gait-momentum handoff has older inertia values; source current is authoritative.

## Work Completed
HybridLocomotionPose bakes six arm model-space rotations from pure walk/run at60Hz, mixes/filter orientations in model space, applies parent-first after other local bones. Compensating native~180deg local twists no longer become artificial wrist excursions through local smoothing/mixer. Native files retained. Tables cost about10KB/actor, startup evaluations only, no extra per-update graph evaluation/allocation.

## Decisions Made
Apply only evidence-supported fix. Keep planner/foot contacts and accepted inertia unchanged. Planner traces reveal halfcycle phase jumps; rejected unclamp worsens jumps and presentation filter risks foot-identity mismatch. Prototype kept under output/frame-review-hybrid/prototype, outside Assets. Do not promote without final hybrid contact/pose validation.

## Validation
Actual native Walking/Running frames60Hz and old/new clean hybrid sampler compared in isolated Unity, not full gameplay. Walking wrist max adjacent displacement8.459→2.554cm left,8.154→2.664cm right. Running practically unchanged;50/50 blend mildly improves. Runtime and Editor C# compiled with current ASCII reference (old response template needed current fog sources). Independent source review no confirmed P1/P2. Reports docs/validation/native-animation-frame-review.md, arm-animation-frame-comparison.md, gait-phase-frame-review.md. Pose sheets output/frame-review-native/walking-contact-sheet.png and running-contact-sheet.png are measured skeleton projections, not mesh/game screenshots.

## Immediate Next Steps
User checks in-game animation. If leg/phase snapping remains, capture final rig poses with planner foot identity/contact events before further phase edits. Do not replace native clips or lengthen every smoothing constant to hide decomposition flips.

## Blockers
None for arm fix; full gameplay acceptance remains with user. Planner phase issue deliberately unresolved.
