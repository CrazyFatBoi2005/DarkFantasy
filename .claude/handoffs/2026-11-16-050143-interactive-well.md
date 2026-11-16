# Handoff: Interactive well

## Current State Summary

Implemented the local interactive well prototype on codex/interactive-well. The isolated Unity scene assembles the two approved 64×64 models. The shaft is open; its cover fan was removed while retaining the original liner. Holding E while aiming at the hub rotates the crank about its local X. Releasing E or looking away stops it in place.

## Important Context

The user deferred any consequence of turning. No drum, rope, sound, unlock, multiplayer state, or production scene wiring was added. Two subagents handled art and interaction, with final integration and recording in the shared Herdr branch.

## Files Modified

- Assets/Game/Art/InteractiveWell — open-well and crank models, reusable prefab.
- Assets/Game/Scenes/Tests/InteractiveWell.unity — playable review.
- Assets/Game/Scripts/FranksConveyor/WellCrank.cs — local angle and existing farm range rules.
- docs/testing/interactive-well — instructions and nine-second Play Mode video.

## Validation

Unity opened the scene and verified a real input hold through the gameplay router. Released angle stayed at 290°, resumed to 70° modulo 360, and stayed at 70° while looking away with E held. All 14 targeted EditMode tests passed. The batch Unity Search indexing exception is outside this mechanic.

## Immediate Next Steps

Review the nine-second demo and the PR, then decide what crank motion should trigger. Pending review, keep the Herdr worktree. After merge, verify origin/main and clean the branch only after checking local files.
