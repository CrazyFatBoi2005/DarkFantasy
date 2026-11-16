# Handoff: consolidated local Watcher pull request

## Session Metadata
- Date: 2026-11-16
- Project: DarkFantasy
- Branch: codex/reconcile-local-watcher

## Current State Summary
The remaining local team integration and Watcher/UHPA history are consolidated into one PR candidate against current origin/main. Shared player merge conflicts are resolved. The PR must remain a draft until the combined Unity project passes verification and matched visuals are attached.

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
Checked that there were no unresolved entries or conflict markers in the changed files and that the player prefab's 401 serialized object IDs were unique. Git whitespace check passed when ignoring trailing empty Unity YAML values. The candidate Unity batch run was stopped before results to comply with the new machine-wide editor limit; there is no claimed Unity pass for the combined PR.

## Immediate Next Steps
1. Wait for a free editor slot or reuse a suitable existing editor. Count editor processes immediately before launch, including batch mode.
2. Compile and run Watcher/UHPA, lift, map and farm arrival tests. Verify loaded movement, carry, sitting, map and remote pose on the shared player prefab. Attach comparable before/after Unity captures.
3. Mark the draft ready and merge after verification; open the working scene from the merged revision when the limit permits.

## Blockers/Open Questions
Four unrelated editor sessions were still running during the last count. None were closed on behalf of this work. Final Unity tests and before/after movement captures are outstanding.

## Environment State
The main project checkout is dirty from previous work. The consolidated candidate is a separate Herdr worktree. Local files outside the commit history remain untouched.

## Related Resources
- AGENTS.md
- docs/team/shared-prefabs-and-scenes.md
- docs/game-design/watcher-clip-animation.md
- Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab
- Assets/Game/Scenes/Tests/WatcherTerrainLab.unity
