# Handoff: Watcher palms on the bench and wider knees

## Session Metadata
- Date: 2026-11-16, Asia/Almaty.
- Branch: codex/bench-palms-wide-knees, Herdr workspace wCM; base origin/main at 0b57cecf.
- Continues from [PR #53 co-op and bench work](2026-11-16-191349-coop-voice-traversal-bench.md).

## Current State Summary
The user requested that the seated Watcher place both palms on the bench and spread its knees a bit farther than the last pose. Free hands now target the actual seat-top height; palm orientation uses the same finger landmarks as the crawl. Wider stance and toe-out are part of the existing shared procedural pose.

## Important Context
Do not create a second bench or player prefab. The resized oak bench is already in FranksConveyor. This change uses its existing collider and lets the carry pose keep control of an occupied hand. The prior merge is on main; this follow-up is a separate PR. The user closed the two prior editors to free a validation slot. No test scene is needed to view the new pose.

## Critical Files
- [Shared seated pose](../../Assets/Game/Scripts/Locomotion/ProceduralRig.cs).
- [Existing bench interaction](../../Assets/Game/Scripts/FranksConveyor/FarmBenchSeat.cs).
- [Arm posing](../../Assets/Game/Scripts/Locomotion/ArmPoseClearance.cs) and [shared palm axes](../../Assets/Game/Scripts/Locomotion/CrawlHands.cs).

## Decisions Made
- Take the surface height directly from the existing bench collider and retain the prior pelvis offset.
- Position the wrists beside and a little behind the pelvis; lean the shoulders back enough to reach. Keep the fingers pointed forward along the boards, and leave occupied wrists to the carry layer.
- Change the existing seated stance to 2.65 times the bind width and toe-out to 27°, without adding a new input or changing the bench dimensions.

## Validation Performed
Unity Play Mode on the farm: sitting and standing again passed. Knee spacing grew from 0.377 to 0.487 m. Both wrist and middle knuckle joint centres were over the board and 0.035–0.036 m above its surface, with curled fingers visually meeting the boards. The prior screenshot comes from the merged stance review, using the same camera pose. The test did not use a second client or a held item.

## Immediate Next Steps
1. Review the before/after bench stills. In the next live co-op pass, check the pose from another client and with a held item.
2. Leave this branch for review; merge only when authorized. After merge, verify origin/main and preserve local Unity-generated files before normal Herdr cleanup.
