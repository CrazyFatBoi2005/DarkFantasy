# Handoff: compact dialogue and staged bone wheel

- Created 2026-11-28 in DarkFantasy, Herdr workspace `wEK`, branch `codex/compact-dialogue-surface`
- Pull request [#123](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/123)
- Continues [previous wheel handoff](2026-11-27-193000-bone-seal-wheel.md)

## Current State Summary

PR #123 combines a compact shared dialogue surface with the full-screen group wheel. The player approved the cold NPC-name direction, smaller shared text roles, private voting, sequential sector buildup and a seven-second turn with unanimous skip.

## Architecture Overview

The server sends private voting snapshots to each participant. Shared result snapshots carry the committed sector, the assembly and spin timeline, and the skip confirmations. The client assembles the colored arcs on the same server clock and displays the chosen answer as soon as it is due. Each human participant can provide only one skip confirmation for the matching revision.

## Critical Files

- `Assets/Game/Scripts/Dialogue/Group/DialogueDirector.cs` owns visibility, timing, skip quorum and the winning result.
- `Assets/Game/Scripts/Dialogue/Group/WheelView.cs` and `Assets/Game/Scripts/Dialogue/Group/WheelMath.cs` render the phased reveal.
- `Assets/Game/Editor/Dialogue/CompactDialogueAuthoring.cs` applies shared prefab settings after the library is built.
- `Assets/Game/Scripts/Dialogue/WorkerDialogueView.cs` uses the same overlay scale on Conveyor.

## Files Modified

Shared dialogue prefabs and Departure Mono roles, group dialogue snapshot and presenter, wheel kinematics, worker view, UI and network tests. Native evidence is under `docs/ui/evidence/2026-11-27-style/compact-dialogue/README.md`.

## Decisions Made

The wheel uses the full screen with the legend alongside it. NPC names use cold gray-blue #A4B6C5. Captions, responses and speaker names use 28/24/20 on a 1600×900 reference. Each sector appears whole, with 0.65 seconds between sectors and a rising UI strike on each reveal. The wheel reserves one second after the last sector before the spin, including the 0.27-second wind-up. Two short clicks alternate when the pointer crosses into another weighted sector. The wheel and other interactive UI use the free CC0 Kenney Interface Sounds pack, indexed in `Audio/Sources/CREDITS.md`. The paid SwishSwoosh pack was considered, but the selected and imported assets are from Kenney.

## Important Context

A confirmed vote is public during the round and its answer is private to its owner. Existing weight, checkpoint and winner rules still apply. Unanimous skip shows the original result and continues into the chosen answer; the laboratory bots require no skip input. The object highlighting shader is an independent open task.

## Verification

Unity captures show the solo and group panels, the worker dialogue and the wheel in 720p. The 1–2–1 wheel pass verifies sequential arcs, distinct colors, backward wind-up and the selected seal at the end of a seven-second spin. Network tests cover private vote catch-up, stale and repeated skip confirmations, early result release and a single draw.

## Assumptions Made

The selected fullscreen layout and assembly timings are initial tuning for review. The reduced-motion option steps through the same reveal in order and omits disc motion.

## Potential Gotchas

Existing local Unity import artifacts are outside the PR. Standalone clients and other aspect ratios were outside the visual smoke. After the team merges the PR, verify integration and remove the clean Herdr worktree and local branch according to the repository workflow.

## Immediate Next Steps

Review the native capture and PR. Playtest with a real group on the Conveyor and choose the separate styling direction for its object-highlight shader.
