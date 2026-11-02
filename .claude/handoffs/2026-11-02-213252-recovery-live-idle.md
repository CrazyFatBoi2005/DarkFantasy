# Handoff: Recovery returns to live standing idle

## Current State Summary
User reported continued hunched/squeezed get-up idle. Replaced inadequate self-sampling verification with actual standing-before/after regression. Fixed controller/rig handoff, settled foot plants and stale motion sensors. Tests pass; ready for original-checkout integration.

## Important Context
Herdr branch codex/recovery-live-idle. Preserve unrelated original checkout PortalFloor, package/settings and class-design edits. User expects existing normal stationary pose after get-up. Do not claim every foot angle must match: a different foot can lead after falling. Match standing body height/upper posture and avoid extra knee flexion. Current manual gaze during rising must remain intact; down phase still locks input.

## Decisions Made
1. Establish CharacterController ground contact before re-enabling rig, preventing false airborne/landing pose.
2. Place root from CapsuleGround offset plus2mm clearance, replacing25mm universal lift.
3. Cache settled standing plants in body-relative ground frame and restore them at new placement/heading; avoid regenerating stance from old walking plant bias.
4. Reset horizontal/vertical motion, landing and yaw sensor history after recovery without resetting look angles; suppress the first synthetic acceleration/yaw sample.
5. Serialize rest/plant caches across script reload and rebuild source/probe while rig is disabled.

## Work Completed
ProceduralRig standing plant cache/sampling persistence; FootPlanner.RestoreStandingPlants; PlayerZombieMover.ResetMotionAfterRecovery; ZombieRagdoll contact/sensor restore ordering; ZombieRecovery capsule-ground placement. New RecoveryLiveIdleTests measures actual pre/post body posture and knee bending; RecoveryIdlePoseTests simulates lost source/probe; placement test matches capsule-ground convention.

## Critical Files
- Assets/Game/Scripts/Locomotion/ProceduralRig.cs
- Assets/Game/Scripts/Locomotion/FootPlanner.cs
- Assets/Game/Scripts/Locomotion/PlayerZombieMover.cs
- Assets/Game/Scripts/Locomotion/ZombieRagdoll.cs
- Assets/Game/Scripts/Locomotion/ZombieRecovery.cs
- Assets/Game/Editor/Tests/RecoveryLiveIdleTests.cs
- Assets/Game/Editor/Tests/RecoveryIdlePoseTests.cs
- Assets/Game/Editor/Tests/ZombieRecoveryTests.cs

## Validation
/tmp/live-idle-final.xml13/13 targeted Metal tests passed, including repeated physical hits, look handoff and standing reference. /tmp/live-idle-locomotion.xml96 passed,2 graphics-dependent skipped with no graphics device. /tmp/live-idle-reload.xml3/3 affected tests passed after final persistence changes. Real standing reference at60Hz on flat floor: head height1.055658m before/after, upper-body angle error0degrees, height difference3.35e-8m, maximum knee bend54.06degrees before and25.08after. Replanted feet differ legitimately. Sparse external recovery frames inspected; multiplayer not tested.

## Immediate Next Steps
1. Restart Play in DarkFantasy_Test and compare settled stance after a cannon hit with ordinary idle.
2. If further visual discrepancy is reported, capture that scene/actor and measure actual body/foot landmarks; do not rely only on recovery-state completion tests.
3. Continue known separate anatomical head/controller overlap issue only within requested scope.

## Potential Gotchas
An uncapped headless Editor gives very small motion steps and unstable reference contact; the pose comparison uses deterministic60Hz. New test creates an isolated flat floor and discards it on exit. Caches are hidden serialized runtime facts, not new artist pose parameters. Do not overwrite unrelated dirty original files. Prior handoffs' successful tests did not prove equality to the real idle and remain historical.

## Related Resources
Continues from .claude/handoffs/2026-11-02-203742-recovery-player-look.md. See docs/stone-knockdown.md and docs/game-design/head-impact-gameplay.md.
