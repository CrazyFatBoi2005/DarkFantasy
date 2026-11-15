# Handoff: team main reconciliation

## Session Metadata
- Date: 2026-11-16
- Project: DarkFantasy
- Branch: codex/player-map-main-integration, published to the head of PR #10.

## Current State Summary
Prepare origin/main for the team without importing unrelated local experiments. PR #20 (farm lift), #21 (rest room passage), and #11 (FMOD assets and banks) are in origin/main. PR #10 was reconciled with main and has matched screenshots.

## Work Completed
- Kept the Watcher three-panel paper and shared FieldMapGrip; speed profile now opens in 1.0 seconds. Ported the Night Atlas, Focus default and remote reading state. Preserved action locks, farm scenes and three-panel geometry.
- Added shared-prefab and Herdr closeout instructions in AGENTS.md. Map lab uses the same pose and grip settings as the farm.
- Removed the merged orphan codex/farm-use-range and the archived team-ready worktree. Its Logs and UserSettings were archived outside the repo.
- Validated FMOD with 20 XML files, 43 playable URLs and three LFS bank pointers. The Unity plugin remains separate.

## Decisions Made
Do not maintain separate laboratory and game implementations. The shared prefab or profile is the canonical source for all applicable scenes. Three map panels were selected by the owner; 1.0 seconds is the first tuned duration. Global controls remain from main.

## Important Context
Use origin/main for fresh team work, not the divergent local branch called main. It contains historical gameplay and integration changes; 175 unmatched non-merge patches were counted before the map PR. No force deletion or wholesale local main merge was performed.

## Testing and Validation
- Unity targeted map tests: 16 passed, 0 failed. Screenshots were captured in the same map lab using the before and after views.
- Two-client map reading and Unity FMOD plugin integration were not tested. PR #20 reports 55 tests passing and solo lift measurements; it did not test the two-player route.

## Immediate Next Steps
1. Verify PR #10 screenshot links and merge state; after merge, verify origin/main includes the final head.
2. Run a two-client map read and lift smoke test for the team session.
3. Review remaining unique work by theme: castle/dialogue, Frank sheep delta, Watcher animation, equipment lab and PSX. Compare these changes against current main before opening separate PRs.

## Blockers/Open Questions
Old branches may contain uncommitted assets. Leave them intact until reviewed; Git refused safe deletion of 16 orphan refs with equivalent patches or squash PRs. No authoring worktree was overwritten.

## Environment State
Main project checkout remains on procedural-locomotion with pre-existing edits. Use Herdr for new branch work. The map integration worktree contains disposable Unity-generated review output outside the submitted files.

## Related Resources
- AGENTS.md
- docs/team/shared-prefabs-and-scenes.md
- docs/game-design/player-map-runtime.md
- docs/game-design/player-map-spec.md
- docs/game-design/references/player-map-integration/before.png
- docs/game-design/references/player-map-integration/after.png
