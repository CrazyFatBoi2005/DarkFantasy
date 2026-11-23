# Handoff: Frank’s Conveyor solo route and PR #89

## Session Metadata

- Date: 2026-11-21, Asia/Almaty
- Target: `Assets/Game/Scenes/FranksConveyor.unity` on `main`
- PR: [#89](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/89), branch `codex/franks-conveyor-playability`, Herdr workspace `wDH`
- Base tested: `0f74d5eef`
- Continues from the [original repair handoff](/Users/1nternetdirector/Unity/DarkFantasy/.claude/handoffs/2026-11-21-014625-franks-conveyor-playability.md)

## Current State Summary

The original unpublished three-file patch was applied to the matching current main, then published as a draft before creating the Herdr workspace. The branch includes lower-lift, ramp, sorting and carry fixes and matched scene captures. A fresh graphical Play Mode run on saved candidate `0fb4ceaef` reached `Complete` in one solo host session.

## Work Completed

- Kept the current shared furnished house, scene scale and daytime sheep inspection. Carried forward the native Unity edits for the flagstone ramp, lower lever and six sorting stations. The local lamp, flags, consoles and books use project assets.
- On the lower landing, restored the original lever position in Play Mode for comparison. At the same feet position `(0.10, -23.86, 95.00)`, the old and repaired positions passed distance. The original aimed ray and interaction sight line were blocked by the stone grade. The repaired camera ray hit the lever at 0.91 m and the feet-based ray passed. With intake complete and an empty cabin upstairs, E started a server-authorized trip and the cabin reached the lower landing.
- Attached the carry anchor to the real session player. The first real release still displaced the sheep when Unity applied interpolated rigidbody poses. The saved candidate uses a scene-local interpolation override on the single kinematic cargo instance.
- Prevented self-collider hits from intercepting the farm action ray. Reproduced the problem while aiming down at the house key. Fixture actors and doors now use sibling hierarchy to match the scene. An assertion covers missing cargo keeping the sort active.

## Files Modified

- `Assets/Game/Scenes/FranksConveyor.unity`
- `Assets/Game/Scripts/FranksConveyor/ConveyorLevel.cs`
- `Assets/Game/Scripts/FranksConveyor/ConveyorSorting.cs`
- `Assets/Game/Scripts/FranksConveyor/ConveyorPlayerInteraction.cs`
- `Assets/Game/Editor/Tests/FranksConveyorTests.cs`
- `docs/levels/media/franks-conveyor-playability/`

## Validation Performed

The first graphical host used the actual solo lobby and input through Unity's Input System. It reached lower delivery, accepted five day manifests and two night manifests, refused the release at the wrong dock and then reached Escape from dock 1. The original carry interpolation defect was reproduced on ascent. A separate in-memory diagnostic with corrected interpolation reached the ritual after positioning the player for isolated tests. Treat that as diagnostic evidence only.

The final uninterrupted run used a virtual keyboard and mouse, the regular Unity Game view, the standard solo lobby and authored interactions. It confirmed both intake deliveries, both lift rides, both directions on the new ramp, five day manifests, two night manifests, release at dock 1, the stable carry pose on ascent, close key pickup, the house exit, chase, portal and completed ritual. The sheep occupied the ritual circle and the ingredient was active. The final run took about nine minutes in Play Mode.

The saved candidate passed 40 of 42 targeted Edit Mode tests. Two WellCrankTests fixtures expect use at 3 m while the current reach is 2.25 m. Both failures reproduced with the original main gameplay and test assets, with identical assertions. Local QA logs and matched verification frames are under `/private/tmp/franks-conveyor-run/`.

## Decisions Made

- Keep the patch against main. PR #88 remains open and its changes are separate. A trial merge exposed overlap in `ConveyorLevel.cs` between playability objectives and the English compact HUD.
- Use authored checkpoints, freight travel, doorway and portal interactions for the acceptance run. Separate the lower call reproduction from the normal gameplay route.
- Keep the single local asset override for the carried sheep. The ordinary sheep prefab and its walking behavior have independent uses.

## Assumptions Made

The target is the solo session available from the scene lobby. Remote peer behavior and the standalone player build were outside the requested acceptance run.

## Pending Work

- Team review of PR #89. Reconcile `ConveyorLevel.cs` if #88 lands first.

## Immediate Next Steps

1. Review the PR evidence and the verified route. The three carry assertions and `OK assertRitual` are recorded in `/private/tmp/franks-conveyor-run/replay/progress.log`.
2. Keep the branch open for team review. On integration with #88 retain its English copy, compact HUD and M/P controls and apply the carry and release rules in that version.
3. After the team merges, verify remote integration and remove Herdr workspace `wDH` and the local branch under the repository cleanup rules.

## Blockers/Open Questions

The solo acceptance run is complete. The open #88 integration overlap requires resolution if it lands before this PR. Remote co-op and standalone builds were not exercised.

## Important Context

The original editor lost macOS focus. A fresh non-batch Unity editor in the same Herdr worktree ran the input playback after reopening the saved scene. The test driver was removed from the scene checkout. The local logs, test XML and runtime input route remain in the temporary evidence directory.

## Related Resources

- [PR #89](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/89)
- [PR #88](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/88)
