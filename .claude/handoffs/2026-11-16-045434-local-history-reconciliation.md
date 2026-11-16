# Handoff: local history reconciliation

## Session Metadata
- Date: 2026-11-16
- Project: DarkFantasy
- Integration: PR #29, based on origin/main after #27 and #28.

## Current State Summary
Local castle and dialogue history was reconciled with the current shared gameplay UI. PSX studies were merged as an archive (#27). The old equipment and throw branches joined main with an unchanged gameplay tree (#28).

## Work Completed
- Kept the shared input gate, equipment UI and Escape routing while integrating the tutorial, dialogue labs and necromancer hints.
- Named the new bracers, pants and amulet slots in the castle item text. Added current screenshots of the shared hub and new tutorial area.
- Reconciled original sheep inspection and Frank review histories while retaining the newer farm, map and render state. The original sheep assets and inspection rules match the later farm branch; the two Frank GLBs match the published Git LFS SHA-256 exactly.

## Decisions Made
Keep the current main renderer and farm layout. Retain the owner-approved team dialogue gate and use the existing dialogue flow. Archive old PSX code outside Unity Assets because the former editor API is no longer available.

## Important Context
The local branch main is not the GitHub default branch. Its Watcher/UHPA changes require an independent integration pass over the current player prefab and lift, remote pose, seated pose and shared map/carry behavior.

## Testing and Validation
Unity ran 281 targeted castle, dialogue, hint and farm checks: 280 passed. The remaining failure was missing labels for new slots. Retesting CastleItemTextTests after the fix passed 5/5. The main hub render before and after matched pixel-for-pixel; the new areas were captured separately. No full interactive co-op playthrough of the tutorial was run.

## Immediate Next Steps
1. Verify PR #29 is integrated and retain current origin/main as the starting point for team sessions.
2. Validate Watcher movement separately, with moving lift support and carried items both on owner and remote peers.
3. Keep old worktree data until it has been reviewed or archived.

## Blockers/Open Questions
Do not replace the current player prefab wholesale with the local older version. The next Watcher integration needs targeted tests and matched Unity visual evidence before it can merge.

## Environment State
No edits made to the primary dirty checkout. Temporary Unity captures and project artifacts are outside the submitted source files.

## Related Resources
- docs/game-design/castle-tutorial-spec.md
- docs/game-design/group-dialogue-runtime.md
- docs/game-design/references/castle-reconciliation/tutorial.png
- docs/game-design/references/castle-reconciliation/hall.png
