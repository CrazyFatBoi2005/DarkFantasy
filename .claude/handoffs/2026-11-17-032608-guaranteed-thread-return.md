# Handoff: guaranteed thread return reserve

## Current State Summary

The user corrected the return explainer: ordinary landing areas can be unavailable because they have not been visited or were closed by level rules. A full landing area and a message instead of return must not be player-facing outcomes. The visualization and accepted authoring rule were updated. The user then approved implementation in Frank’s Conveyor: explicit return reserves and a full checkpoint rewind when the last living player dies. The user clarified the rule applies to any group size, including solo.

## Important Context

For each reachable route phase, guarantee an already accessible protected reserve with enough distinct positions for the full party and an exit into the current route. Switch to the next reserve before disabling the old one. Do not allow movable items or temporary obstructions to exhaust the reserve. The rule applies to the arrival coast and lower bunker first, and future locations.

## Work Completed

Updated the interactive explainer to show unvisited, rules-closed, previous open, and guaranteed reserve cases. Recorded the invariant in the authoring guide, GDD and dated decisions. Bound the arrival-fence and lower lift reserves in Unity. Moved the lower lift reserve to the current stationary floor. Added a no-living-members server check before allowing individual return, and restored the existing checkpoint across the connected party, including body state, items, gear, and level progress.

## Decisions Made

Prefer the most recent visited open support, then earlier visited open supports, then the reserve. Unvisited ordinary supports do not qualify. Lack of reserve is a content/configuration defect to catch before play, not a valid result of a fall. Do not cap landing locations at three. If no member of the active party is alive, fail the expedition and roll back to the latest checkpoint. This is a separate party rule with priority over individual returns; an unavailable landing spot never triggers party rollback.

## Critical Files

- docs/game-design/thread-return-authoring.md
- docs/game-design/decisions.md
- Assets/Game/Scripts/FranksConveyor/ConveyorLevel.ThreadReturn.cs
- Assets/Game/Scripts/Skeleton/ThreadReturnSupport.cs

## Validation Performed

Unity editor scene verification found four non-overlapping stationary landings on each of the two authored reserves. The final scoped EditMode run passed 25 of 25, including a reserve covered by a movable item, checkpoint spawn before position replication, and the last-death checkpoint path for party sizes 1, 2, 3 and 4. In a real scene with one host and three clients, the host confirmed the first fall returned to the reserve, three deaths preserved key progress, and the last death restored all four positions, bodies, key progress and held items. In the instrumented rerun, two remote clients passed. The last-to-die client stayed at world origin without its held item and still saw two teammates as dead, despite the server holding restored state. Local proof logs: /tmp/df-conveyor-four-client-final/.

## Blockers and Open Questions

The owner-side rollback for the client that dies last still needs investigation. Fix the convergence of pose, assembly state, and held item, then rerun all three remote assertions. In-game footage remains outstanding. Keep PR #67 in draft until the new behavior and visual evidence have been reviewed. The main checkout has unrelated work; use the Herdr worktree for this branch.

## Immediate Next Steps

1. Run one host and three clients in the development build. Confirm individual return, no rewind at three deaths, restored checkpoint progress and each owner’s body/position/gear at four.
2. Attach review evidence and update checks in PR #67; do not merge without authorization.
3. Revalidate the two scene reserves if the coastline or lower lift floor changes.

## Fall speed and camera follow-up

The user asked to remove the fall speed cap and define camera feedback and the ragdoll threshold. The shared player mover keeps accelerating with its existing gravity; its old speed reference now only scales the pose and ground contact. The design brief proposes a camera warning at 7 m/s down and a ragdoll / level external camera at 12 m/s down. The camera and ragdoll changes are design only. See docs/game-design/fall-feedback.md. The user’s comment on merged PR #63 asks to fix the last-to-die client and repeat the four-player check before merging the checkpoint work in PR #67; this remains a merge blocker.
