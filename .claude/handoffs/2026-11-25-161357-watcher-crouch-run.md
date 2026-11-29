# Handoff: Watcher crouch movement and two-handed carry

## Session Metadata

- 2026-11-25, Asia/Almaty. Herdr checkout `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-watcher-crouch-run`.
- Branch `codex/watcher-crouch-run`, based on `main` at `6cf53f0a5`. [Draft PR #110](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/110).

## Current State Summary

The player’s Ctrl movement uses bent-knee, foot-supported steps. A Watcher with heavy-carry permission can pick up a two-handed item in the crouch and keep it through entry, movement and exit. The change uses the common Watcher runtime and is pushed for review.

## Architecture Overview

`StealthTarget` routes player input and forced posture requests to `CrawlCapsule`. The capsule reports the posture the body actually occupies after clearance checks. `NetPlayer` sends that posture to observers. UHPA owns the grounded pose, with a crouch offset before leg IK and hand occupancy preserved for the carry layers. The legacy rig provides the low posture while UHPA cannot own the pose.

## Important Context

Injury and the scripted Conveyor window sill still use the existing crawling path. When crouching under a beam, ordinary long foot rays could detect the top as the floor and lift the skeleton through it. The crouch path now shortens the downward terrain probes and sole probes to start below the overhang.

## Critical Files

| File | Purpose |
| --- | --- |
| Assets/Game/Prefabs/Player.prefab | Shared player source |
| Assets/Game/Scripts/Stealth/CrawlCapsule.cs | Collider height and clearance per posture |
| Assets/Game/Scripts/Locomotion/WatcherUhpaLocomotion.cs | Pose dispatch, probe limit and traversal gating |
| Assets/Game/Scripts/Locomotion/WatcherStyleMotionSource.cs | Crouch pose, bent elbows and planted-foot integration |
| Assets/Game/Scripts/Items/TwoHandCarry.cs | Two grip targets and shoulder-relative carry clearance |
| Assets/Game/Editor/Tests/WatcherCrouchTests.cs | Pickup, movement, roof and peer verification |

## Files Modified

The integration changes the movement and pose sources, camera, item eligibility and carry anchor, network posture, HUD state and tutorial clearance calculation. Canonical rules are in [stealth.md](../../docs/game-design/stealth.md) and [heavy-carry.md](../../docs/game-design/heavy-carry.md).

## Decisions Made

Initial crouch speed is 75% of the scene's normal walk speed for all hand occupancies. The crouch capsule is 65% of the standing height. The older 50% collider is used by the dedicated crawl.

## Assumptions Made

The game-wide request applies to the common player implementation. The exact speed and stance are initial tuning values.

## Potential Gotchas

Testing uses the editor version in ProjectSettings. Count Unity editors machine-wide before launching another. The production Conveyor scene starts at a lobby until a solo host or multiplayer game is launched.

## Validation

Unity 6000.5.10f1 confirmed crouched pickup, forward movement at the configured speed, both handles on the hands, and clearance and recovery under the beam in ReadablePixelLab. The in-process host and guest both observed the other player's crouch pose. The targeted run and focused peer rerun account for 69 of 71 passing checks. Two old palm-contact checks reproduce their 39.6 mm and 68.7 mm errors on baseline `6cf53f0a5`. Two-peer heavy-item transport and remote standing after release were outside the passing peer test.

The shipped Frank’s Conveyor scene measured 3.07 m/s both empty-handed and carrying the crate. The old crawl ran at about 0.9 m/s on the matched road. Three before-and-after pairs are embedded in PR #110. GitHub generated six image elements and served all six original JPEGs through its authenticated media endpoint.

The working tree can contain untracked output from editor startup. Tracked editor reserialization of unrelated assets was excluded from the PR.

## Carry pose revision

User review found that the crate sat too close to the skull and the arms were too bent. The crouched box pose now targets up to 86% shoulder-to-wrist extension, with the elbows directed down and the crate below the skull and jaw. Both measured arm lengths constrain its forward placement. In the matched 87-frame Conveyor recording the smallest vertical head gap was 4.48 cm and both wrists stayed on their grip targets. The focused Unity run passed 10/10, including crouched pickup and grip, the low roof, posture replication, and the standing carry checks. PR #110 shows the matched images. The comparison video is in the local visualization folder for the chat.

## Walking pace and interaction tuning

The player walk multiplier is 0.90 and applies to walking and crouch-derived speed. The shared item pickup reach is 1.25 times the previous measured or fallback reach. Direct aim has priority, then a padded sphere cast uses a 0.25 m default radius. Visibility and distance checks use the collider's actual hit point at selection and at the end of the pickup animation. Regular Conveyor interactions use a 2.70 m default.

In Conveyor Play Mode, the walk speed setting was 4.093 → 3.683 m/s. The same 1.50 s input covered 5.637 → 5.124 m. Item reach measured 1.700 → 2.125 m. A 12 cm item at 1.85 m forward and 0.24 m off-axis was picked up through the normal action with the new settings. 39 focused pickup, carry and movement checks and 17 Conveyor checks passed, including rejection when an obstruction appears during reach.

## Immediate Next Steps

1. Open PR #110 for the Unity results and the matched Conveyor images.
2. Review the crouch pose and speed in the PR. Merge only with the user's authorization.
3. After a verified merge, remove this Herdr workspace and its local branch when it is clean and idle.
