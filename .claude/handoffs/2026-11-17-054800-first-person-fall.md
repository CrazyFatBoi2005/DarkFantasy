# Handoff: First-person falls and radial streaks

Continues from [Watcher fall feedback prototype](./2026-11-17-051000-watcher-fall-feedback.md). The old automatic ragdoll and observer camera design is superseded.

## Current State Summary

PR #73 changes Frank's Conveyor to keep first-person view and control at all fall speeds. It fixes missing streaks on the left and right: the GUI used to clip those rectangles before rotation. The PR targets main and remains in draft for review.

## Important Context

Keep the existing warning at 7 m/s downward and full effect at 12 m/s, which is now solely an effect threshold. Keep uncapped acceleration, +5° FOV, mild shake, all four edges, and a clear centre. Ash death, skull return and party rollback still occur in their existing hazards. Ragdoll for other causes is outside this change.

## Work Completed

Removed the fall-only ragdoll entry, networking, recovery and observer camera. Repositioned each streak rectangle before rotating it, with independent phased lanes per edge. Updated the fall and audio briefs. Added a prefab regression check for control, FOV and landing at high speed. The editor glide diagnostic skips actors in the air so an ordinary fast fall no longer reports frozen feet.

## Decisions Made

User requested no loss of control or camera pullback during a fall. Direction comes from rays radiating outward, while the visible effect belongs only to the edges. Existing movement and the return system are the sources of truth.

## Critical Files

- Assets/Game/Scripts/Locomotion/PlayerRagdoll.Fall.cs
- Assets/Game/Editor/Tests/WatcherClipLocomotionTests.cs
- Assets/Game/Editor/GlideBlackBox.cs
- docs/game-design/fall-feedback.md
- docs/testing/watcher-fall-feedback/README.md

## Validation Performed

Captured the live Conveyor in a solo session: four edges visible and the first-person camera active at 16.17 m/s downward. Verified shake/FOV and acceleration in targeted Unity tests. Verified ray placement and visibility throughout the cycle at six aspect ratios. The short clip is output/watcher-fall-feedback/radial-first-person.mp4 in the root checkout.

## Blockers and Open Questions

No remote owner or standalone build run. The visual prototype awaits review; no merge has been requested.

## Immediate Next Steps

Review the clip or run the branch's Conveyor scene locally. If a merge is approved, verify main and remove the PR worktree after preserving untracked local evidence.
