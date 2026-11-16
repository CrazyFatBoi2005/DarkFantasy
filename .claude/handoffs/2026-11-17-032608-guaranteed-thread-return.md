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

The Unity scene check found four separate stationary landings at each of the two authored reserves. Two consecutive development runs with one host and three clients passed the checkpoint scenario. Each client had to see the team alive, its own saved pose, the same starting lantern and the saved key state. The host additionally checked all four actors one second after restoration. Logs: /tmp/df-conveyor-checkpoint-proof-run1/ and /tmp/df-conveyor-checkpoint-proof-run2/.

## Implementation Notes

The level suppresses stale fall poses briefly after placing a remote checkpoint member. If an old owner pose is still in a fall volume, it reapplies the saved pose. The skeleton coordinator sends the final per-body checkpoint state over separate network ticks and excludes older revisions on receipt. The local farm session accepts a larger receive burst at startup.

## Immediate Next Steps

The scoped Unity suite passed all 48 tests and the user authorized merging PR #67 after verification. The follow-up is the fall camera and ragdoll prototype in docs/game-design/fall-feedback.md; those visual changes are outside this PR.

## Fall speed and camera follow-up

The user asked to remove the fall speed cap and define camera feedback and the ragdoll threshold. The shared player mover keeps accelerating with its existing gravity; its old speed reference now only scales the pose and ground contact. The design brief proposes a camera warning at 7 m/s down and a ragdoll / level external camera at 12 m/s down. The camera and ragdoll changes are design only. See docs/game-design/fall-feedback.md. The user’s comment on merged PR #63 requested fixing the last-to-die client and repeating the four-player check. Both final four-player runs passed.
