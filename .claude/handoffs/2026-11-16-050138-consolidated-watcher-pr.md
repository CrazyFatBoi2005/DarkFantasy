# Handoff: consolidated local Watcher pull request

## Session Metadata
- Date: 2026-11-16
- Project: DarkFantasy
- Branch: codex/reconcile-local-watcher

## Current State Summary
The remaining local team integration and Watcher/UHPA history are consolidated into one PR candidate against current origin/main. Shared player merge conflicts are resolved. The candidate includes the later #23/#25 workflow docs, #30 well, and #32 lift shaft. Unity verification found and corrected a lift integration regression and two diagnostic fixture problems.

## Work Completed
- Resolved the shared player prefab, remote pose, action input, head camera, ragdoll and UHPA merge conflicts. Preserved current lift support, seated pose, map and farm scene changes. Kept the valid local map lab transport guard.
- Reconciled the local main and team-integration history after checking the remaining changes against origin/main: farm input gates and both Frank LFS assets were already present; build settings contain one farm scene.
- Added the machine-wide two-editor limit and the PR → merge → working scene workflow to AGENTS.md.
- Earlier local integrations are already in origin/main as PRs #27 (PSX archive), #28 (equipment and old throw history), and #29 (castle, dialogue, hints, sheep and Frank history).

## Decisions Made
Never open more than two Unity Editor instances on this computer, including batch mode and editors opened by other chats. Do not close another session's editor. Use the canonical player prefab and shared runtime rather than a divergent lab-only implementation.

## Important Context
Do not treat local main as the team's main. It is an older checkout and its dirty files were intentionally not published. The candidate includes its committed history and must keep the latest farm and hub content from origin/main.

## Testing and Validation
Checked that there were no unresolved entries or conflict markers in the changed files and that the player prefab's 401 serialized object IDs were unique. Git whitespace check passed when ignoring trailing empty Unity YAML values. The first combined run compiled and passed 1186 of 1188 selected tests. Fixed the two failing fixtures (batch camera yaw and the held flag on a forced two-handed item); the subsequent targeted suite passed 34/34, including both prior failures. In the farm’s solo session the new terrain sampler originally let the hips lag by 45 cm on descent, now about 1 cm in a repeat ride after carrying the foot filter state in both probe paths. The rise and room traversal were also checked. See [matching frames](../../docs/game-design/references/watcher-reconciliation/farm-lift.jpg).

## Immediate Next Steps
1. Verify PR #31 is present in origin/main after merging.
2. Keep the two-editor limit for later manual team playtests.

## Blockers/Open Questions
Live co-op and a manual seat interaction were not run. Network-facing and map tests ran in Unity. No unrelated editor was closed.

## Environment State
The main project checkout is dirty from previous work. The consolidated candidate is a separate Herdr worktree. Local files outside the commit history remain untouched.

## Related Resources
- AGENTS.md
- docs/team/shared-prefabs-and-scenes.md
- docs/game-design/watcher-clip-animation.md
- Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab
- Assets/Game/Scenes/Tests/WatcherTerrainLab.unity
