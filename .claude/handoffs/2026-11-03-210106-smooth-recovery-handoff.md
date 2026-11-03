# Smooth locomotion and recovery heading

## Current State Summary
Implemented smoother foot contact and recovery heading compensation. Ready for manual game acceptance after integration into main checkout.

## Important Context
User asks even smoother arms/legs and no abrupt turn after standing. Keep manual gameplay checks with user. Continues from 2026-11-03-195332-continuous-locomotion.md. Concurrent scene moves are preserved: Assets/Game/Scenes/Tests/DarkFantasy_Test.unity. Preserve unrelated dirty main files including HeldItem, PortalFloor and package settings.

## Work Completed
StepArc.SampleSmooth uses quintic travel and cubic bell lift, zero contact velocity/acceleration; live FootPlanner only. Body smoothing0.09s explicit on NetPlayer and four scene rigs. ZombieRecovery measures native end torso yaw against sampled neutral, absorbs heading in NPC host and counterrotates model; owner host seeded from recovery camera view. Head input remains available while rising, host stays fixed.

## Decisions Made
Use native final pose heading instead of rapid final unwinding. Only direct-child model roots compensated; current Gloom models satisfy this. Autopilot takes NPC path because recovery look is unavailable there. No new design decision.

## Validation
Runtime and Editor C# compiled using bundled Roslyn; only existing obsolete warnings. Isolated Unity probe actual prefab/clips: Stand_Up4 old yaw−85.48deg, corrected idle blend maximum0.70deg; Stand_Up2−2.33deg, corrected0deg. Probe output under output/handoff-probe is disposable and not committed. Independent reviewer no confirmed P1/P2. Full gameplay not tested. Canonical details: docs/game-design/gloom-sprout-integration.md.

## Immediate Next Steps
Reopen saved test scene and manually inspect walk/run, foot contact, head look during rise, and final heading after repeated knockdowns. Tune only against actual observed remaining defect.

## Blockers
None. Manual visual acceptance remains with user.
