# Meshy hybrid locomotion implementation plan

**Goal:** Combine imported walk/run animation with procedural terrain support.
**Architecture:** The rig orchestrator samples a cached authored base before pelvis, leg IK and additive body springs. Foot placement and character movement remain procedural/controller driven.
**Tech stack:** Unity humanoid Playables and existing FootPlanner/TwoBoneIk/SpringChain.

- [x] Add HybridLocomotionPose: manual graph, aligned cycles, speed blend, cached pose clock sampling, no root translation.
- [x] Integrate with ProceduralRig; preserve authored knee/foot style while enforcing support contacts.
- [x] Make springs optionally additive over a fresh authored base; preserve existing callers.
- [x] Track actual step side after emergency replants.
- [x] Wire prefab/test scene and setup tools; loop Walking/Running source clips.
- [x] Review accumulation, phase, root-motion and graph lifecycle behavior; compile runtime/editor sources.
- [ ] User manual acceptance on slopes/stairs, sprint transitions, carry and knockdown/recovery.

Design and validation limits: docs/game-design/hybrid-locomotion.md.
